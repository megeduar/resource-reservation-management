using Bookings.Contracts;
using RabbitMQ.Client;

namespace Bookings.Infrastructure.Messaging.RabbitMq;

public static class RabbitMqTopology
{
    public const string Exchange = BookingMessaging.Exchange;
    public const string NotificationsQueue = BookingMessaging.NotificationsQueue;
    public const string DeadLetterExchange = BookingMessaging.DeadLetterExchange;
    public const string DeadLetterQueue = BookingMessaging.DeadLetterQueue;
    public const string DeadLetterRoutingKey = BookingMessaging.DeadLetterRoutingKey;
    public const string ConfirmedRoutingKey = BookingMessaging.ConfirmedRoutingKey;
    public const string CancelledRoutingKey = BookingMessaging.CancelledRoutingKey;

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

        // Ambas suscripciones existen antes del primer publish, aunque los consumidores estén apagados.
        await channel.QueueDeclareAsync(BookingMessaging.RealtimeDeadLetterQueue, durable: true, exclusive: false,
            autoDelete: false, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(BookingMessaging.RealtimeDeadLetterQueue, DeadLetterExchange,
            BookingMessaging.RealtimeDeadLetterRoutingKey, cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(BookingMessaging.RealtimeQueue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = DeadLetterExchange,
                ["x-dead-letter-routing-key"] = BookingMessaging.RealtimeDeadLetterRoutingKey
            }, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(BookingMessaging.RealtimeQueue, Exchange, ConfirmedRoutingKey, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(BookingMessaging.RealtimeQueue, Exchange, CancelledRoutingKey, cancellationToken: cancellationToken);
    }
}
