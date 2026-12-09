using Microsoft.Extensions.Azure;
using FunEvents.OutboxRelay;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults(); // OpenTelemetry, resilience, service discovery

// ONLY place in the relay that knows the database type (same as in the services).
// The rest of the code only uses Entity Framework Core abstractions.
// Switching databases = changing the provider NuGet package and this line.
// "outboxdb" points to the database of the service this relay instance serves;
// the AppHost assigns it. The same code is deployed once per service.
builder.AddSqlServerDbContext<RelayDbContext>("outboxdb");

// Service Bus queue (locally, the emulator that Aspire starts).
// The client times out each send after 10 s and does NOT retry on its own (the default is ~65 s):
// the relay already retries with increasing backoff, and a blocked send must not outlast the claim (30 s).
builder.AddAzureServiceBusClient("messaging", configureClientBuilder: client => client.ConfigureOptions(o =>
{
    o.RetryOptions.TryTimeout = TimeSpan.FromSeconds(10);
    o.RetryOptions.MaxRetries = 0;
}));

builder.Services.AddHostedService<OutboxRelayWorker>();

builder.Build().Run();
