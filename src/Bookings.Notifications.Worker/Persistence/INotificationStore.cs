namespace Bookings.Notifications.Worker.Persistence;

public interface INotificationStore
{
    Task<bool> TryAddAsync(Notification notification, CancellationToken cancellationToken);
}
