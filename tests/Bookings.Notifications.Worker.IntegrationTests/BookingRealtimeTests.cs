using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Bookings.Api.Contracts;
using Bookings.Application.Bookings.Models;
using Bookings.Contracts;
using Bookings.Realtime;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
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
    public async Task Realtime_consumes_its_own_copy_without_the_notification_worker(bool cancelled)
    {
        await using var realtime = await fixture.StartRealtimeAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var socket = await ConnectAsync(realtime, timeout.Token);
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
        Assert.Equal(confirmed.CorrelationId, update.CorrelationId);
        Assert.DoesNotContain(confirmed.CustomerEmail, JsonSerializer.Serialize(update));
        Assert.DoesNotContain("Customer request", JsonSerializer.Serialize(update));
        await using var connection = await fixture.OpenConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();
        var notifications = await channel.QueueDeclarePassiveAsync(BookingMessaging.NotificationsQueue);
        Assert.Equal(0u, notifications.ConsumerCount);
        Assert.Equal(1u, notifications.MessageCount);
    }

    [Fact]
    public async Task Notification_storage_failure_does_not_delay_or_prevent_realtime()
    {
        await using var realtime = await fixture.StartRealtimeAsync();
        await using var worker = await fixture.StartWorkerAsync(failures: 3);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var socket = await ConnectAsync(realtime, timeout.Token);
        var message = ConfirmedEvent();
        await fixture.PublishAsync(message, BookingMessaging.ConfirmedRoutingKey);
        Assert.Equal(message.EventId, (await ReadUpdateAsync(socket, timeout.Token)).EventId);
        Assert.Equal(message.EventId.ToString(), (await fixture.WaitForDeadLetterAsync()).BasicProperties.MessageId);
        await using var db = fixture.CreateContext();
        Assert.Empty(await db.Notifications.ToListAsync());
    }

    [Fact]
    public async Task Api_commit_reaches_realtime_with_worker_stopped_and_recovery_poll_set_to_120_seconds()
    {
        await using var realtime = await fixture.StartRealtimeAsync();
        await using var api = fixture.CreateApi(recoveryIntervalSeconds: 120);
        using var client = api.CreateClient();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var socket = await ConnectAsync(realtime, timeout.Token);
        var start = DateTimeOffset.UtcNow.AddDays(2);
        var createdResponse = await client.PostAsJsonAsync("/api/bookings",
            new CreateBookingRequest("Realtime Room", new CustomerDto("Ada", "ada@example.com"), start, start.AddHours(1)), timeout.Token);
        createdResponse.EnsureSuccessStatusCode();
        var booking = (await createdResponse.Content.ReadFromJsonAsync<BookingDto>(timeout.Token))!;

        (await client.PostAsync($"/api/bookings/{booking.Id}/confirm", null, timeout.Token)).EnsureSuccessStatusCode();
        var confirmation = await ReadUpdateAsync(socket, timeout.Token);
        Assert.Equal(booking.Id, confirmation.BookingId);
        Assert.Equal(nameof(BookingConfirmedV1), confirmation.EventType);
        await using (var db = fixture.CreateBookingsContext())
            Assert.Equal(confirmation.EventId, (await db.OutboxMessages.SingleAsync(timeout.Token)).Id);
        Assert.Equal("Confirmed", (await client.GetFromJsonAsync<BookingDto>($"/api/bookings/{booking.Id}", timeout.Token))!.Status);

        Assert.Equal(HttpStatusCode.UnprocessableEntity,
            (await client.PostAsync($"/api/bookings/{booking.Id}/confirm", null, timeout.Token)).StatusCode);
        (await client.PostAsync($"/api/bookings/{booking.Id}/cancel", null, timeout.Token)).EnsureSuccessStatusCode();
        // El rechazo previo no debe haber producido una confirmación fantasma.
        var cancellation = await ReadUpdateAsync(socket, timeout.Token);
        Assert.Equal(nameof(BookingCancelledV1), cancellation.EventType);
        Assert.Equal(booking.Id, cancellation.BookingId);
        await using var notifications = fixture.CreateContext();
        Assert.Empty(await notifications.Notifications.ToListAsync());
    }

    [Fact]
    public async Task Realtime_queue_keeps_events_while_service_is_stopped()
    {
        var message = ConfirmedEvent();
        await fixture.PublishAsync(message, BookingMessaging.ConfirmedRoutingKey);
        await using var connection = await fixture.OpenConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();
        var queue = await channel.QueueDeclarePassiveAsync(BookingMessaging.RealtimeQueue);
        Assert.Equal(0u, queue.ConsumerCount);
        Assert.Equal(1u, queue.MessageCount);
        var delivery = await channel.BasicGetAsync(BookingMessaging.RealtimeQueue, autoAck: true);
        Assert.NotNull(delivery);
        Assert.Equal(message.EventId.ToString(), delivery.BasicProperties.MessageId);
    }

    [Fact]
    public async Task Invalid_payload_goes_to_realtime_dlq_without_a_success_notice()
    {
        await using var realtime = await fixture.StartRealtimeAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var socket = await ConnectAsync(realtime, timeout.Token);
        var rejected = ConfirmedEvent();
        await fixture.PublishAsync(rejected, BookingMessaging.ConfirmedRoutingKey, json: "{");
        await using var connection = await fixture.OpenConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();
        BasicGetResult? deadLetter = null;
        await NotificationsFixture.WaitUntilAsync(async () =>
        {
            deadLetter = await channel.BasicGetAsync(BookingMessaging.RealtimeDeadLetterQueue, autoAck: true);
            return deadLetter is not null;
        });
        Assert.Equal(rejected.EventId.ToString(), deadLetter!.BasicProperties.MessageId);
        var valid = ConfirmedEvent();
        await fixture.PublishAsync(valid, BookingMessaging.ConfirmedRoutingKey);
        Assert.Equal(valid.EventId, (await ReadUpdateAsync(socket, timeout.Token)).EventId);
    }

    [Fact]
    public async Task Hub_rejects_unexpected_browser_origins()
    {
        await using var realtime = await fixture.StartRealtimeAsync();
        using var client = realtime.Server.CreateClient();
        client.DefaultRequestHeaders.Add("Origin", "https://unexpected.example");
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PostAsync("/hubs/bookings/negotiate?negotiateVersion=1", null)).StatusCode);
    }

    private static async Task<WebSocket> ConnectAsync(RealtimeLease realtime, CancellationToken cancellationToken)
    {
        var socket = await realtime.Server.CreateWebSocketClient().ConnectAsync(new Uri("ws://localhost/hubs/bookings"), cancellationToken);
        await socket.SendAsync(Encoding.UTF8.GetBytes("{\"protocol\":\"json\",\"version\":1}\u001e").AsMemory(),
            WebSocketMessageType.Text, true, cancellationToken);
        Assert.Equal("{}\u001e", await ReceiveAsync(socket, cancellationToken));
        return socket;
    }

    private static async Task<BookingChangeNotice> ReadUpdateAsync(WebSocket socket, CancellationToken cancellationToken)
    {
        while (true)
        {
            foreach (var record in (await ReceiveAsync(socket, cancellationToken)).Split('\u001e', StringSplitOptions.RemoveEmptyEntries))
            {
                using var document = JsonDocument.Parse(record);
                var message = document.RootElement;
                if (message.GetProperty("type").GetInt32() != 1) continue;
                Assert.Equal("BookingChanged", message.GetProperty("target").GetString());
                return message.GetProperty("arguments")[0].Deserialize<BookingChangeNotice>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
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
        return new BookingConfirmedV1(Guid.NewGuid(), DateTimeOffset.UtcNow, "realtime-tests",
            Guid.NewGuid(), "Room-A", start, start.AddHours(1), "ada@example.com");
    }
}
