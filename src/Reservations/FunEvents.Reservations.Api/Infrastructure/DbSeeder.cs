using FunEvents.Reservations.Domain;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Reservations.Api.Infrastructure;

public static class DbSeeder
{
    /// <summary>Aplica migraciones y carga compradores de ejemplo (idempotente).</summary>
    public static async Task MigrateAndSeedAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ReservationsDbContext>();
        await db.Database.MigrateAsync();

        if (!await db.Buyers.AnyAsync())
        {
            db.Buyers.AddRange(Buyer.Create("U001", "Ana García"), Buyer.Create("U002", "Luis Pérez"));
            await db.SaveChangesAsync();
        }
    }
}
