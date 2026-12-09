using Microsoft.EntityFrameworkCore;

namespace FunEvents.Messaging;

public static class ModelBuilderExtensions
{
    /// <summary>Outbox table. Used by the service (writes) and by the relay (reads and marks).</summary>
    public static ModelBuilder AddOutbox(this ModelBuilder b)
    {
        b.Entity<OutboxMessage>(e =>
        {
            e.ToTable("Outbox");
            e.HasKey(x => x.Id);
            e.Property(x => x.Destination).HasMaxLength(200);
            e.Property(x => x.Type).HasMaxLength(200);
            e.Property(x => x.TraceParent).HasMaxLength(100);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasIndex(x => new { x.ProcessedAt, x.CreatedAt });
        });
        return b;
    }

    /// <summary>Inbox table. Only used by the service that consumes messages.</summary>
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
