using FunEvents.Catalog.Domain;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Catalog.Api.Infrastructure;

public static class DbSeeder
{
    /// <summary>Aplica migraciones y carga datos de ejemplo (idempotente).</summary>
    public static async Task MigrateAndSeedAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        await db.Database.MigrateAsync();

        if (!await db.Events.AnyAsync())
        {
            db.Events.AddRange(
                Event.Create("ROCK2026", "Festival Rock 2026", new DateTime(2026, 7, 10, 21, 0, 0, DateTimeKind.Utc), capacity: 100),
                Event.Create("TEATRO2026", "Obra de teatro (aforo reducido)", new DateTime(2026, 9, 5, 20, 0, 0, DateTimeKind.Utc), capacity: 5));
            await db.SaveChangesAsync();
        }
    }
}
