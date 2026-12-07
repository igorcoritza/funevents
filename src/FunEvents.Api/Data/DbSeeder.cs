using FunEvents.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Api.Data;

public static class DbSeeder
{
    /// <summary>Aplica migraciones y carga datos de ejemplo (idempotente).</summary>
    public static async Task MigrateAndSeedAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FunEventsDbContext>();
        await db.Database.MigrateAsync();

        if (!await db.Events.AnyAsync())
        {
            db.Events.AddRange(
                new Event { Code = "ROCK2026", Name = "Festival Rock 2026", StartsAt = new DateTime(2026, 7, 10, 21, 0, 0, DateTimeKind.Utc), Capacity = 100, Available = 100 },
                new Event { Code = "TEATRO2026", Name = "Obra de teatro (aforo reducido)", StartsAt = new DateTime(2026, 9, 5, 20, 0, 0, DateTimeKind.Utc), Capacity = 5, Available = 5 });
        }

        if (!await db.Users.AnyAsync())
        {
            db.Users.AddRange(
                new User { Code = "U001", Name = "Ana García" },
                new User { Code = "U002", Name = "Luis Pérez" });
        }

        await db.SaveChangesAsync();
    }
}
