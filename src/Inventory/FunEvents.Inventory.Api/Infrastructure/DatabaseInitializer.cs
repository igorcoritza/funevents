using FunEvents.Inventory.Domain;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Inventory.Api.Infrastructure;

/// <summary>
/// Creates/updates the schema and loads demo data. Together with the repositories and the DbContext, this is the
/// only place that touches the DbContext directly: migrations and seeding are infrastructure, not use cases.
/// Endpoints, handlers and the domain use repositories instead.
/// </summary>
public static class DatabaseInitializer
{
    /// <summary>Applies migrations and loads the initial capacity (idempotent). Same events as the Catalog seed.</summary>
    public static async Task MigrateAndSeedAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
        await db.Database.MigrateAsync();

        if (!await db.Stocks.AnyAsync())
        {
            db.Stocks.AddRange(EventStock.Create("ROCK2026", 100), EventStock.Create("TEATRO2026", 5));
            await db.SaveChangesAsync();
        }
    }
}
