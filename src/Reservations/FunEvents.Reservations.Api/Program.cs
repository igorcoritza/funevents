using FunEvents.Contracts;
using FunEvents.Reservations.Api.Clients;
using FunEvents.Reservations.Api.Endpoints;
using FunEvents.Reservations.Api.Handlers;
using FunEvents.Reservations.Api.Infrastructure;
using FunEvents.Messaging;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults(); // OpenTelemetry, health checks, resiliencia, service discovery

// ÚNICO punto de la aplicación que conoce el tipo de base de datos.
// El resto del código (dominio, DbContext, endpoints) solo depende de abstracciones de
// Entity Framework Core y no sabe si por debajo hay SQL Server, PostgreSQL u otra.
// Cambiar de base de datos = cambiar el paquete NuGet del proveedor de EF Core
// (Aspire.Microsoft.EntityFrameworkCore.SqlServer) y esta línea, nada más.
builder.AddSqlServerDbContext<ReservationsDbContext>("reservationsdb");

// Service Bus: el servicio solo escribe en su outbox (lo publica FunEvents.OutboxRelay)
// y consume los mensajes de su cola.
builder.AddAzureServiceBusClient("messaging");
builder.Services.AddMessageHandler<StockReserved, StockReservedHandler>();
builder.Services.AddMessageHandler<StockRejected, StockRejectedHandler>();
builder.Services.AddMessageConsumer<ReservationsDbContext>("reservations");

// Única llamada síncrona: comprobar que el evento existe en Catalog (dirección resuelta por Aspire).
builder.Services.AddHttpClient<CatalogClient>(c => c.BaseAddress = new Uri("https+http://catalog"));

builder.Services.AddProblemDetails();

var app = builder.Build();

app.UseExceptionHandler();
app.MapDefaultEndpoints(); // /health y /alive
app.MapReservationEndpoints();

await app.MigrateAndSeedAsync();

app.Run();
