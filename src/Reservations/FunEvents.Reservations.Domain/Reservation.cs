namespace FunEvents.Reservations.Domain;

/// <summary>
/// Reserva de entradas. Nace Pending y pasa UNA sola vez a Confirmed o Rejected.
/// Referencia al evento y al comprador por su código de negocio, no por Id (otros servicios).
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
            throw new DomainException($"La cantidad debe estar entre 1 y {MaxQuantity}.");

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

    /// <summary>Idempotente: solo actúa desde Pending. Devuelve false si ya estaba resuelta.</summary>
    public bool Confirm()
    {
        if (Status != ReservationStatus.Pending) return false;
        Status = ReservationStatus.Confirmed;
        return true;
    }

    /// <summary>Idempotente: solo actúa desde Pending. Devuelve false si ya estaba resuelta.</summary>
    public bool Reject(string reason)
    {
        if (Status != ReservationStatus.Pending) return false;
        Status = ReservationStatus.Rejected;
        RejectionReason = reason;
        return true;
    }
}
