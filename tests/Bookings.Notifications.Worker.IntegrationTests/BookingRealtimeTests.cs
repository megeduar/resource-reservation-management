using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Bookings.Contracts;
using Bookings.Notifications.Worker.Realtime;
using Xunit;

namespace Bookings.Notifications.Worker.IntegrationTests;

[Collection("Notifications")]
public sealed class BookingRealtimeTests(NotificationsFixture fixture) : IAsyncLifetime
{
    public Task InitializeAsync() => fixture.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Worker_broadcasts_the_consumed_event_and_payload_after_persistence(bool cancelled)
    {
        await using var worker = await fixture.StartWorkerAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var socket = await ConnectAsync(worker, timeout.Token);
        var confirmed = ConfirmedEvent();
        if (cancelled)
            await fixture.PublishAsync(new BookingCancelledV1(confirmed.EventId, confirmed.OccurredAtUtc,
                confirmed.CorrelationId, confirmed.BookingId, confirmed.ResourceId, confirmed.Start, confirmed.End,
                confirmed.CustomerEmail, "Customer request"), BookingMessaging.CancelledRoutingKey);
        else
            await fixture.PublishAsync(confirmed, BookingMessaging.ConfirmedRoutingKey);

        var update = await ReadUpdateAsync(socket, timeout.Token);
        Assert.Equal(confirmed.EventId, update.EventId);
        Assert.Equal(confirmed.BookingId, update.BookingId);
        Assert.Equal(cancelled ? nameof(BookingCancelledV1) : nameof(BookingConfirmedV1), update.EventType);
        Assert.Equal(confirmed.ResourceId, update.Payload.GetProperty("resourceId").GetString());
        Assert.Equal(confirmed.CustomerEmail, update.Payload.GetProperty("customerEmail").GetString());
        Assert.Equal(confirmed.CorrelationId, update.Payload.GetProperty("correlationId").GetString());
        if (cancelled) Assert.Equal("Customer request", update.Payload.GetProperty("reason").GetString());

        // La fila ya existe cuando el navegador recibe el aviso.
        await using var context = fixture.CreateContext();
        var stored = await context.Notifications.FindAsync([confirmed.EventId], timeout.Token);
        Assert.NotNull(stored);
        Assert.Equal(update.EventType, stored.EventType);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Failed_processing_does_not_broadcast_a_success(bool invalidPayload)
    {
        await using var worker = await fixture.StartWorkerAsync(failures: invalidPayload ? 0 : 3);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var socket = await ConnectAsync(worker, timeout.Token);
        var rejected = ConfirmedEvent();
        await fixture.PublishAsync(rejected, BookingMessaging.ConfirmedRoutingKey, json: invalidPayload ? "{" : null);
        await fixture.WaitForDeadLetterAsync();

        var valid = ConfirmedEvent();
        await fixture.PublishAsync(valid, BookingMessaging.ConfirmedRoutingKey);
        var update = await ReadUpdateAsync(socket, timeout.Token);
        Assert.Equal(valid.EventId, update.EventId);
        await using var context = fixture.CreateContext();
        Assert.Null(await context.Notifications.FindAsync([rejected.EventId], timeout.Token));
    }

    private static async Task<WebSocket> ConnectAsync(WorkerLease worker, CancellationToken cancellationToken)
    {
        var socket = await worker.Server.CreateWebSocketClient().ConnectAsync(
            new Uri("ws://localhost/hubs/bookings"), cancellationToken);
        await socket.SendAsync(Encoding.UTF8.GetBytes("{\"protocol\":\"json\",\"version\":1}\u001e").AsMemory(),
            WebSocketMessageType.Text, true, cancellationToken);
        Assert.Equal("{}\u001e", await ReceiveAsync(socket, cancellationToken));
        return socket;
    }

    private static async Task<BookingUpdate> ReadUpdateAsync(WebSocket socket, CancellationToken cancellationToken)
    {
        while (true)
        {
            foreach (var record in (await ReceiveAsync(socket, cancellationToken)).Split('\u001e', StringSplitOptions.RemoveEmptyEntries))
            {
                using var document = JsonDocument.Parse(record);
                var message = document.RootElement;
                if (message.GetProperty("type").GetInt32() != 1) continue;
                Assert.Equal("BookingChanged", message.GetProperty("target").GetString());
                return message.GetProperty("arguments")[0].Deserialize<BookingUpdate>(
                    new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            }
        }
    }

    private static async Task<string> ReceiveAsync(WebSocket socket, CancellationToken cancellationToken)
    {
        using var message = new MemoryStream();
        var buffer = new byte[4096];
        ValueWebSocketReceiveResult result;
        do
        {
            result = await socket.ReceiveAsync(buffer.AsMemory(), cancellationToken);
            Assert.Equal(WebSocketMessageType.Text, result.MessageType);
            message.Write(buffer, 0, result.Count);
        } while (!result.EndOfMessage);
        return Encoding.UTF8.GetString(message.ToArray());
    }

    private static BookingConfirmedV1 ConfirmedEvent()
    {
        var start = DateTimeOffset.UtcNow.AddDays(1);
        return new BookingConfirmedV1(Guid.NewGuid(), DateTimeOffset.UtcNow, "worker-realtime-tests",
            Guid.NewGuid(), "Room-A", start, start.AddHours(1), "ada@example.com");
    }
}
