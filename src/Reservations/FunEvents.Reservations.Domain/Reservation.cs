namespace FunEvents.Reservations.Domain;

/// <summary>
/// Ticket reservation. Starts as Pending and moves ONCE to Confirmed or Rejected.
/// References the event and the buyer by their business code, not by Id (other services).
/// </summary>
public class Reservation
{
    public const int MaxQuantity = 10;

    private Reservation() { }

    public Guid Id { get; private set; }
    public string EventCode { get; private set; } = "";
    public string BuyerCode { get; private set; } = "";
    public int Quantity { get; private set; }
    public ReservationStatus Status { get; private set; }
    public string? RejectionReason { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public static Reservation Create(string eventCode, string buyerCode, int quantity)
    {
        if (quantity is < 1 or > MaxQuantity)
            throw new DomainException($"The quantity must be between 1 and {MaxQuantity}.");

        return new Reservation
        {
            Id = Guid.NewGuid(),
            EventCode = eventCode.Trim().ToUpperInvariant(),
            BuyerCode = buyerCode.Trim().ToUpperInvariant(),
            Quantity = quantity,
            Status = ReservationStatus.Pending,
            CreatedAt = DateTime.UtcNow,
        };
    }

    /// <summary>Idempotent: only acts from Pending. Returns false if it was already resolved.</summary>
    public bool Confirm()
    {
        if (Status != ReservationStatus.Pending) return false;
        Status = ReservationStatus.Confirmed;
        return true;
    }

    /// <summary>Idempotent: only acts from Pending. Returns false if it was already resolved.</summary>
    public bool Reject(string reason)
    {
        if (Status != ReservationStatus.Pending) return false;
        Status = ReservationStatus.Rejected;
        RejectionReason = reason;
        return true;
    }
}
