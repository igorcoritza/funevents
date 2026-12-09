namespace FunEvents.Contracts;

// Messages between services (Reservations <-> Inventory) and shared HTTP responses.
// The type name is the message "Subject" in Service Bus.

/// <summary>Reservations -> Inventory (queue "inventory"): asks to hold tickets.</summary>
public record ReservationRequested(Guid ReservationId, string EventCode, int Quantity);

/// <summary>Inventory -> Reservations (queue "reservations"): the tickets were held.</summary>
public record StockReserved(Guid ReservationId);

/// <summary>Inventory -> Reservations (queue "reservations"): not enough tickets.</summary>
public record StockRejected(Guid ReservationId, string Reason);

/// <summary>
/// Reservations -> Inventory (queue "inventory"): the reservation FAILED for good (one of its messages ended in the
/// dead-letter queue). Inventory releases the tickets if it had already held them, or records that this reservation
/// must never be granted (a late request).
/// </summary>
public record ReservationFailed(Guid ReservationId, string EventCode, int Quantity);

public record AvailabilityResponse(string EventCode, int Available);

/// <summary>Body of POST /v1/events/{code}/reservations.</summary>
public record CreateReservationRequest(string UserCode, int Quantity);

/// <summary>Status = Pending | Confirmed | Rejected. RejectionReason only when Rejected.</summary>
public record ReservationResponse(Guid Id, string EventCode, string UserCode, int Quantity, string Status, string? RejectionReason);
