var builder = DistributedApplication.CreateBuilder(args);

// A single SQL Server container in development, but ONE DATABASE PER SERVICE:
// each service is the only one that accesses its own.
var sql = builder.AddSqlServer("sql");
var catalogDb = sql.AddDatabase("catalogdb");
var inventoryDb = sql.AddDatabase("inventorydb");
var reservationsDb = sql.AddDatabase("reservationsdb");

// Azure Service Bus (local emulator). One queue per consuming service.
var bus = builder.AddAzureServiceBus("messaging").RunAsEmulator();
// The Aspire resource name must be unique, hence the "-queue" suffix; the real queue has the same name as the service.
bus.AddServiceBusQueue("inventory-queue", queueName: "inventory");       // receives ReservationRequested
bus.AddServiceBusQueue("reservations-queue", queueName: "reservations"); // receives StockReserved / StockRejected

var catalog = builder.AddDotnetProject("catalog", "../Catalog/FunEvents.Catalog.Api/FunEvents.Catalog.Api.csproj")
    .WithReference(catalogDb)
    .WaitFor(catalogDb);

var inventory = builder.AddDotnetProject("inventory", "../Inventory/FunEvents.Inventory.Api/FunEvents.Inventory.Api.csproj")
    .WithReference(inventoryDb).WaitFor(inventoryDb)
    .WithReference(bus).WaitFor(bus);

var reservations = builder.AddDotnetProject("reservations", "../Reservations/FunEvents.Reservations.Api/FunEvents.Reservations.Api.csproj")
    .WithReference(reservationsDb).WaitFor(reservationsDb)
    .WithReference(bus).WaitFor(bus)
    .WithReference(catalog).WaitFor(catalog); // HTTP call to validate that the event exists

// Same project (FunEvents.OutboxRelay), one instance per service: each one reads the outbox of ITS OWN database.
// To run more instances of a relay, add another resource with the same project and the same "outboxdb" reference
// (for example "inventory-relay-2"); the batch claim makes that safe. WithReplicas(n) did not start a second
// instance with this AppHost, so it is not used.
var relayProject = "../FunEvents.OutboxRelay/FunEvents.OutboxRelay.csproj";

builder.AddDotnetProject("inventory-relay", relayProject)
    .WithReference(inventoryDb, connectionName: "outboxdb")
    .WithReference(bus)
    .WaitFor(inventory) // the service creates the tables with its migrations
    .WaitFor(bus);

builder.AddDotnetProject("reservations-relay", relayProject)
    .WithReference(reservationsDb, connectionName: "outboxdb")
    .WithReference(bus)
    .WaitFor(reservations)
    .WaitFor(bus);

// Single entry point (/v1/*) for all clients. It only routes, it has no logic.
builder.AddDotnetProject("gateway", "../FunEvents.Gateway/FunEvents.Gateway.csproj")
    .WithReference(catalog).WaitFor(catalog)
    .WithReference(inventory).WaitFor(inventory)
    .WithReference(reservations).WaitFor(reservations)
    .WithEndpoint("http", e => e.Port = 5080); // fixed port: it is the URL clients use by default

builder.Build().Run();
