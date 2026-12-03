using Bookings.Contracts;
using RabbitMQ.Client;

namespace Bookings.Notifications.Worker.Messaging;

public static class NotificationTopology
{
    public static async Task DeclareAsync(IChannel channel, CancellationToken cancellationToken = default)
    {
        await channel.ExchangeDeclareAsync(BookingMessaging.Exchange, ExchangeType.Topic, durable: true, cancellationToken: cancellationToken);
        await channel.ExchangeDeclareAsync(BookingMessaging.DeadLetterExchange, ExchangeType.Direct, durable: true, cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(BookingMessaging.DeadLetterQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(BookingMessaging.DeadLetterQueue, BookingMessaging.DeadLetterExchange,
            BookingMessaging.DeadLetterRoutingKey, cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(BookingMessaging.NotificationsQueue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = BookingMessaging.DeadLetterExchange,
                ["x-dead-letter-routing-key"] = BookingMessaging.DeadLetterRoutingKey
            }, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(BookingMessaging.NotificationsQueue, BookingMessaging.Exchange,
            BookingMessaging.ConfirmedRoutingKey, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(BookingMessaging.NotificationsQueue, BookingMessaging.Exchange,
            BookingMessaging.CancelledRoutingKey, cancellationToken: cancellationToken);
    }
}
