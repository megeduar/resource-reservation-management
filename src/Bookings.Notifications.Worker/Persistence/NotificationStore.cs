using Microsoft.EntityFrameworkCore;

namespace Bookings.Notifications.Worker.Persistence;

public sealed class NotificationStore(NotificationsDbContext context) : INotificationStore
{
    public async Task<bool> TryAddAsync(Notification notification, CancellationToken cancellationToken)
    {
        var inserted = await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO notifications.notifications
                (event_id, booking_id, event_type, customer_email, correlation_id, occurred_at_utc, processed_at_utc, payload)
            VALUES ({notification.EventId}, {notification.BookingId}, {notification.EventType},
                {notification.CustomerEmail}, {notification.CorrelationId}, {notification.OccurredAtUtc},
                {notification.ProcessedAtUtc}, CAST({notification.Payload} AS jsonb))
            ON CONFLICT (event_id) DO NOTHING
            """, cancellationToken);
        return inserted == 1;
    }
}
