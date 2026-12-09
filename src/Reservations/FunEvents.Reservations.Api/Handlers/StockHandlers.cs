using FunEvents.Contracts;
using FunEvents.Messaging;
using FunEvents.Reservations.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Reservations.Api.Handlers;

/// <summary>
/// Resultado de Inventory. IDEMPOTENTE por estado: Reservation.Confirm() solo actúa desde Pending, así que
/// un StockReserved repetido (mismo o distinto MessageId) no cambia nada. El Inbox del consumidor cubre el
/// reenvío del mismo MessageId. No llama a SaveChanges: lo hace el consumidor.
/// </summary>
public class StockReservedHandler(ReservationsDbContext db) : IMessageHandler<StockReserved>
{
    public async Task HandleAsync(StockReserved msg, CancellationToken ct)
    {
        var reservation = await db.Reservations.SingleOrDefaultAsync(r => r.Id == msg.ReservationId, ct);
        reservation?.Confirm();
    }
}

/// <summary>Igual que StockReservedHandler: solo transiciona desde Pending.</summary>
public class StockRejectedHandler(ReservationsDbContext db) : IMessageHandler<StockRejected>
{
    public async Task HandleAsync(StockRejected msg, CancellationToken ct)
    {
        var reservation = await db.Reservations.SingleOrDefaultAsync(r => r.Id == msg.ReservationId, ct);
        reservation?.Reject(msg.Reason);
    }
}
