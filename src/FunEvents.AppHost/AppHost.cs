var builder = DistributedApplication.CreateBuilder(args);

// Un único contenedor SQL Server en desarrollo, pero UNA BASE DE DATOS POR SERVICIO:
// cada servicio es el único que accede a la suya.
var sql = builder.AddSqlServer("sql");
var catalogDb = sql.AddDatabase("catalogdb");
var inventoryDb = sql.AddDatabase("inventorydb");
var reservationsDb = sql.AddDatabase("reservationsdb");

builder.AddDotnetProject("catalog", "../Catalog/FunEvents.Catalog.Api/FunEvents.Catalog.Api.csproj")
    .WithReference(catalogDb)
    .WaitFor(catalogDb);

builder.AddDotnetProject("inventory", "../Inventory/FunEvents.Inventory.Api/FunEvents.Inventory.Api.csproj")
    .WithReference(inventoryDb)
    .WaitFor(inventoryDb);

builder.AddDotnetProject("reservations", "../Reservations/FunEvents.Reservations.Api/FunEvents.Reservations.Api.csproj")
    .WithReference(reservationsDb)
    .WaitFor(reservationsDb);

builder.Build().Run();
