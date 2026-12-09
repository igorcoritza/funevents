using FunEvents.Reservations.Domain;
using Microsoft.EntityFrameworkCore;

namespace FunEvents.Reservations.Api.Infrastructure;

/// <summary>
/// Creates/updates the schema and loads demo data. Together with the repositories and the DbContext, this is the
/// only place that touches the DbContext directly: migrations and seeding are infrastructure, not use cases.
/// Endpoints, handlers and the domain use repositories instead.
/// </summary>
public static class DatabaseInitializer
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
