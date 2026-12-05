using Bookings.Observability;
using Bookings.Notifications.Worker.Messaging;
using Bookings.Notifications.Worker.Persistence;
using Bookings.Notifications.Worker.Realtime;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Bookings.Notifications.Worker;

public static class DependencyInjection
{
    public static IServiceCollection AddNotifications(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSignalR();
        services.AddSingleton<BookingUpdates>();
        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? ["http://localhost:5173", "http://127.0.0.1:5173"];
        services.AddCors(options => options.AddDefaultPolicy(policy =>
            policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));
        services.AddBookingTracing(configuration, "Bookings.Notifications.Worker");
        var connectionString = configuration.GetConnectionString("Notifications")
            ?? throw new InvalidOperationException("ConnectionStrings:Notifications is required.");
        services.AddDbContext<NotificationsDbContext>(options => options.UseNpgsql(connectionString,
            npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", NotificationsDbContext.Schema)));
        services.AddScoped<INotificationStore, NotificationStore>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddOptions<NotificationConsumerOptions>()
            .Bind(configuration.GetSection("RabbitMq"))
            .Validate(options => Uri.TryCreate(options.ConnectionString, UriKind.Absolute, out var uri)
                && uri.Scheme is "amqp" or "amqps", "RabbitMq:ConnectionString must be an AMQP URI.")
            .Validate(options => options.MaxAttempts is >= 1 and <= 10, "MaxAttempts must be between 1 and 10.")
            .Validate(options => options.RetryDelaySeconds is >= 1 and <= 30, "RetryDelaySeconds must be between 1 and 30.")
            .Validate(options => options.ReconnectDelaySeconds is >= 1 and <= 60, "ReconnectDelaySeconds must be between 1 and 60.")
            .ValidateOnStart();
        services.AddHostedService<NotificationConsumer>();
        return services;
    }

    public static async Task MigrateNotificationsDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<NotificationsDbContext>().Database.MigrateAsync(cancellationToken);
    }
}
