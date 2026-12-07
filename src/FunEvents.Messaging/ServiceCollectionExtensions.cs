using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FunEvents.Messaging;

public static class ServiceCollectionExtensions
{
    /// <summary>Registra el handler de un tipo de mensaje.</summary>
    public static IServiceCollection AddMessageHandler<TMessage, THandler>(this IServiceCollection services)
        where THandler : class, IMessageHandler<TMessage>
    {
        services.AddScoped<THandler>();
        GetRegistry(services).Add<TMessage, THandler>();
        return services;
    }

    /// <summary>Arranca un consumidor de la cola indicada. Requiere un ServiceBusClient registrado.</summary>
    public static IServiceCollection AddMessageConsumer<TDbContext>(this IServiceCollection services, string queue)
        where TDbContext : DbContext
    {
        var registry = GetRegistry(services);
        services.AddHostedService(sp => new MessageConsumer<TDbContext>(
            sp.GetRequiredService<Azure.Messaging.ServiceBus.ServiceBusClient>(),
            sp.GetRequiredService<IServiceScopeFactory>(),
            registry,
            sp.GetRequiredService<ILogger<MessageConsumer<TDbContext>>>(),
            queue));
        return services;
    }

    private static MessageHandlerRegistry GetRegistry(IServiceCollection services)
    {
        var existing = services.FirstOrDefault(d => d.ServiceType == typeof(MessageHandlerRegistry));
        if (existing?.ImplementationInstance is MessageHandlerRegistry r) return r;
        r = new MessageHandlerRegistry();
        services.AddSingleton(r);
        return r;
    }
}
