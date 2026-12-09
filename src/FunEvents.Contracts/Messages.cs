namespace FunEvents.Contracts;

// Mensajes entre servicios (Reservations <-> Inventory) y respuestas HTTP compartidas.
// El nombre del tipo es el "Subject" del mensaje en Service Bus.

/// <summary>Reservations -> Inventory (cola "inventory"): pide bloquear entradas.</summary>
public record ReservationRequested(Guid ReservationId, string EventCode, int Quantity);

/// <summary>Inventory -> Reservations (cola "reservations"): las entradas quedaron bloqueadas.</summary>
public record StockReserved(Guid ReservationId);

/// <summary>Inventory -> Reservations (cola "reservations"): no hay entradas suficientes.</summary>
public record StockRejected(Guid ReservationId, string Reason);

public record AvailabilityResponse(string EventCode, int Available);

/// <summary>Cuerpo de POST /v1/events/{code}/reservations.</summary>
public record CreateReservationRequest(string UserCode, int Quantity);

/// <summary>Estado = Pending | Confirmed | Rejected. RejectionReason solo si Rejected.</summary>
public record ReservationResponse(Guid Id, string EventCode, string UserCode, int Quantity, string Status, string? RejectionReason);
