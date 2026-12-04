using System.Diagnostics;
using System.Text;
using Bookings.Infrastructure.Messaging.Outbox;
using Bookings.Observability;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace Bookings.Infrastructure.Messaging.RabbitMq;

internal sealed class RabbitMqPublisher(IOptions<RabbitMqOptions> options) : IMessagePublisher, IAsyncDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;

    public async Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);

        Activity.Current = null;
        using var activity = BookingTelemetry.StartMessaging(
            "publish", ActivityKind.Producer, TracePropagation.Parse(message.TraceParent, message.TraceState),
            RabbitMqTopology.Exchange, message.RoutingKey, message.Id.ToString(), message.CorrelationId);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            if (_channel?.IsOpen != true)
            {
                await ResetAsync();
                var factory = new ConnectionFactory
                {
                    Uri = new Uri(options.Value.ConnectionString),
                    AutomaticRecoveryEnabled = false,
                    RequestedConnectionTimeout = TimeSpan.FromSeconds(5)
                };
                _connection = await factory.CreateConnectionAsync(timeout.Token);
                _channel = await _connection.CreateChannelAsync(
                    new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
                    timeout.Token);
                await RabbitMqTopology.DeclareAsync(_channel, timeout.Token);
            }

            var properties = new BasicProperties
            {
                MessageId = message.Id.ToString(),
                CorrelationId = message.CorrelationId,
                Type = message.Type,
                ContentType = "application/json",
                Persistent = true,
                Headers = TracePropagation.Inject(activity?.Context ?? TracePropagation.Parse(message.TraceParent, message.TraceState)),
                Timestamp = new AmqpTimestamp(message.OccurredAtUtc.ToUnixTimeSeconds())
            };
            await _channel.BasicPublishAsync(
                RabbitMqTopology.Exchange, message.RoutingKey, mandatory: true,
                basicProperties: properties, body: Encoding.UTF8.GetBytes(message.Payload),
                cancellationToken: timeout.Token);
        }
        catch (Exception exception)
        {
            BookingTelemetry.RecordError(activity, exception);
            await ResetAsync();
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task ResetAsync()
    {
        if (_channel is not null)
        {
            await _channel.DisposeAsync();
            _channel = null;
        }
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _gate.WaitAsync();
        try { await ResetAsync(); }
        finally { _gate.Release(); }
        _gate.Dispose();
    }
}
