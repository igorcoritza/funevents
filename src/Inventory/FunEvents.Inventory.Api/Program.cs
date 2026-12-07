var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults(); // OpenTelemetry, health checks, resiliencia, service discovery

var app = builder.Build();

app.MapDefaultEndpoints(); // /health y /alive

app.Run();
