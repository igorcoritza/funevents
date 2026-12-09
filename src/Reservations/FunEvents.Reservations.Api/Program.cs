using FunEvents.Contracts;
using FunEvents.Reservations.Api.Clients;
using FunEvents.Reservations.Api.Endpoints;
using FunEvents.Reservations.Api.Handlers;
using FunEvents.Reservations.Api.Infrastructure;
using FunEvents.Messaging;
using FunEvents.Reservations.Domain;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults(); // OpenTelemetry, health checks, resilience, service discovery

// ONLY place in the application that knows the database type.
// The rest of the code (domain, repositories, endpoints) only depends on Entity Framework Core
// abstractions and does not know whether SQL Server, PostgreSQL or anything else is underneath.
// Switching databases = changing the EF Core provider NuGet package
// (Aspire.Microsoft.EntityFrameworkCore.SqlServer) and this line, nothing else.
builder.AddSqlServerDbContext<ReservationsDbContext>("reservationsdb");

// Service Bus: the service only writes to its outbox (published by FunEvents.OutboxRelay)
// and consumes the messages of its queue.
builder.AddAzureServiceBusClient("messaging");
builder.Services.AddUnitOfWork<ReservationsDbContext>();
builder.Services.AddScoped<IReservationRepository, ReservationRepository>();
builder.Services.AddScoped<IBuyerRepository, BuyerRepository>();
builder.Services.AddScoped<IParkedMessageRepository, ParkedMessageRepository>();
builder.Services.AddMessageHandler<StockReserved, StockReservedHandler>();
builder.Services.AddMessageHandler<StockRejected, StockRejectedHandler>();
builder.Services.AddMessageConsumer<ReservationsDbContext>("reservations");

// The only synchronous call: check that the event exists in Catalog (address resolved by Aspire).
builder.Services.AddHttpClient<CatalogClient>(c => c.BaseAddress = new Uri("https+http://catalog"));

builder.Services.AddHostedService<DeadLetterWorker>(); // rejects reservations whose messages were dead-lettered

builder.Services.AddProblemDetails();

var app = builder.Build();

app.UseExceptionHandler();
app.MapDefaultEndpoints(); // /health and /alive
app.MapReservationEndpoints();

await app.MigrateAndSeedAsync();

app.Run();
