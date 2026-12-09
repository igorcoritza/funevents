using FunEvents.Messaging;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.OutboxRelay;

/// <summary>
/// The relay only knows the Outbox table of the database of the service it serves.
/// It has no migrations: the table is created and migrated by the service itself.
/// </summary>
public class RelayDbContext(DbContextOptions<RelayDbContext> options) : DbContext(options)
{
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder b) => b.AddOutbox();
}
