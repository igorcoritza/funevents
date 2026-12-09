using FunEvents.Inventory.Domain;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Inventory.Api.Infrastructure;

/// <summary>Add methods do not save: the unit of work (the consumer) commits everything at once.</summary>
public class InventoryRepository(InventoryDbContext db) : IInventoryRepository
{
    public Task<EventStock?> GetStockAsync(string eventCode, CancellationToken ct) =>
        db.Stocks.SingleOrDefaultAsync(s => s.EventCode == eventCode, ct);

    public Task<StockHold?> GetHoldAsync(Guid reservationId, CancellationToken ct) =>
        db.Holds.SingleOrDefaultAsync(h => h.ReservationId == reservationId, ct);

    public Task<bool> HoldExistsAsync(Guid reservationId, CancellationToken ct) =>
        db.Holds.AnyAsync(h => h.ReservationId == reservationId, ct);

    public void AddHold(StockHold hold) => db.Holds.Add(hold);
}
