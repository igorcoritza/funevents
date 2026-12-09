using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Messaging;

public static class OutboxExtensions
{
    /// <summary>
    /// Adds a message to the outbox. It does NOT save: it is persisted by the use case's SaveChanges,
    /// in the same transaction as the rest of the changes. That is what gives atomicity.
    /// </summary>
    public static void AddToOutbox<TMessage>(this DbContext db, string destination, TMessage message, Guid? id = null)
        where TMessage : notnull
    {
        db.Set<OutboxMessage>().Add(new OutboxMessage
        {
            Id = id ?? Guid.NewGuid(),
            Destination = destination,
            Type = typeof(TMessage).Name,
            Payload = JsonSerializer.Serialize(message),
            CreatedAt = DateTime.UtcNow,
            TraceParent = Activity.Current?.Id, // continues the same trace when the message is published and consumed
        });
    }
}
