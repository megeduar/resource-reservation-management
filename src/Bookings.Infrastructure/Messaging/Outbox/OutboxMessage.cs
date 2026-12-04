using System.Diagnostics;

namespace Bookings.Infrastructure.Messaging.Outbox;

public sealed class OutboxMessage
{
    private OutboxMessage() { }

    internal OutboxMessage(Guid id, DateTimeOffset occurredAtUtc, string correlationId, string type, string routingKey, string payload)
    {
        Id = id;
        OccurredAtUtc = occurredAtUtc;
        CorrelationId = correlationId;
        Type = type;
        RoutingKey = routingKey;
        Payload = payload;
        TraceParent = Activity.Current?.Id;
        TraceState = Activity.Current?.TraceStateString;
    }

    public Guid Id { get; private set; }
    public DateTimeOffset OccurredAtUtc { get; private set; }
    public string CorrelationId { get; private set; } = null!;
    public string? TraceParent { get; private set; }
    public string? TraceState { get; private set; }
    public string Type { get; private set; } = null!;
    public string RoutingKey { get; private set; } = null!;
    public string Payload { get; private set; } = null!;
    public DateTimeOffset? ProcessedAtUtc { get; private set; }
    public int Attempts { get; private set; }
    public DateTimeOffset? NextAttemptAtUtc { get; private set; }
    public string? LastError { get; private set; }

    internal void MarkProcessed(DateTimeOffset now)
    {
        ProcessedAtUtc = now;
        LastError = null;
        NextAttemptAtUtc = null;
    }

    internal void RecordFailure(Exception exception, DateTimeOffset now)
    {
        Attempts++;
        NextAttemptAtUtc = now.AddSeconds(Math.Min(60, Math.Pow(2, Math.Min(Attempts, 6))));
        var error = exception.ToString();
        LastError = error[..Math.Min(error.Length, 4000)];
    }
}
