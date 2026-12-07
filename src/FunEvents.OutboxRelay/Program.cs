using Microsoft.Extensions.Azure;
using FunEvents.OutboxRelay;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults(); // OpenTelemetry, resiliencia, service discovery

// ÚNICO punto del relay que conoce el tipo de base de datos (igual que en los servicios).
// El resto del código solo usa abstracciones de Entity Framework Core.
// Cambiar de base de datos = cambiar el paquete NuGet del proveedor y esta línea.
// "outboxdb" apunta a la base de datos del servicio al que sirve esta instancia del relay;
// el AppHost la asigna. El mismo código se despliega una vez por servicio.
builder.AddSqlServerDbContext<RelayDbContext>("outboxdb");

// Cola de Service Bus (en local, el emulador que levanta Aspire).
// El cliente corta cada envío a los 10 s y NO reintenta por su cuenta (por defecto son ~65 s):
// el relay ya reintenta con espera creciente, y un envío bloqueado no debe superar el reclamo (30 s).
builder.AddAzureServiceBusClient("messaging", configureClientBuilder: client => client.ConfigureOptions(o =>
{
    o.RetryOptions.TryTimeout = TimeSpan.FromSeconds(10);
    o.RetryOptions.MaxRetries = 0;
}));

builder.Services.AddHostedService<OutboxRelayWorker>();

builder.Build().Run();
