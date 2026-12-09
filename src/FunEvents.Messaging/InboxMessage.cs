namespace FunEvents.Messaging;

/// <summary>Messages already processed. Prevents running a message twice when it is delivered more than once.</summary>
public class InboxMessage
{
    public Guid MessageId { get; set; }
    public required string Type { get; set; }
    public DateTime ProcessedAt { get; set; }
}
