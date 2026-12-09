using FunEvents.Contracts;
using FunEvents.Inventory.Api.Infrastructure;
using FunEvents.Inventory.Domain;
using FunEvents.Messaging;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Inventory.Api.Handlers;

/// <summary>
/// Holds tickets for a reservation and replies with StockReserved or StockRejected (via the outbox).
///
/// IDEMPOTENT by business key: the StockHold is identified by ReservationId. If it already exists, this
/// reservation was already processed (the deduction and the reply were saved in the same transaction), so
/// nothing is deducted and no reply is sent again. This even covers messages with a different MessageId for the
/// same reservation; the consumer's Inbox covers the resend of the same MessageId.
///
/// It does not call SaveChanges: the consumer does, so deduction + hold + reply + inbox go in one transaction.
/// If another instance modified the same EventStock at the same time, SaveChanges throws DbUpdateConcurrencyException
/// and the consumer retries the handler with fresh data.
/// </summary>
public class ReservationRequestedHandler(InventoryDbContext db) : IMessageHandler<ReservationRequested>
{
    public async Task HandleAsync(ReservationRequested msg, CancellationToken ct)
    {
        if (await db.Holds.AnyAsync(h => h.ReservationId == msg.ReservationId, ct))
            return; // already processed: the reply went out in the original transaction

        var code = msg.EventCode.Trim().ToUpperInvariant();
        var stock = await db.Stocks.SingleOrDefaultAsync(s => s.EventCode == code, ct);

        var granted = stock is not null && stock.TryReserve(msg.Quantity);
        var reason = stock is null ? "Evento desconocido en inventario"
                   : msg.Quantity <= 0 ? "Cantidad no válida"
                   : "Sin entradas suficientes";

        db.Holds.Add(StockHold.Create(msg.ReservationId, code, msg.Quantity, granted));

        if (granted) db.AddToOutbox("reservations", new StockReserved(msg.ReservationId));
        else db.AddToOutbox("reservations", new StockRejected(msg.ReservationId, reason));
    }
}
