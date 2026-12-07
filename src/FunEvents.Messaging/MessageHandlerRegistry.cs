using System.Text.Json;

namespace FunEvents.Messaging;

/// <summary>Relaciona el tipo de mensaje (Subject) con el handler que lo procesa.</summary>
public class MessageHandlerRegistry
{
    private readonly Dictionary<string, Func<IServiceProvider, string, CancellationToken, Task>> _handlers = new();

    public void Add<TMessage, THandler>() where THandler : class, IMessageHandler<TMessage>
    {
        _handlers[typeof(TMessage).Name] = (sp, json, ct) =>
        {
            var message = JsonSerializer.Deserialize<TMessage>(json)
                ?? throw new InvalidOperationException($"Mensaje {typeof(TMessage).Name} vacío.");
            return ((IMessageHandler<TMessage>)sp.GetService(typeof(THandler))!).HandleAsync(message, ct);
        };
    }

    public bool TryGet(string type, out Func<IServiceProvider, string, CancellationToken, Task> handler)
        => _handlers.TryGetValue(type, out handler!);
}
