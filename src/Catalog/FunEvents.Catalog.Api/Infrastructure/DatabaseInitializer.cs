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
            db.Events.AddRange(
                Event.Create("ROCK2026", "Rock Festival 2026", new DateTime(2026, 7, 10, 21, 0, 0, DateTimeKind.Utc), capacity: 100),
                Event.Create("TEATRO2026", "Theatre play (small capacity)", new DateTime(2026, 9, 5, 20, 0, 0, DateTimeKind.Utc), capacity: 5));
            await db.SaveChangesAsync();
        }
    }
}
