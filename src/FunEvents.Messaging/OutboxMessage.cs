namespace FunEvents.Messaging;

/// <summary>
/// Message pending publication. It is saved in the SAME transaction as the business change
/// that originates it; a separate process (FunEvents.OutboxRelay) publishes it to Service Bus.
/// </summary>
public class OutboxMessage
{
    public Guid Id { get; set; }
    /// <summary>Destination Service Bus queue.</summary>
    public required string Destination { get; set; }
    /// <summary>Message type name (sent as the Subject).</summary>
    public required string Type { get; set; }
    public required string Payload { get; set; }
    public DateTime CreatedAt { get; set; }
    /// <summary>W3C trace context of whoever created the message, so the trace continues after publication.</summary>
    public string? TraceParent { get; set; }
    public DateTime? ProcessedAt { get; set; }
    public int Attempts { get; set; }
    /// <summary>Temporary claim: while it is in the future, another relay instance does not touch this message.</summary>
    public DateTime? LockedUntil { get; set; }
    /// <summary>Concurrency token: if two relays claim the same row, only one saves.</summary>
    public byte[] RowVersion { get; set; } = [];
}
