namespace FunEvents.Inventory.Domain;

/// <summary>
/// Result of processing a reservation request. The key is the ReservationId, so processing
/// the same reservation twice never deducts twice (business-level idempotency).
/// </summary>
public class StockHold
{
    private StockHold() { }

    public Guid ReservationId { get; private set; }
    public string EventCode { get; private set; } = "";
    public int Quantity { get; private set; }
    public bool Granted { get; private set; }

    public static StockHold Create(Guid reservationId, string eventCode, int quantity, bool granted) =>
        new() { ReservationId = reservationId, EventCode = eventCode, Quantity = quantity, Granted = granted };
}
