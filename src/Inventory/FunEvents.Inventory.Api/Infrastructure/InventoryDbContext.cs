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
        b.AddMessaging(); // Outbox and Inbox tables (the relay reads the Outbox; the consumer uses the Inbox)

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
