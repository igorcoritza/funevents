namespace FunEvents.Reservations.Domain;

/// <summary>
/// Ticket reservation. Starts as Pending and moves ONCE to Confirmed or Rejected
/// (Rejected also covers a reservation whose processing failed for good, see the dead-letter worker).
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
    /// <summary>Concurrency token (configured by the infrastructure): a confirmation and a failure cannot both win.</summary>
    public byte[] RowVersion { get; private set; } = [];

    /// <summary>An event that has started (or starts right now) cannot be booked anymore.</summary>
    public static bool HasStarted(DateTime eventStartsAtUtc, DateTime nowUtc) => eventStartsAtUtc <= nowUtc;

    public static Reservation Create(string eventCode, string buyerCode, int quantity, DateTime eventStartsAtUtc, DateTime nowUtc)
    {
        if (quantity is < 1 or > MaxQuantity)
            throw new DomainException($"The quantity must be between 1 and {MaxQuantity}.");
        if (HasStarted(eventStartsAtUtc, nowUtc))
            throw new DomainException("The event has already started.");

        return new Reservation
        {
            Id = Guid.NewGuid(),
            EventCode = eventCode.Trim().ToUpperInvariant(),
            BuyerCode = buyerCode.Trim().ToUpperInvariant(),
            Quantity = quantity,
            Status = ReservationStatus.Pending,
            CreatedAt = nowUtc,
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
