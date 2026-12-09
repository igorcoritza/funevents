using FunEvents.Contracts;
using FunEvents.Messaging;
using FunEvents.Reservations.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Reservations.Api.Handlers;

/// <summary>
/// Result from Inventory. IDEMPOTENT by state: Reservation.Confirm() only acts from Pending, so
/// a repeated StockReserved (same or different MessageId) changes nothing. The consumer's Inbox covers the
/// resend of the same MessageId. It does not call SaveChanges: the consumer does.
/// </summary>
public class StockReservedHandler(ReservationsDbContext db) : IMessageHandler<StockReserved>
{
    public async Task HandleAsync(StockReserved msg, CancellationToken ct)
    {
        var reservation = await db.Reservations.SingleOrDefaultAsync(r => r.Id == msg.ReservationId, ct);
        reservation?.Confirm();
    }
}

/// <summary>Same as StockReservedHandler: only transitions from Pending.</summary>
public class StockRejectedHandler(ReservationsDbContext db) : IMessageHandler<StockRejected>
{
    public async Task HandleAsync(StockRejected msg, CancellationToken ct)
    {
        var reservation = await db.Reservations.SingleOrDefaultAsync(r => r.Id == msg.ReservationId, ct);
        reservation?.Reject(msg.Reason);
    }
}
