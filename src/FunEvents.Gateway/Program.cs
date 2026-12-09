var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults(); // OpenTelemetry, health checks, service discovery

// Gateway = infraestructura, NO una capa de aplicación: no tiene lógica de negocio ni agrega respuestas
// (no es un BFF). Solo enruta cada /v1/... al servicio que es dueño de ese recurso.
// Las rutas están en appsettings.json (sección ReverseProxy). Los destinos tipo "http://catalog" los
// resuelve Aspire (service discovery), así que el gateway no conoce puertos ni direcciones.
builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddServiceDiscoveryDestinationResolver();

var app = builder.Build();

app.MapDefaultEndpoints(); // /health y /alive
app.MapReverseProxy();

app.Run();
