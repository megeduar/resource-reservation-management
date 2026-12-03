using System.Text;
using System.Text.Json;
using Bookings.Contracts;
using Bookings.Notifications.Worker.Persistence;

namespace Bookings.Notifications.Worker.Messaging;

internal static class NotificationReader
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static Notification Read(string? type, ReadOnlyMemory<byte> body, DateTimeOffset processedAtUtc)
    {
        var payload = Encoding.UTF8.GetString(body.Span);
        var notification = type switch
        {
            nameof(BookingConfirmedV1) => FromConfirmed(Deserialize<BookingConfirmedV1>(body), processedAtUtc, payload),
            nameof(BookingCancelledV1) => FromCancelled(Deserialize<BookingCancelledV1>(body), processedAtUtc, payload),
            _ => throw new JsonException($"Unsupported event type: {type}.")
        };

        if (notification.EventId == Guid.Empty || notification.BookingId == Guid.Empty
            || notification.OccurredAtUtc == default || string.IsNullOrWhiteSpace(notification.CustomerEmail)
            || string.IsNullOrWhiteSpace(notification.CorrelationId))
            throw new JsonException("The event is missing required notification fields.");

        return notification;
    }

    private static T Deserialize<T>(ReadOnlyMemory<byte> body) =>
        JsonSerializer.Deserialize<T>(body.Span, JsonOptions) ?? throw new JsonException("An event is required.");

    private static Notification FromConfirmed(BookingConfirmedV1 message, DateTimeOffset processedAtUtc, string payload) =>
        new(message.EventId, message.BookingId, nameof(BookingConfirmedV1), message.CustomerEmail,
            message.CorrelationId, message.OccurredAtUtc.ToUniversalTime(), processedAtUtc, payload);

    private static Notification FromCancelled(BookingCancelledV1 message, DateTimeOffset processedAtUtc, string payload) =>
        new(message.EventId, message.BookingId, nameof(BookingCancelledV1), message.CustomerEmail,
            message.CorrelationId, message.OccurredAtUtc.ToUniversalTime(), processedAtUtc, payload);
}
