namespace FunEvents.Inventory.Domain;

public interface IInventoryRepository
{
    Task<EventStock?> GetStockAsync(string eventCode, CancellationToken ct);
    Task<StockHold?> GetHoldAsync(Guid reservationId, CancellationToken ct);
    Task<bool> HoldExistsAsync(Guid reservationId, CancellationToken ct);
    void AddHold(StockHold hold);
}
