var builder = DistributedApplication.CreateBuilder(args);

// Un único contenedor SQL Server en desarrollo, pero UNA BASE DE DATOS POR SERVICIO:
// cada servicio es el único que accede a la suya.
var sql = builder.AddSqlServer("sql");
var catalogDb = sql.AddDatabase("catalogdb");
var inventoryDb = sql.AddDatabase("inventorydb");
var reservationsDb = sql.AddDatabase("reservationsdb");

// Azure Service Bus (emulador local). Una cola por servicio consumidor.
var bus = builder.AddAzureServiceBus("messaging").RunAsEmulator();
// El nombre del recurso de Aspire debe ser único, por eso termina en "-queue"; la cola real se llama igual que el servicio.
bus.AddServiceBusQueue("inventory-queue", queueName: "inventory");       // recibe ReservationRequested
bus.AddServiceBusQueue("reservations-queue", queueName: "reservations"); // recibe StockReserved / StockRejected

var catalog = builder.AddDotnetProject("catalog", "../Catalog/FunEvents.Catalog.Api/FunEvents.Catalog.Api.csproj")
    .WithReference(catalogDb)
    .WaitFor(catalogDb);

var inventory = builder.AddDotnetProject("inventory", "../Inventory/FunEvents.Inventory.Api/FunEvents.Inventory.Api.csproj")
    .WithReference(inventoryDb).WaitFor(inventoryDb)
    .WithReference(bus).WaitFor(bus);

var reservations = builder.AddDotnetProject("reservations", "../Reservations/FunEvents.Reservations.Api/FunEvents.Reservations.Api.csproj")
    .WithReference(reservationsDb).WaitFor(reservationsDb)
    .WithReference(bus).WaitFor(bus)
    .WithReference(catalog).WaitFor(catalog); // llamada HTTP para validar que el evento existe

// Mismo proyecto (FunEvents.OutboxRelay), una instancia por servicio: cada una lee el outbox de SU base de datos.
// Se escalan por separado con WithReplicas(n).
var relayProject = "../FunEvents.OutboxRelay/FunEvents.OutboxRelay.csproj";

builder.AddDotnetProject("inventory-relay", relayProject)
    .WithReference(inventoryDb, connectionName: "outboxdb")
    .WithReference(bus)
    .WaitFor(inventory) // el servicio crea las tablas con sus migraciones
    .WaitFor(bus);

builder.AddDotnetProject("reservations-relay", relayProject)
    .WithReference(reservationsDb, connectionName: "outboxdb")
    .WithReference(bus)
    .WaitFor(reservations)
    .WaitFor(bus);

// Punto de entrada único (/v1/*) para todos los clientes. Solo enruta, no tiene lógica.
builder.AddDotnetProject("gateway", "../FunEvents.Gateway/FunEvents.Gateway.csproj")
    .WithReference(catalog).WaitFor(catalog)
    .WithReference(inventory).WaitFor(inventory)
    .WithReference(reservations).WaitFor(reservations)
    .WithEndpoint("http", e => e.Port = 5080); // puerto fijo: es la URL que usan por defecto los clientes

builder.Build().Run();
