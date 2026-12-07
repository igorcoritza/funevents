using FunEvents.Api.Data;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults(); // OpenTelemetry, health checks, resiliencia, service discovery

// ÚNICO punto de la aplicación que conoce el tipo de base de datos.
// El resto del código (dominio, DbContext, endpoints) solo depende de abstracciones de
// Entity Framework Core y no sabe si por debajo hay SQL Server, PostgreSQL u otra.
// Cambiar de base de datos = cambiar el paquete NuGet del proveedor de EF Core
// (Aspire.Microsoft.EntityFrameworkCore.SqlServer) y esta línea, nada más.
builder.AddSqlServerDbContext<FunEventsDbContext>("funevents");

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();

var app = builder.Build();

app.UseExceptionHandler();
app.MapDefaultEndpoints(); // /health y /alive
app.MapOpenApi();          // /openapi/v1.json

await app.MigrateAndSeedAsync();

app.Run();
