namespace Bookings.Notifications.Worker.Messaging;

public sealed class NotificationConsumerOptions
{
    public string ConnectionString { get; set; } = "amqp://guest:guest@localhost:5672/";
    public int MaxAttempts { get; set; } = 3;
    public int RetryDelaySeconds { get; set; } = 1;
    public int ReconnectDelaySeconds { get; set; } = 5;
}
