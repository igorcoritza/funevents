namespace FunEvents.Inventory.Domain;

/// <summary>
/// Available tickets of an event. It is the only place where capacity is deducted.
/// RowVersion (concurrency token) is configured by the infrastructure: if two processes try to
/// deduct at the same time from the same value, one fails on save and retries with fresh data.
/// </summary>
public class EventStock
{
    private EventStock() { }

    public int Id { get; private set; }
    public string EventCode { get; private set; } = "";
    public int Available { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public static EventStock Create(string eventCode, int capacity)
    {
        if (capacity < 0) throw new ArgumentOutOfRangeException(nameof(capacity));
        return new EventStock { EventCode = eventCode.Trim().ToUpperInvariant(), Available = capacity };
    }

    /// <summary>Deducts tickets if there are enough. Invariant: Available is never negative.</summary>
    public bool TryReserve(int quantity)
    {
        if (quantity <= 0 || quantity > Available) return false;
        Available -= quantity;
        return true;
    }

    /// <summary>Gives tickets back (a reservation that will never be confirmed). Non-positive quantities are ignored.</summary>
    public void Release(int quantity)
    {
        if (quantity > 0) Available += quantity;
    }
}
