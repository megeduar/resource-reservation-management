namespace Bookings.Contracts;

public static class BookingMessaging
{
    public const string Exchange = "bookings.events";
    public const string NotificationsQueue = "bookings.notifications";
    public const string DeadLetterExchange = "bookings.events.dlx";
    public const string DeadLetterQueue = "bookings.notifications.dlq";
    public const string DeadLetterRoutingKey = "bookings.notifications.failed";
    public const string ConfirmedRoutingKey = "booking.confirmed.v1";
    public const string CancelledRoutingKey = "booking.cancelled.v1";
    public const string RealtimeQueue = "bookings.realtime";
    public const string RealtimeDeadLetterQueue = "bookings.realtime.dlq";
    public const string RealtimeDeadLetterRoutingKey = "bookings.realtime.failed";
}
