namespace FunEvents.Messaging;

/// <summary>Mensajes ya procesados. Evita ejecutar dos veces un mensaje entregado más de una vez.</summary>
public class InboxMessage
{
    public Guid MessageId { get; set; }
    public required string Type { get; set; }
    public DateTime ProcessedAt { get; set; }
}
