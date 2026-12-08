using Bookings.Observability;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Bookings.Notifications.Worker;

public static class DependencyInjection
{
    public static IServiceCollection AddNotifications(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddBookingTracing(configuration, "Bookings.Notifications.Worker");
        services.AddNotificationsPersistence(configuration);
        services.TryAddSingleton(TimeProvider.System);
        services.AddNotificationsMessaging(configuration);
        return services;
    }
}
