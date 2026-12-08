using Bookings.Contracts;
using RabbitMQ.Client;

namespace Bookings.Realtime;

public static class RealtimeTopology
{
    public static async Task DeclareAsync(IChannel channel, CancellationToken cancellationToken = default)
    {
        await channel.ExchangeDeclareAsync(BookingMessaging.Exchange, ExchangeType.Topic, durable: true, cancellationToken: cancellationToken);
        await channel.ExchangeDeclareAsync(BookingMessaging.DeadLetterExchange, ExchangeType.Direct, durable: true, cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(BookingMessaging.RealtimeDeadLetterQueue, durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(BookingMessaging.RealtimeDeadLetterQueue, BookingMessaging.DeadLetterExchange,
            BookingMessaging.RealtimeDeadLetterRoutingKey, cancellationToken: cancellationToken);
        await channel.QueueDeclareAsync(BookingMessaging.RealtimeQueue, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object?>
            {
                ["x-dead-letter-exchange"] = BookingMessaging.DeadLetterExchange,
                ["x-dead-letter-routing-key"] = BookingMessaging.RealtimeDeadLetterRoutingKey
            }, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(BookingMessaging.RealtimeQueue, BookingMessaging.Exchange,
            BookingMessaging.ConfirmedRoutingKey, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(BookingMessaging.RealtimeQueue, BookingMessaging.Exchange,
            BookingMessaging.CancelledRoutingKey, cancellationToken: cancellationToken);
    }
}
