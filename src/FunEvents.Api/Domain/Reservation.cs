namespace FunEvents.Api.Domain;

public enum ReservationStatus { Pending, Confirmed, Expired, Cancelled }

public class Reservation
{
    public Guid Id { get; set; }
    public int EventId { get; set; }
    public Event? Event { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public int Quantity { get; set; }
    public ReservationStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
}
