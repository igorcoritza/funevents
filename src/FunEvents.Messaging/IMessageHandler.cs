namespace FunEvents.Messaging;

/// <summary>
/// Procesa un mensaje recibido de una cola de Service Bus.
///
/// REGLA 1 - IDEMPOTENCIA OBLIGATORIA. Service Bus (y el relay del outbox) entregan "al menos una vez":
/// el mismo mensaje puede llegar dos o más veces. Todo handler debe dejar el sistema igual si se
/// ejecuta N veces con el mismo mensaje. Hay dos capas de defensa, y las dos son necesarias:
///   a) Inbox (transporte): el consumidor descarta un MessageId ya procesado. Lo hace
///      <see cref="MessageConsumer{TDbContext}"/>; el handler no tiene que hacer nada.
///   b) Clave de negocio (dominio): el handler no debe fiarse solo del Inbox, porque un mismo hecho
///      de negocio puede viajar en mensajes con MessageId distinto (reenvío manual, bug del emisor,
///      reproceso desde la dead-letter). Por eso cada handler se apoya en una clave natural
///      (p. ej. ReservationId) o en una transición de estado que solo ocurre una vez.
///
/// REGLA 2 - el handler NO llama a SaveChanges. El consumidor lo hace una sola vez, y así los
/// cambios del handler, los mensajes que añada al outbox y la marca del inbox se guardan en
/// una única transacción: o ocurre todo o nada.
/// </summary>
public interface IMessageHandler<in TMessage>
{
    Task HandleAsync(TMessage message, CancellationToken ct);
}
