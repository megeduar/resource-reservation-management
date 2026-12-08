using Bookings.Notifications.Worker.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Bookings.Notifications.Worker;

public static class NotificationPersistenceExtensions
{
    public static IServiceCollection AddNotificationsPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Notifications")
            ?? throw new InvalidOperationException("ConnectionStrings:Notifications is required.");
        services.AddDbContext<NotificationsDbContext>(options => options.UseNpgsql(connectionString,
            npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", NotificationsDbContext.Schema)));
        services.AddScoped<INotificationStore, NotificationStore>();
        return services;
    }

    public static async Task MigrateNotificationsDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<NotificationsDbContext>().Database.MigrateAsync(cancellationToken);
    }
}
