using Bookings.Notifications.Worker.Messaging;

namespace Bookings.Notifications.Worker;

public static class NotificationMessagingExtensions
{
    public static IServiceCollection AddNotificationsMessaging(this IServiceCollection services, IConfiguration configuration)
    {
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
}
