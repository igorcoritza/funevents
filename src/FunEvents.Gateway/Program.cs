var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults(); // OpenTelemetry, health checks, service discovery

// Gateway = infrastructure, NOT an application layer: it has no business logic and does not aggregate responses
// (it is not a BFF). It only routes each /v1/... to the service that owns that resource.
// The routes live in appsettings.json (ReverseProxy section). Destinations like "http://catalog" are
// resolved by Aspire (service discovery), so the gateway knows no ports or addresses.
builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddServiceDiscoveryDestinationResolver();

var app = builder.Build();

app.MapDefaultEndpoints(); // /health and /alive
app.MapReverseProxy();

app.Run();
