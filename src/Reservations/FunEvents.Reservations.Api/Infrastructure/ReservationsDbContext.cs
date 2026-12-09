using FunEvents.Messaging;
using FunEvents.Reservations.Domain;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Reservations.Api.Infrastructure;

public class ReservationsDbContext(DbContextOptions<ReservationsDbContext> options) : DbContext(options)
{
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<Buyer> Buyers => Set<Buyer>();
    public DbSet<ParkedMessage> ParkedMessages => Set<ParkedMessage>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.AddMessaging(); // Outbox and Inbox tables (the relay reads the Outbox; the consumer uses the Inbox)

        b.Entity<Buyer>(e =>
        {
            e.ToTable("Buyers");
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(50);
            e.Property(x => x.Name).HasMaxLength(200);
        });

        b.Entity<ParkedMessage>(e =>
        {
            e.ToTable("ParkedMessages");
            e.HasKey(x => x.MessageId);
            e.Property(x => x.MessageId).HasMaxLength(200);
            e.Property(x => x.Queue).HasMaxLength(100);
            e.Property(x => x.Subject).HasMaxLength(200);
            e.Property(x => x.DeadLetterReason).HasMaxLength(500);
        });

        b.Entity<Reservation>(e =>
        {
            e.ToTable("Reservations");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.EventCode).HasMaxLength(50);
            e.Property(x => x.BuyerCode).HasMaxLength(50);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.RejectionReason).HasMaxLength(200);
            e.Property(x => x.RowVersion).IsRowVersion();
        });
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder c) =>
        c.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
}

/// <summary>Dates are always stored and read as UTC.</summary>
public class UtcDateTimeConverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>(
    v => v.ToUniversalTime(), v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
