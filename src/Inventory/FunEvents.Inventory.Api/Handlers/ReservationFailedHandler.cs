using FunEvents.Contracts;
using FunEvents.Inventory.Domain;
using FunEvents.Messaging;

namespace FunEvents.Inventory.Api.Handlers;

/// <summary>
/// A reservation failed for good in Reservations (its message was dead-lettered). Two cases, both IDEMPOTENT by the state of the StockHold:
///  - The hold exists and tickets are held: release them (StockHold.Release returns true only once).
///  - No hold yet (the request is lost or still in the queue): record a hold that is NOT granted, so a late
///    ReservationRequested for this reservation finds it and does nothing.
/// Delivering the message again finds a not-granted hold and changes nothing.
/// It does not call SaveChanges: the consumer does.
/// </summary>
public class ReservationFailedHandler(IInventoryRepository inventory) : IMessageHandler<ReservationFailed>
{
    public async Task HandleAsync(ReservationFailed msg, CancellationToken ct)
    {
        var stockHold = await inventory.GetHoldAsync(msg.ReservationId, ct);
        if (stockHold is null)
        {
            inventory.AddHold(StockHold.Create(msg.ReservationId, msg.EventCode.Trim().ToUpperInvariant(), msg.Quantity, granted: false));
            return;
        }

        if (!stockHold.Release()) return; // nothing was held, or already released

        var stock = await inventory.GetStockAsync(stockHold.EventCode, ct);
        stock?.Release(stockHold.Quantity);
    }
}
