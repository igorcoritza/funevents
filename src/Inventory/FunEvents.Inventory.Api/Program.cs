using FunEvents.Contracts;
using FunEvents.Inventory.Api.Endpoints;
using FunEvents.Inventory.Api.Handlers;
using FunEvents.Inventory.Api.Infrastructure;
using FunEvents.Inventory.Domain;
using FunEvents.Messaging;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults(); // OpenTelemetry, health checks, resilience, service discovery

// ONLY place in the application that knows the database type.
// The rest of the code (domain, repositories, endpoints) only depends on Entity Framework Core
// abstractions and does not know whether SQL Server, PostgreSQL or anything else is underneath.
// Switching databases = changing the EF Core provider NuGet package
// (Aspire.Microsoft.EntityFrameworkCore.SqlServer) and this line, nothing else.
builder.AddSqlServerDbContext<InventoryDbContext>("inventorydb");

// Service Bus: the service only writes to its outbox (published by FunEvents.OutboxRelay)
// and consumes the messages of its queue.
builder.AddAzureServiceBusClient("messaging");
builder.Services.AddUnitOfWork<InventoryDbContext>();
builder.Services.AddScoped<IInventoryRepository, InventoryRepository>();
builder.Services.AddMessageHandler<ReservationRequested, ReservationRequestedHandler>();
builder.Services.AddMessageHandler<ReservationFailed, ReservationFailedHandler>();
builder.Services.AddMessageConsumer<InventoryDbContext>("inventory");

builder.Services.AddProblemDetails();

var app = builder.Build();

app.UseExceptionHandler();
app.MapDefaultEndpoints(); // /health and /alive
app.MapAvailabilityEndpoints();

await app.MigrateAndSeedAsync();

app.Run();
