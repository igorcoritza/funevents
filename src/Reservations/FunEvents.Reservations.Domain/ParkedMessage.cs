namespace FunEvents.Reservations.Domain;

/// <summary>
/// A dead-lettered message this service could not interpret (unknown type or unreadable body). It is stored here, with
/// everything needed to investigate it, and removed from the dead-letter queue, so nothing is lost and nothing loops.
/// The key is the Service Bus MessageId, so storing the same message twice is harmless (idempotent).
/// </summary>
public class ParkedMessage
{
    private ParkedMessage() { }

    public string MessageId { get; private set; } = "";
    public string Queue { get; private set; } = "";
    public string? Subject { get; private set; }
    public string Body { get; private set; } = "";
    public string? DeadLetterReason { get; private set; }
    public DateTime ParkedAt { get; private set; }

    public static ParkedMessage Create(string messageId, string queue, string? subject, string body, string? reason, DateTime nowUtc) =>
        new() { MessageId = messageId, Queue = queue, Subject = subject, Body = body, DeadLetterReason = reason, ParkedAt = nowUtc };
}

public interface IParkedMessageRepository
{
    Task<bool> ExistsAsync(string messageId, CancellationToken ct);
    void Add(ParkedMessage message);
}
