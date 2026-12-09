using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FunEvents.Inventory.Api.Infrastructure;

/// <summary>
/// Only for `dotnet ef migrations`: it never connects to a real database.
/// Together with Program.cs, it is the only place that names the provider (UseSqlServer);
/// the application itself is database-agnostic. If the provider changes,
/// update it here and regenerate the migrations, which are provider-specific.
/// </summary>
public class DesignTimeFactory : IDesignTimeDbContextFactory<InventoryDbContext>
{
    public InventoryDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<InventoryDbContext>()
            .UseSqlServer("Server=.;Database=design-time-only")
            .Options);
}
