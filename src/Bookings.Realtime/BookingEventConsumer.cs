using System.Diagnostics;
using System.Text.Json;
using Bookings.Contracts;
using Bookings.Observability;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Bookings.Realtime;

internal sealed class BookingEventConsumer(
    IOptions<RealtimeOptions> options, RealtimeConsumerStatus status,
    IHubContext<BookingsHub> hub, ILogger<BookingEventConsumer> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await ConsumeAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception) { logger.LogWarning(exception, "Realtime consumer disconnected; retrying"); }
            finally { status.IsConnected = false; }
            try { await Task.Delay(TimeSpan.FromSeconds(options.Value.ReconnectDelaySeconds), stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }

    private async Task ConsumeAsync(CancellationToken stoppingToken)
    {
        var factory = new ConnectionFactory
        {
            Uri = new Uri(options.Value.ConnectionString), AutomaticRecoveryEnabled = false,
            ConsumerDispatchConcurrency = 1, RequestedConnectionTimeout = TimeSpan.FromSeconds(5)
        };
        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await RealtimeTopology.DeclareAsync(channel, stoppingToken);
        await channel.BasicQosAsync(0, 20, false, stoppingToken);
        var disconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        channel.ChannelShutdownAsync += (_, _) => { disconnected.TrySetResult(); return Task.CompletedTask; };
        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.UnregisteredAsync += (_, _) => { disconnected.TrySetResult(); return Task.CompletedTask; };
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            Activity.Current = null;
            using var activity = BookingTelemetry.StartMessaging("process", ActivityKind.Consumer,
                TracePropagation.Extract(delivery.BasicProperties.Headers), BookingMessaging.RealtimeQueue,
                delivery.RoutingKey, delivery.BasicProperties.MessageId, delivery.BasicProperties.CorrelationId);
            try
            {
                BookingChangeNotice message;
                try
                {
                    message = BookingChangeReader.Read(delivery.BasicProperties.Type, delivery.Body);
                    if (delivery.BasicProperties.MessageId is { } id && id != message.EventId.ToString())
                        throw new JsonException("MessageId does not match EventId");
                }
                catch (JsonException exception)
                {
                    BookingTelemetry.RecordError(activity, exception);
                    logger.LogWarning(exception, "Invalid realtime event sent to DLQ");
                    await channel.BasicNackAsync(delivery.DeliveryTag, false, false, stoppingToken);
                    return;
                }
                // Proyectar el evento a un aviso mínimo evita difundir el payload interno.
                await hub.Clients.All.SendAsync("BookingChanged", message, stoppingToken);
                await channel.BasicAckAsync(delivery.DeliveryTag, false, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
            catch (Exception exception)
            {
                BookingTelemetry.RecordError(activity, exception);
                logger.LogWarning(exception, "Realtime delivery interrupted; reconnecting");
                disconnected.TrySetResult();
            }
        };
        await channel.BasicConsumeAsync(BookingMessaging.RealtimeQueue, false, consumer, stoppingToken);
        status.IsConnected = true;
        await disconnected.Task.WaitAsync(stoppingToken);
    }
}
