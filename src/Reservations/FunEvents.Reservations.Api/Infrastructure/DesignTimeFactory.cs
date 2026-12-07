using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FunEvents.Reservations.Api.Infrastructure;

/// <summary>
/// Solo para `dotnet ef migrations`: no se conecta a ninguna base de datos real.
/// Junto con Program.cs, es el único sitio que nombra el proveedor (UseSqlServer);
/// la aplicación en sí es agnóstica de la base de datos. Si se cambia de proveedor,
/// hay que actualizarlo aquí y regenerar las migraciones, que son específicas del proveedor.
/// </summary>
public class DesignTimeFactory : IDesignTimeDbContextFactory<ReservationsDbContext>
{
    public ReservationsDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<ReservationsDbContext>()
            .UseSqlServer("Server=.;Database=design-time-only")
            .Options);
}
