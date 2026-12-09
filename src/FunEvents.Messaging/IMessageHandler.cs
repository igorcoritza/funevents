namespace FunEvents.Messaging;

/// <summary>
/// Processes a message received from a Service Bus queue.
///
/// RULE 1 - IDEMPOTENCY IS MANDATORY. Service Bus (and the outbox relay) deliver "at least once":
/// the same message can arrive two or more times. Every handler must leave the system unchanged if it
/// runs N times with the same message. There are two layers of defense, and both are necessary:
///   a) Inbox (transport): the consumer discards a MessageId that was already processed. This is done by
///      <see cref="MessageConsumer{TDbContext}"/>; the handler does not need to do anything.
///   b) Business key (domain): the handler must not rely on the Inbox alone, because the same business
///      fact can travel in messages with a different MessageId (manual resend, sender bug,
///      reprocessing from the dead-letter queue). So every handler relies on a natural key
///      (e.g. ReservationId) or on a state transition that can only happen once.
///
/// RULE 2 - the handler does NOT call SaveChanges. The consumer calls it once, so the handler's
/// changes, the messages it adds to the outbox and the inbox mark are saved in a single
/// transaction: either everything happens or nothing does.
/// </summary>
public interface IMessageHandler<in TMessage>
{
    Task HandleAsync(TMessage message, CancellationToken ct);
}
