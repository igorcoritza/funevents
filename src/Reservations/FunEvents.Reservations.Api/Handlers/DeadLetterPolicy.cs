using System.Text.Json;
using FunEvents.Contracts;
using FunEvents.Messaging;
using FunEvents.Reservations.Domain;

namespace FunEvents.Reservations.Api.Handlers;

/// <summary>
/// What to do with a message of this service's flow that Service Bus gave up on (it is in a dead-letter queue):
/// the reservation can no longer complete, so it is rejected (if it is still Pending) and Inventory is told to give
/// back any tickets it holds for it. Idempotent: a reservation that is no longer Pending is left alone, so the same
/// dead-letter message handled twice changes nothing.
/// A message that is not part of the flow (or is unreadable) is PARKED: stored in the ParkedMessages table with its
/// reason, so it leaves the dead-letter queue without being lost and without being read again in a loop.
/// It does not save: the caller commits (unit of work), and then completes the message.
/// </summary>
public static class DeadLetterPolicy
{
    public const string FailedReason = "Processing failed (message dead-lettered)";

    /// <summary>Message types that carry a ReservationId and belong to the reservation flow.</summary>
    private static readonly HashSet<string> FlowMessages =
        [nameof(ReservationRequested), nameof(StockReserved), nameof(StockRejected)];

    /// <summary>A dead-lettered message as read from the queue.</summary>
    public record Message(string MessageId, string Queue, string? Subject, string Body, string? DeadLetterReason);

    public enum Outcome
    {
        /// <summary>Handled: the reservation was rejected now, or it was already resolved.</summary>
        Handled,
        /// <summary>Not part of the flow (or unreadable): stored in ParkedMessages for a human to look at.</summary>
        Parked,
    }

    public static async Task<Outcome> ApplyAsync(
        Message message, IReservationRepository reservations, IParkedMessageRepository parked, IOutbox outbox, CancellationToken ct)
    {
        if (message.Subject is null || !FlowMessages.Contains(message.Subject) || !TryGetReservationId(message.Body, out var id))
        {
            if (!await parked.ExistsAsync(message.MessageId, ct))
                parked.Add(ParkedMessage.Create(message.MessageId, message.Queue, message.Subject, message.Body, message.DeadLetterReason, DateTime.UtcNow));
            return Outcome.Parked;
        }

        var reservation = await reservations.GetAsync(id, ct);
        if (reservation is not null && reservation.Reject(FailedReason))
            outbox.Add("inventory", new ReservationFailed(reservation.Id, reservation.EventCode, reservation.Quantity));

        return Outcome.Handled;
    }

    private static bool TryGetReservationId(string body, out Guid id)
    {
        id = Guid.Empty;
        try
        {
            using var doc = JsonDocument.Parse(body);
            return doc.RootElement.TryGetProperty("ReservationId", out var p) && p.TryGetGuid(out id);
        }
        catch (JsonException) { return false; }
    }
}
