using FunEvents.Inventory.Domain;
using FunEvents.Messaging;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Inventory.Api.Infrastructure;

public class InventoryDbContext(DbContextOptions<InventoryDbContext> options) : DbContext(options)
{
    public DbSet<EventStock> Stocks => Set<EventStock>();
    public DbSet<StockHold> Holds => Set<StockHold>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.AddMessaging(); // tablas Outbox e Inbox (el relay lee el Outbox; el consumidor usa el Inbox)

        b.Entity<EventStock>(e =>
        {
            e.ToTable("EventStocks");
            e.HasIndex(x => x.EventCode).IsUnique();
            e.Property(x => x.EventCode).HasMaxLength(50);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        b.Entity<StockHold>(e =>
        {
            e.ToTable("StockHolds");
            e.HasKey(x => x.ReservationId);
            e.Property(x => x.ReservationId).ValueGeneratedNever();
            e.Property(x => x.EventCode).HasMaxLength(50);
        });
    }
}
