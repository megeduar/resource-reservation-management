using System.Diagnostics;

namespace Bookings.Observability;

public static class BookingTelemetry
{
    public const string SourceName = "Bookings.Messaging";
    public static readonly ActivitySource Source = new(SourceName);

    public static Activity? StartMessaging(
        string operation, ActivityKind kind, ActivityContext parent,
        string destination, string routingKey, string? messageId, string? correlationId)
    {
        return Source.StartActivity($"{operation} {destination}", kind, parent, tags: new ActivityTagsCollection
        {
            ["messaging.system"] = "rabbitmq",
            ["messaging.destination.name"] = destination,
            ["messaging.operation.name"] = operation,
            ["messaging.operation.type"] = kind == ActivityKind.Producer ? "send" : "process",
            ["messaging.rabbitmq.destination.routing_key"] = routingKey,
            ["messaging.message.id"] = messageId,
            ["correlation.id"] = correlationId
        });
    }

    public static void RecordError(Activity? activity, Exception exception)
    {
        activity?.SetStatus(ActivityStatusCode.Error, exception.GetType().Name);
        activity?.AddEvent(new ActivityEvent("exception", tags: new ActivityTagsCollection
        {
            ["exception.type"] = exception.GetType().FullName
        }));
    }
}
