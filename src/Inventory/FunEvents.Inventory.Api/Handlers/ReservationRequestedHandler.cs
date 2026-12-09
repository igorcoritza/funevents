using FunEvents.Contracts;
using FunEvents.Inventory.Api.Infrastructure;
using FunEvents.Inventory.Domain;
using FunEvents.Messaging;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Inventory.Api.Handlers;

/// <summary>
/// Bloquea entradas para una reserva y responde con StockReserved o StockRejected (vía outbox).
///
/// IDEMPOTENTE por clave de negocio: el StockHold se identifica por ReservationId. Si ya existe, esta
/// reserva ya se procesó (descuento + respuesta se guardaron en la misma transacción), así que no se
/// descuenta ni se responde otra vez. Esto cubre incluso mensajes con distinto MessageId para la misma
/// reserva; el Inbox del consumidor cubre el reenvío del mismo MessageId.
///
/// No llama a SaveChanges: lo hace el consumidor, así descuento + hold + respuesta + inbox van en una transacción.
/// Si otra instancia modificó el mismo EventStock a la vez, SaveChanges lanza DbUpdateConcurrencyException
/// y el consumidor reintenta el handler con datos frescos.
/// </summary>
public class ReservationRequestedHandler(InventoryDbContext db) : IMessageHandler<ReservationRequested>
{
    public async Task HandleAsync(ReservationRequested msg, CancellationToken ct)
    {
        if (await db.Holds.AnyAsync(h => h.ReservationId == msg.ReservationId, ct))
            return; // ya procesada: la respuesta salió en la transacción original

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
