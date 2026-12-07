using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Messaging;

public static class OutboxExtensions
{
    /// <summary>
    /// Añade un mensaje al outbox. NO guarda: se persiste con el SaveChanges del caso de uso,
    /// en la misma transacción que el resto de cambios. Eso es lo que da la atomicidad.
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
        });
    }
}
