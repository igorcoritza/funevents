using System.Diagnostics;

namespace FunEvents.Messaging;

/// <summary>
/// Keeps ONE distributed trace across the asynchronous hops (outbox -> Service Bus -> consumer -> outbox ...).
/// The W3C "traceparent" of the current request/message is stored in the outbox row, sent as a Service Bus
/// application property, and resumed by the consumer. The trace id is the correlation id: it is the same in
/// every span and in every log line (OpenTelemetry adds it to logs), from the HTTP request to the last message.
/// </summary>
public static class MessagingTelemetry
{
    /// <summary>Must be registered with OpenTelemetry (AddSource) in ServiceDefaults.</summary>
    public const string SourceName = "FunEvents.Messaging";

    /// <summary>Name of the Service Bus application property that carries the trace context.</summary>
    public const string TraceParentProperty = "traceparent";

    public static readonly ActivitySource Source = new(SourceName);

    /// <summary>Starts a span as a child of a stored/received traceparent (or a new trace if it is missing or invalid).</summary>
    public static Activity? StartChild(string name, ActivityKind kind, string? traceParent) =>
        Source.StartActivity(name, kind,
            ActivityContext.TryParse(traceParent, null, out var parent) ? parent : default);
}
