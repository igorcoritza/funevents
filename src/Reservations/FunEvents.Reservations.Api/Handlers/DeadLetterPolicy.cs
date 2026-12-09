using System.Text.Json;
using FunEvents.Contracts;
using FunEvents.Messaging;
using FunEvents.Reservations.Domain;

namespace FunEvents.Reservations.Api.Handlers;

/// <summary>
/// What to do with a message of this service's flow that Service Bus gave up on (it is in a dead-letter queue):
/// the reservation can no longer complete, so it is rejected (if it is still Pending) and Inventory is told to give
/// back any tickets it holds for it. Idempotent: a reservation that is no longer Pending is left alone, so the same
/// dead-letter message handled twice changes nothing. It does not save: the caller commits (unit of work).
/// </summary>
public static class DeadLetterPolicy
{
    public const string FailedReason = "Processing failed (message dead-lettered)";

    /// <summary>Message types that carry a ReservationId and belong to the reservation flow.</summary>
    private static readonly HashSet<string> FlowMessages =
        [nameof(ReservationRequested), nameof(StockReserved), nameof(StockRejected)];

    public enum Outcome
    {
        /// <summary>Not a message of the flow (or unreadable): it is left in the dead-letter queue for a human.</summary>
        Ignored,
        /// <summary>Handled: the reservation was rejected now, or it was already resolved.</summary>
        Handled,
    }

    public static async Task<Outcome> ApplyAsync(
        string? subject, string body, IReservationRepository reservations, IOutbox outbox, CancellationToken ct)
    {
        if (subject is null || !FlowMessages.Contains(subject) || !TryGetReservationId(body, out var id))
            return Outcome.Ignored;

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
