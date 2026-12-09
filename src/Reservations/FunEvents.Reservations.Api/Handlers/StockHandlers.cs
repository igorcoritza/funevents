using FunEvents.Contracts;
using FunEvents.Messaging;
using FunEvents.Reservations.Domain;

namespace FunEvents.Reservations.Api.Handlers;

/// <summary>
/// Result from Inventory. IDEMPOTENT by state: Reservation.Confirm() only acts from Pending, so
/// a repeated StockReserved (same or different MessageId) changes nothing. The consumer's Inbox covers the
/// resend of the same MessageId. It does not call SaveChanges: the consumer does.
/// </summary>
public class StockReservedHandler(IReservationRepository reservations) : IMessageHandler<StockReserved>
{
    public async Task HandleAsync(StockReserved msg, CancellationToken ct)
    {
        var reservation = await reservations.GetAsync(msg.ReservationId, ct);
        reservation?.Confirm();
    }
}

/// <summary>Same as StockReservedHandler: only transitions from Pending.</summary>
public class StockRejectedHandler(IReservationRepository reservations) : IMessageHandler<StockRejected>
{
    public async Task HandleAsync(StockRejected msg, CancellationToken ct)
    {
        var reservation = await reservations.GetAsync(msg.ReservationId, ct);
        reservation?.Reject(msg.Reason);
    }
}
