using System.Text.Json;

namespace FunEvents.Messaging;

/// <summary>Maps the message type (Subject) to the handler that processes it.</summary>
public class MessageHandlerRegistry
{
    private readonly Dictionary<string, Func<IServiceProvider, string, CancellationToken, Task>> _handlers = new();

    public void Add<TMessage, THandler>() where THandler : class, IMessageHandler<TMessage>
    {
        _handlers[typeof(TMessage).Name] = (sp, json, ct) =>
        {
            var message = JsonSerializer.Deserialize<TMessage>(json)
                ?? throw new InvalidOperationException($"Message {typeof(TMessage).Name} is empty.");
            return ((IMessageHandler<TMessage>)sp.GetService(typeof(THandler))!).HandleAsync(message, ct);
        };
    }

    public bool TryGet(string type, out Func<IServiceProvider, string, CancellationToken, Task> handler)
        => _handlers.TryGetValue(type, out handler!);
}
