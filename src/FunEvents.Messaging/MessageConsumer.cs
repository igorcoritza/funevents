using Azure.Messaging.ServiceBus;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FunEvents.Messaging;

/// <summary>
/// Consume una cola de Service Bus de forma IDEMPOTENTE: procesar dos veces el mismo mensaje
/// tiene el mismo efecto que procesarlo una vez (Service Bus entrega "al menos una vez").
/// Defensa 1 (aquí, transporte): el Inbox. Defensa 2 (en cada handler, negocio): clave natural.
/// Para cada mensaje:
///   1. Si su MessageId ya está en el Inbox, se completa sin ejecutar nada (era un duplicado).
///   2. Si no, se ejecuta el handler, se añade el Inbox y se hace UN SaveChanges: cambios del
///      handler + mensajes del outbox + marca del inbox en una única transacción.
///      Si hay un conflicto de concurrencia (DbUpdateConcurrencyException) se repite con datos frescos (máx. 5).
///   3. Solo entonces se completa el mensaje en Service Bus. Si algo falla, se abandona y
///      Service Bus lo reentrega (y, tras varios intentos, lo manda a la dead-letter queue).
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
            log.LogError(args.Exception, "Error en el consumidor de la cola {Queue}", queue);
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

        if (!Guid.TryParse(message.MessageId, out var messageId) || !registry.TryGet(message.Subject ?? "", out var handle))
        {
            log.LogWarning("Mensaje {Id} descartado: MessageId o tipo '{Type}' desconocido", message.MessageId, message.Subject);
            await args.DeadLetterMessageAsync(message, "Unroutable", cancellationToken: ct);
            return;
        }

        try
        {
            // Conflicto de concurrencia (otro consumidor modificó la misma fila): se repite el
            // handler con datos frescos, un número acotado de veces, antes de abandonar el mensaje.
            for (var attempt = 1; ; attempt++)
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<TDbContext>();

                if (await db.Set<InboxMessage>().AnyAsync(m => m.MessageId == messageId, ct))
                {
                    log.LogInformation("Mensaje {Id} ({Type}) duplicado: ya procesado", messageId, message.Subject);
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
                    log.LogInformation("Conflicto de concurrencia en {Id} ({Type}); reintento {Attempt}", messageId, message.Subject, attempt);
                    await Task.Delay(Random.Shared.Next(10, 50 * attempt), ct);
                    continue;
                }

                log.LogInformation("Mensaje {Id} ({Type}) procesado", messageId, message.Subject);
                await args.CompleteMessageAsync(message, ct);
                return;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Dos entregas simultáneas del mismo mensaje: la otra ganó la carrera por la clave del Inbox.
            if (ex is DbUpdateException && await AlreadyProcessedAsync(messageId, ct))
            {
                log.LogInformation("Mensaje {Id} ({Type}) procesado por otra entrega concurrente", messageId, message.Subject);
                await args.CompleteMessageAsync(message, ct);
                return;
            }

            log.LogError(ex, "Error procesando {Id} ({Type}); se abandona para reintento", messageId, message.Subject);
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
