using System.Collections.Concurrent;
using System.Diagnostics;
using Azure.Messaging.ServiceBus;
using FunEvents.Messaging;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.OutboxRelay;

/// <summary>
/// Reads the pending outbox messages and publishes them to Service Bus.
/// It can run in several instances at once: each one CLAIMS a batch by setting
/// LockedUntil; the RowVersion column makes sure that, if two instances claim the same row,
/// only one manages to save. Delivery is "at least once": a message may be published
/// twice (e.g. if the process dies right after sending it), and the consumer's Inbox absorbs it.
/// </summary>
public class OutboxRelayWorker(IServiceScopeFactory scopes, ServiceBusClient bus, ILogger<OutboxRelayWorker> log)
    : BackgroundService
{
    private const int BatchSize = 20;
    private static readonly TimeSpan Lease = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan IdleDelay = TimeSpan.FromSeconds(1);

    private readonly ConcurrentDictionary<string, ServiceBusSender> _senders = new();

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        log.LogInformation("Outbox relay started");
        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (await RelayBatchAsync(ct) == 0)
                    await Task.Delay(IdleDelay + TimeSpan.FromMilliseconds(Random.Shared.Next(0, 300)), ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
            catch (Exception ex)
            {
                // For example: the service has not created the Outbox table yet, or the database is not responding.
                log.LogWarning(ex, "The relay could not read the outbox; retrying in 2 s");
                await Task.Delay(TimeSpan.FromSeconds(2), ct);
            }
        }
    }

    private async Task<int> RelayBatchAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RelayDbContext>();

        var now = DateTime.UtcNow;
        var batch = await db.Outbox
            .Where(m => m.ProcessedAt == null && (m.LockedUntil == null || m.LockedUntil < now))
            .OrderBy(m => m.CreatedAt)
            .Take(BatchSize)
            .ToListAsync(ct);
        if (batch.Count == 0) return 0;

        // 1) Claim the batch.
        foreach (var m in batch) m.LockedUntil = now + Lease;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            log.LogDebug("Another instance claimed this batch; skipping");
            return 0;
        }

        // 2) Publish each message, in order.
        for (var i = 0; i < batch.Count; i++)
        {
            var m = batch[i];
            try
            {
                // Span child of the request/message that created it; its id travels with the message.
                using var activity = MessagingTelemetry.StartChild($"publish {m.Type}", ActivityKind.Producer, m.TraceParent);
                activity?.SetTag("messaging.destination.name", m.Destination);

                var sender = _senders.GetOrAdd(m.Destination, bus.CreateSender);
                var outgoing = new ServiceBusMessage(m.Payload)
                {
                    MessageId = m.Id.ToString(),
                    Subject = m.Type,
                    ContentType = "application/json",
                };
                if ((activity?.Id ?? m.TraceParent) is { } traceParent)
                    outgoing.ApplicationProperties[MessagingTelemetry.TraceParentProperty] = traceParent;
                await sender.SendMessageAsync(outgoing, ct);

                m.ProcessedAt = DateTime.UtcNow;
                m.LockedUntil = null;
                log.LogInformation("Published {Type} {Id} to queue {Queue}", m.Type, m.Id, m.Destination);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                // Service Bus is not responding (the client times out after a few seconds, see Program.cs): retry with increasing backoff
                // and RELEASE the rest of the batch so we do not chain more waits while the claim expires.
                m.Attempts++;
                m.LockedUntil = DateTime.UtcNow + TimeSpan.FromSeconds(Math.Min(Math.Pow(2, m.Attempts), 60));
                log.LogWarning(ex, "Could not publish {Type} {Id} (attempt {Attempts})", m.Type, m.Id, m.Attempts);
                for (var j = i + 1; j < batch.Count; j++) batch[j].LockedUntil = null;
                break;
            }
        }

        // 3) Mark the published ones. If this fails they will be republished and the consumer's Inbox discards them.
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException ex)
        {
            log.LogWarning(ex, "The claim expired before the batch was marked; it will be republished (the inbox absorbs it)");
        }
        return batch.Count;
    }
}
