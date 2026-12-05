using System.Diagnostics;
using System.Text.Json;
using Bookings.Contracts;
using Bookings.Notifications.Worker.Persistence;
using Bookings.Notifications.Worker.Realtime;
using Bookings.Observability;
using Microsoft.Extensions.Options;
using RabbitMQ.Client.Events;
using RabbitMQ.Client;

namespace Bookings.Notifications.Worker.Messaging;

internal sealed class NotificationConsumer(
    IServiceScopeFactory scopes,
    IOptions<NotificationConsumerOptions> options,
    BookingUpdates updates,
    TimeProvider clock,
    ILogger<NotificationConsumer> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumeAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "RabbitMQ consumer disconnected; retrying in {DelaySeconds}s",
                    options.Value.ReconnectDelaySeconds);
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(options.Value.ReconnectDelaySeconds), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task ConsumeAsync(CancellationToken stoppingToken)
    {
        // One recovery loop owns connection, channel and consumer, including initial connection failures.
        var factory = new ConnectionFactory
        {
            Uri = new Uri(options.Value.ConnectionString),
            AutomaticRecoveryEnabled = false,
            ConsumerDispatchConcurrency = 1,
            RequestedConnectionTimeout = TimeSpan.FromSeconds(5)
        };
        await using var connection = await factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await NotificationTopology.DeclareAsync(channel, stoppingToken);
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: stoppingToken);

        var disconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        channel.ChannelShutdownAsync += (_, _) => { disconnected.TrySetResult(); return Task.CompletedTask; };
        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.UnregisteredAsync += (_, _) => { disconnected.TrySetResult(); return Task.CompletedTask; };
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            try
            {
                await HandleAsync(channel, delivery, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Leave unacknowledged: closing the channel returns the delivery to the queue.
            }
            catch (Exception exception)
            {
                // A failed ACK/NACK must recreate the channel rather than leave its prefetch slot blocked.
                logger.LogWarning(exception, "Delivery interrupted for {MessageId}; reconnecting", delivery.BasicProperties.MessageId);
                disconnected.TrySetResult();
            }
        };

        await channel.BasicConsumeAsync(BookingMessaging.NotificationsQueue, autoAck: false, consumer: consumer,
            cancellationToken: stoppingToken);
        logger.LogInformation("Consuming {Queue}", BookingMessaging.NotificationsQueue);
        await disconnected.Task.WaitAsync(stoppingToken);
    }

    private async Task HandleAsync(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken cancellationToken)
    {
        Activity.Current = null;
        using var activity = BookingTelemetry.StartMessaging(
            "process", ActivityKind.Consumer, TracePropagation.Extract(delivery.BasicProperties.Headers),
            BookingMessaging.NotificationsQueue, delivery.RoutingKey,
            delivery.BasicProperties.MessageId, delivery.BasicProperties.CorrelationId);
        try
        {
            await ProcessDeliveryAsync(channel, delivery, cancellationToken, activity);
        }
        catch (Exception exception)
        {
            BookingTelemetry.RecordError(activity, exception);
            throw;
        }
    }

    private async Task ProcessDeliveryAsync(
        IChannel channel, BasicDeliverEventArgs delivery, CancellationToken cancellationToken, Activity? activity)
    {
        Notification notification;
        try
        {
            notification = NotificationReader.Read(delivery.BasicProperties.Type, delivery.Body, clock.GetUtcNow());
            if (delivery.BasicProperties.MessageId is { } messageId && messageId != notification.EventId.ToString())
                throw new JsonException("MessageId does not match EventId.");
        }
        catch (JsonException exception)
        {
            BookingTelemetry.RecordError(activity, exception);
            logger.LogWarning(exception, "Invalid notification event {MessageId}, correlation {CorrelationId}; sending to DLQ",
                delivery.BasicProperties.MessageId, delivery.BasicProperties.CorrelationId);
            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false, cancellationToken);
            return;
        }

        using var logScope = logger.BeginScope(new Dictionary<string, object>
        {
            ["CorrelationId"] = notification.CorrelationId,
            ["EventId"] = notification.EventId,
            ["BookingId"] = notification.BookingId
        });

        var persisted = false;
        for (var attempt = 1; attempt <= options.Value.MaxAttempts; attempt++)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var store = scope.ServiceProvider.GetRequiredService<INotificationStore>();
                var added = await store.TryAddAsync(notification, cancellationToken);
                if (added)
                    logger.LogInformation("Simulated notification recorded for {EventType}", notification.EventType);
                else
                    logger.LogDebug("Duplicate notification ignored");
                persisted = true;
                break;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Notification attempt {Attempt}/{MaxAttempts} failed",
                    attempt, options.Value.MaxAttempts);
                if (attempt < options.Value.MaxAttempts)
                    await Task.Delay(TimeSpan.FromSeconds(Math.Min(30, options.Value.RetryDelaySeconds * Math.Pow(2, attempt - 1))),
                        cancellationToken);
            }
        }

        if (persisted)
        {
            // Difundir también en una redelivery: la persistencia deduplicada puede haber
            // terminado antes de un fallo de difusión o de ACK. Invalidar la UI es idempotente.
            await updates.PublishAsync(notification);
            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken);
        }
        else
        {
            activity?.SetStatus(ActivityStatusCode.Error, "notification.retry_exhausted");
            logger.LogError("Notification failed after {MaxAttempts} attempts; sending to {DeadLetterQueue}",
                options.Value.MaxAttempts, BookingMessaging.DeadLetterQueue);
            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false, cancellationToken);
        }
    }
}
