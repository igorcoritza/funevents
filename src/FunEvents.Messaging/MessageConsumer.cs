using System.Diagnostics;
using Azure.Messaging.ServiceBus;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FunEvents.Messaging;

/// <summary>
/// Consumes a Service Bus queue in an IDEMPOTENT way: processing the same message twice
/// has the same effect as processing it once (Service Bus delivers "at least once").
/// Defense 1 (here, transport): the Inbox. Defense 2 (in each handler, business): a natural key.
/// For each message:
///   1. If its MessageId is already in the Inbox, it is completed without running anything (it was a duplicate).
///   2. Otherwise the handler runs, the Inbox entry is added and ONE SaveChanges is made: handler
///      changes + outbox messages + inbox mark in a single transaction.
///      On a concurrency conflict (DbUpdateConcurrencyException) it is repeated with fresh data (max. 5).
///   3. Only then is the message completed in Service Bus. If anything fails it is abandoned and
///      Service Bus redelivers it (and, after several attempts, moves it to the dead-letter queue).
/// </summary>
public class MessageConsumer<TDbContext>(
    ServiceBusClient client,
    IServiceScopeFactory scopes,
    MessageHandlerRegistry registry,
    ILogger<MessageConsumer<TDbContext>> log,
    string queue) : BackgroundService where TDbContext : DbContext
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var processor = client.CreateProcessor(queue, new ServiceBusProcessorOptions
        {
            AutoCompleteMessages = false,
            MaxConcurrentCalls = 1,
        });
        processor.ProcessMessageAsync += args => ProcessAsync(args, stoppingToken);
        processor.ProcessErrorAsync += args =>
        {
            log.LogError(args.Exception, "Error in the consumer of queue {Queue}", queue);
            return Task.CompletedTask;
        };

        await processor.StartProcessingAsync(stoppingToken);
        try { await Task.Delay(Timeout.Infinite, stoppingToken); }
        catch (OperationCanceledException) { }
        await processor.StopProcessingAsync(CancellationToken.None);
    }

    private const int MaxConcurrencyAttempts = 5;

    private async Task ProcessAsync(ProcessMessageEventArgs args, CancellationToken ct)
    {
        var message = args.Message;

        // Resume the trace of the message that produced this one (HTTP request -> ... -> this message).
        message.ApplicationProperties.TryGetValue(MessagingTelemetry.TraceParentProperty, out var traceParent);
        using var activity = MessagingTelemetry.StartChild($"process {message.Subject}", ActivityKind.Consumer, traceParent as string);

        if (!Guid.TryParse(message.MessageId, out var messageId) || !registry.TryGet(message.Subject ?? "", out var handle))
        {
            log.LogWarning("Message {Id} discarded: unknown MessageId or type '{Type}'", message.MessageId, message.Subject);
            await args.DeadLetterMessageAsync(message, "Unroutable", cancellationToken: ct);
            return;
        }

        try
        {
            // Concurrency conflict (another consumer modified the same row): the handler is repeated
            // with fresh data, a bounded number of times, before abandoning the message.
            for (var attempt = 1; ; attempt++)
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<TDbContext>();

                if (await db.Set<InboxMessage>().AnyAsync(m => m.MessageId == messageId, ct))
                {
                    log.LogInformation("Message {Id} ({Type}) is a duplicate: already processed", messageId, message.Subject);
                    await args.CompleteMessageAsync(message, ct);
                    return;
                }

                try
                {
                    await handle(scope.ServiceProvider, message.Body.ToString(), ct);

                    db.Set<InboxMessage>().Add(new InboxMessage { MessageId = messageId, Type = message.Subject!, ProcessedAt = DateTime.UtcNow });
                    await db.SaveChangesAsync(ct);
                }
                catch (DbUpdateConcurrencyException) when (attempt < MaxConcurrencyAttempts)
                {
                    log.LogInformation("Concurrency conflict on {Id} ({Type}); retry {Attempt}", messageId, message.Subject, attempt);
                    await Task.Delay(Random.Shared.Next(10, 50 * attempt), ct);
                    continue;
                }

                log.LogInformation("Message {Id} ({Type}) processed", messageId, message.Subject);
                await args.CompleteMessageAsync(message, ct);
                return;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Two simultaneous deliveries of the same message: the other one won the race on the Inbox key.
            if (ex is DbUpdateException && await AlreadyProcessedAsync(messageId, ct))
            {
                log.LogInformation("Message {Id} ({Type}) processed by another concurrent delivery", messageId, message.Subject);
                await args.CompleteMessageAsync(message, ct);
                return;
            }

            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            log.LogError(ex, "Error processing {Id} ({Type}); abandoning for retry", messageId, message.Subject);
            await args.AbandonMessageAsync(message, cancellationToken: ct);
        }
    }

    private async Task<bool> AlreadyProcessedAsync(Guid messageId, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TDbContext>();
        return await db.Set<InboxMessage>().AnyAsync(m => m.MessageId == messageId, ct);
    }
}
