using FunEvents.Inventory.Domain;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Inventory.Api.Infrastructure;

public static class DbSeeder
{
    /// <summary>Aplica migraciones y carga el aforo inicial (idempotente). Mismos eventos que el seed de Catalog.</summary>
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
