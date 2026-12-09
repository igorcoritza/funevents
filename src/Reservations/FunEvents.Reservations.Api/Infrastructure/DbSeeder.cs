using FunEvents.Reservations.Domain;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Reservations.Api.Infrastructure;

public static class DbSeeder
{
    /// <summary>Applies migrations and loads sample buyers (idempotent).</summary>
    public static async Task MigrateAndSeedAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ReservationsDbContext>();
        await db.Database.MigrateAsync();

        if (!await db.Buyers.AnyAsync())
        {
            db.Buyers.AddRange(Buyer.Create("U001", "Ana Garcia"), Buyer.Create("U002", "Luis Perez"));
            await db.SaveChangesAsync();
        }
    }
}
