namespace FunEvents.Messaging;

/// <summary>
/// Procesa un mensaje recibido. IMPORTANTE: el handler NO debe llamar a SaveChanges.
/// El consumidor lo hace una sola vez, y así los cambios del handler, los mensajes que
/// añada al outbox y la marca del inbox se guardan en una única transacción.
/// </summary>
public interface IMessageHandler<in TMessage>
{
    Task HandleAsync(TMessage message, CancellationToken ct);
}
