namespace Bookings.Notifications.Worker.Persistence;

public sealed record Notification(
    Guid EventId,
    Guid BookingId,
    string EventType,
    string CustomerEmail,
    string CorrelationId,
    DateTimeOffset OccurredAtUtc,
    DateTimeOffset ProcessedAtUtc,
    string Payload);
