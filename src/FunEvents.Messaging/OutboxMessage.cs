namespace FunEvents.Messaging;

/// <summary>
/// Mensaje pendiente de publicar. Se guarda en la MISMA transacción que el cambio de negocio
/// que lo origina; un proceso aparte (FunEvents.OutboxRelay) lo publica en Service Bus.
/// </summary>
public class OutboxMessage
{
    public Guid Id { get; set; }
    /// <summary>Cola de Service Bus de destino.</summary>
    public required string Destination { get; set; }
    /// <summary>Nombre del tipo del mensaje (se envía como Subject).</summary>
    public required string Type { get; set; }
    public required string Payload { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ProcessedAt { get; set; }
    public int Attempts { get; set; }
    /// <summary>Reclamo temporal: mientras sea futuro, otra instancia del relay no toca este mensaje.</summary>
    public DateTime? LockedUntil { get; set; }
    /// <summary>Token de concurrencia: si dos relays reclaman la misma fila, solo uno guarda.</summary>
    public byte[] RowVersion { get; set; } = [];
}
