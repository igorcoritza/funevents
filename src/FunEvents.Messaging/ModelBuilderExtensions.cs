using Microsoft.EntityFrameworkCore;

namespace FunEvents.Messaging;

public static class ModelBuilderExtensions
{
    /// <summary>Tabla Outbox. La usan el servicio (escribe) y el relay (lee y marca).</summary>
    public static ModelBuilder AddOutbox(this ModelBuilder b)
    {
        b.Entity<OutboxMessage>(e =>
        {
            e.ToTable("Outbox");
            e.HasKey(x => x.Id);
            e.Property(x => x.Destination).HasMaxLength(200);
            e.Property(x => x.Type).HasMaxLength(200);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.ProcessedAt, x.CreatedAt });
        });
        return b;
    }

    /// <summary>Tabla Inbox. Solo la usa el servicio que consume mensajes.</summary>
    public static ModelBuilder AddInbox(this ModelBuilder b)
    {
        b.Entity<InboxMessage>(e =>
        {
            e.ToTable("Inbox");
            e.HasKey(x => x.MessageId);
            e.Property(x => x.Type).HasMaxLength(200);
        });
        return b;
    }

    public static ModelBuilder AddMessaging(this ModelBuilder b) => b.AddOutbox().AddInbox();
}
