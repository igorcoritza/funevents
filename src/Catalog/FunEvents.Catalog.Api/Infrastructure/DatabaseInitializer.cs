using FunEvents.Catalog.Domain;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Catalog.Api.Infrastructure;

/// <summary>
/// Creates/updates the schema and loads demo data. Together with the repositories and the DbContext, this is the
/// only place that touches the DbContext directly: migrations and seeding are infrastructure, not use cases.
/// Endpoints, handlers and the domain use repositories instead.
/// </summary>
public static class DatabaseInitializer
{
    /// <summary>Applies migrations and loads sample data (idempotent).</summary>
    public static async Task MigrateAndSeedAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        await db.Database.MigrateAsync();

        if (!await db.Events.AnyAsync())
        {
            // Dates are relative to the first start so the demo events are always in the future (or, for the archived one, the past).
            var now = DateTime.UtcNow;
            db.Events.AddRange(
                Event.Create("ROCK2026", "Rock Festival 2026", now.AddMonths(6), capacity: 100),
                Event.Create("TEATRO2026", "Theatre play (small capacity)", now.AddMonths(3), capacity: 5),
                Event.Create("ARCHIVED2025", "Past concert (already held)", now.AddMonths(-1), capacity: 50)); // cannot be booked
            await db.SaveChangesAsync();
        }
    }
}
