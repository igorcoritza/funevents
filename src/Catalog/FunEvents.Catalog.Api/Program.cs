using FunEvents.Catalog.Api.Endpoints;
using FunEvents.Catalog.Api.Infrastructure;
using FunEvents.Catalog.Domain;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults(); // OpenTelemetry, health checks, resilience, service discovery

// ONLY place in the application that knows the database type.
// The rest of the code (domain, repositories, endpoints) only depends on Entity Framework Core
// abstractions and does not know whether SQL Server, PostgreSQL or anything else is underneath.
// Switching databases = changing the EF Core provider NuGet package
// (Aspire.Microsoft.EntityFrameworkCore.SqlServer) and this line, nothing else.
builder.AddSqlServerDbContext<CatalogDbContext>("catalogdb");

builder.Services.AddScoped<IEventRepository, EventRepository>();

builder.Services.AddProblemDetails();

var app = builder.Build();

app.UseExceptionHandler();
app.MapDefaultEndpoints(); // /health and /alive
app.MapEventEndpoints();

await app.MigrateAndSeedAsync();

app.Run();
