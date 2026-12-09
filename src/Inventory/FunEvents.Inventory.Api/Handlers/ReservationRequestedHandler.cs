using FunEvents.Contracts;
using FunEvents.Inventory.Api.Infrastructure;
using FunEvents.Inventory.Domain;
using FunEvents.Messaging;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Inventory.Api.Handlers;

/// <summary>
/// Bloquea entradas para una reserva y responde con StockReserved o StockRejected (vía outbox).
/// No llama a SaveChanges: lo hace el consumidor, así descuento + hold + respuesta + inbox van en una transacción.
/// Si otra instancia modificó el mismo EventStock a la vez, SaveChanges lanza DbUpdateConcurrencyException,
/// el consumidor abandona el mensaje y Service Bus lo reentrega (reintento con el dato fresco).
/// </summary>
public class ReservationRequestedHandler(InventoryDbContext db) : IMessageHandler<ReservationRequested>
{
    public async Task HandleAsync(ReservationRequested msg, CancellationToken ct)
    {
        var existing = await db.Holds.FindAsync([msg.ReservationId], ct);
        if (existing is not null)
        {
            Reply(existing.Granted, msg.ReservationId, "Sin entradas suficientes");
            return;
        }

        var code = msg.EventCode.Trim().ToUpperInvariant();
        var stock = await db.Stocks.SingleOrDefaultAsync(s => s.EventCode == code, ct);

        var granted = stock is not null && stock.TryReserve(msg.Quantity);
        var reason = stock is null ? "Evento desconocido en inventario"
                   : msg.Quantity <= 0 ? "Cantidad no válida"
                   : "Sin entradas suficientes";

        db.Holds.Add(StockHold.Create(msg.ReservationId, code, msg.Quantity, granted));
        Reply(granted, msg.ReservationId, reason);
    }

    private void Reply(bool granted, Guid reservationId, string reason)
    {
        if (granted) db.AddToOutbox("reservations", new StockReserved(reservationId));
        else db.AddToOutbox("reservations", new StockRejected(reservationId, reason));
    }
}
