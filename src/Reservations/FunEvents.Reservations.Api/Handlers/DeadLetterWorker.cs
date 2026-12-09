using Azure.Messaging.ServiceBus;
using FunEvents.Messaging;
using FunEvents.Reservations.Domain;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Reservations.Api.Handlers;

/// <summary>
/// A reservation must not stay Pending when its messages can no longer be delivered. Service Bus moves a message to the
/// dead-letter queue (DLQ) after repeated failures; this worker reads the DLQ of both queues of the flow and rejects the
/// reservation (see <see cref="DeadLetterPolicy"/>). Reservations owns the whole flow, so it handles its own failures:
///   - "inventory" DLQ:    ReservationRequested that Inventory could not process;
///   - "reservations" DLQ: StockReserved / StockRejected that this service could not process.
/// Messages it does not understand are parked in the ParkedMessages table (never lost, never read again in a loop).
/// Every message read here is completed, so the DLQ empties.
/// </summary>
public class DeadLetterWorker(ServiceBusClient bus, IServiceScopeFactory scopes, ILogger<DeadLetterWorker> log) : BackgroundService
{
    private static readonly string[] Queues = ["inventory", "reservations"];

    protected override Task ExecuteAsync(CancellationToken ct) =>
        Task.WhenAll(Queues.Select(q => Task.Run(() => WatchAsync(q, ct), ct)));

    private async Task WatchAsync(string queue, CancellationToken ct)
    {
        await using var receiver = bus.CreateReceiver(queue, new ServiceBusReceiverOptions { SubQueue = SubQueue.DeadLetter });

        while (!ct.IsCancellationRequested)
        {
            try
            {
                // Waits up to 5 s for messages, so an empty DLQ does not spin.
                var messages = await receiver.ReceiveMessagesAsync(maxMessages: 10, maxWaitTime: TimeSpan.FromSeconds(5), ct);
                foreach (var message in messages)
                    await HandleAsync(receiver, queue, message, ct);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                log.LogWarning(ex, "Could not read the dead-letter queue of {Queue}; retrying", queue);
                try { await Task.Delay(TimeSpan.FromSeconds(5), ct); } catch (OperationCanceledException) { break; }
            }
        }
    }

    private async Task HandleAsync(ServiceBusReceiver receiver, string queue, ServiceBusReceivedMessage message, CancellationToken ct)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var outcome = await DeadLetterPolicy.ApplyAsync(
                new DeadLetterPolicy.Message(message.MessageId, queue, message.Subject, message.Body.ToString(), message.DeadLetterReason),
                scope.ServiceProvider.GetRequiredService<IReservationRepository>(),
                scope.ServiceProvider.GetRequiredService<IParkedMessageRepository>(),
                scope.ServiceProvider.GetRequiredService<IOutbox>(), ct);

            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct); // reservation + outbox (or parked row)

            if (outcome == DeadLetterPolicy.Outcome.Parked)
                log.LogError("Dead-lettered {Type} {Id} from {Queue} is not part of the reservation flow; parked for manual review (reason: {Reason})",
                    message.Subject, message.MessageId, queue, message.DeadLetterReason);
            else
                log.LogWarning("Dead-lettered {Type} {Id} from {Queue} handled (reason: {Reason})",
                    message.Subject, message.MessageId, queue, message.DeadLetterReason);

            await receiver.CompleteMessageAsync(message, ct); // if the process dies before this, a repeat is harmless (idempotent)
        }
        catch (DbUpdateConcurrencyException)
        {
            // Raced with a confirmation: leave the message, it is read again and re-evaluated.
            await receiver.AbandonMessageAsync(message, cancellationToken: ct);
        }
    }
}
