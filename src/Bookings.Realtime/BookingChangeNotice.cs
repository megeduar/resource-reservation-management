using System.Text.Json;
using Bookings.Contracts;

namespace Bookings.Realtime;

public sealed record BookingChangeNotice(
    Guid EventId, Guid BookingId, string EventType, DateTimeOffset OccurredAtUtc, string CorrelationId);

internal static class BookingChangeReader
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static BookingChangeNotice Read(string? type, ReadOnlyMemory<byte> body)
    {
        BookingChangeNotice notice;
        switch (type)
        {
            case nameof(BookingConfirmedV1):
                var confirmed = JsonSerializer.Deserialize<BookingConfirmedV1>(body.Span, JsonOptions)
                    ?? throw new JsonException("Missing confirmation");
                notice = new(confirmed.EventId, confirmed.BookingId, type, confirmed.OccurredAtUtc, confirmed.CorrelationId);
                break;
            case nameof(BookingCancelledV1):
                var cancelled = JsonSerializer.Deserialize<BookingCancelledV1>(body.Span, JsonOptions)
                    ?? throw new JsonException("Missing cancellation");
                notice = new(cancelled.EventId, cancelled.BookingId, type, cancelled.OccurredAtUtc, cancelled.CorrelationId);
                break;
            default: throw new JsonException("Unsupported booking event");
        }
        if (notice.EventId == Guid.Empty || notice.BookingId == Guid.Empty || notice.OccurredAtUtc == default
            || string.IsNullOrWhiteSpace(notice.CorrelationId))
            throw new JsonException("Invalid booking event");
        return notice;
    }
}
