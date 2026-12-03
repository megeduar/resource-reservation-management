using RabbitMQ.Client;

namespace Bookings.Infrastructure.Messaging.RabbitMq;

public static class RabbitMqTopology
{
    public const string Exchange = "bookings.events";
    public const string NotificationsQueue = "bookings.notifications";
    public const string DeadLetterExchange = "bookings.events.dlx";
    public const string DeadLetterQueue = "bookings.notifications.dlq";
    public const string DeadLetterRoutingKey = "bookings.notifications.failed";
    public const string ConfirmedRoutingKey = "booking.confirmed.v1";
    public const string CancelledRoutingKey = "booking.cancelled.v1";

    public static async Task DeclareAsync(IChannel channel, CancellationToken cancellationToken = default)
    {
        await channel.ExchangeDeclareAsync(Exchange, ExchangeType.Topic, durable: true, cancellationToken: cancellationToken);
        await channel.ExchangeDeclareAsync(DeadLetterExchange, ExchangeType.Direct, durable: true, cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(DeadLetterQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(DeadLetterQueue, DeadLetterExchange, DeadLetterRoutingKey, cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(NotificationsQueue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = DeadLetterExchange,
                ["x-dead-letter-routing-key"] = DeadLetterRoutingKey
            }, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(NotificationsQueue, Exchange, ConfirmedRoutingKey, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(NotificationsQueue, Exchange, CancelledRoutingKey, cancellationToken: cancellationToken);
    }
}
