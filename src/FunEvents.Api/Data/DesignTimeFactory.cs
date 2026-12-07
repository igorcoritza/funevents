using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FunEvents.Api.Data;

/// <summary>
/// Solo para `dotnet ef migrations`: no se conecta a ninguna base de datos real.
/// Junto con Program.cs, es el único sitio que nombra el proveedor (UseSqlServer);
/// la aplicación en sí es agnóstica de la base de datos. Si se cambia de proveedor,
/// hay que actualizarlo aquí y regenerar las migraciones, que son específicas del proveedor.
/// </summary>
public class DesignTimeFactory : IDesignTimeDbContextFactory<FunEventsDbContext>
{
    public FunEventsDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<FunEventsDbContext>()
            .UseSqlServer("Server=.;Database=design-time-only")
            .Options);
}
