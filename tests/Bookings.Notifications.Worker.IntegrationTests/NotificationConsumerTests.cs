using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http.Json;
using System.Net;
using System.Text.Json;
using System.Text;
using Bookings.Api.Contracts;
using Bookings.Application.Bookings.Models;
using Bookings.Contracts;
using Bookings.Infrastructure.Messaging.RabbitMq;
using Bookings.Notifications.Worker.Messaging;
using Bookings.Observability;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Bookings.Notifications.Worker.IntegrationTests;

[Collection("Notifications")]
public sealed class NotificationConsumerTests(NotificationsFixture fixture) : IAsyncLifetime
{
    public Task InitializeAsync() => fixture.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 0)]
    [InlineData(false, 7)]
    [InlineData(true, 7)]
    public async Task Confirmed_and_cancelled_events_are_persisted_and_logged_once_even_when_delivered_twice(
        bool cancelled, int subMicrosecondTicks)
    {
        await using var worker = await fixture.StartWorkerAsync();
        var storedOccurrence = new DateTimeOffset(2024, 1, 2, 3, 4, 5, TimeSpan.Zero).AddTicks(1_234_560);
        var confirmed = ConfirmedEvent() with { OccurredAtUtc = storedOccurrence.AddTicks(subMicrosecondTicks) };
        var eventType = cancelled ? nameof(BookingCancelledV1) : nameof(BookingConfirmedV1);
        for (var delivery = 0; delivery < 2; delivery++)
        {
            if (cancelled)
                await fixture.PublishAsync(CancelledEvent(confirmed), BookingMessaging.CancelledRoutingKey);
            else
                await fixture.PublishAsync(confirmed, BookingMessaging.ConfirmedRoutingKey);
        }
        await NotificationsFixture.WaitUntilAsync(() => Task.FromResult(worker.Plan.Completed == 2));
        await NotificationsFixture.WaitUntilAsync(() => Task.FromResult(!worker.Logs.Notifications.IsEmpty));

        await using var context = fixture.CreateContext();
        var row = Assert.Single(await context.Notifications.ToListAsync());
        Assert.Equal(confirmed.EventId, row.EventId);
        Assert.Equal(confirmed.BookingId, row.BookingId);
        Assert.Equal(eventType, row.EventType);
        Assert.Equal(confirmed.CustomerEmail, row.CustomerEmail);
        Assert.Equal(confirmed.CorrelationId, row.CorrelationId);
        // PostgreSQL timestamps retain microseconds; the JSON payload keeps the original ticks.
        Assert.Equal(storedOccurrence, row.OccurredAtUtc);
        Assert.Equal(TimeSpan.Zero, row.OccurredAtUtc.Offset);
        Assert.True(row.ProcessedAtUtc >= row.OccurredAtUtc);
        using var payload = JsonDocument.Parse(row.Payload);
        Assert.Equal(confirmed.OccurredAtUtc, payload.RootElement.GetProperty("occurredAtUtc").GetDateTimeOffset());
        if (cancelled)
            Assert.Equal("Customer request", payload.RootElement.GetProperty("reason").GetString());
        var log = Assert.Single(worker.Logs.Notifications);
        Assert.Equal(row.EventId, log["EventId"]);
        Assert.Equal(row.BookingId, log["BookingId"]);
        Assert.Equal(row.CorrelationId, log["CorrelationId"]);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(3, true)]
    public async Task Storage_failures_are_retried_and_only_persistent_failures_go_to_the_DLQ(int failures, bool deadLettered)
    {
        await using var worker = await fixture.StartWorkerAsync(failures);
        var message = ConfirmedEvent();
        await fixture.PublishAsync(message, BookingMessaging.ConfirmedRoutingKey);

        if (deadLettered)
        {
            var delivery = await fixture.WaitForDeadLetterAsync();
            Assert.Equal(message.EventId.ToString(), delivery.BasicProperties.MessageId);
            Assert.Equal(message.CorrelationId, delivery.BasicProperties.CorrelationId);
            Assert.Equal(message.EventId, JsonSerializer.Deserialize<BookingConfirmedV1>(delivery.Body.Span,
                new JsonSerializerOptions(JsonSerializerDefaults.Web))!.EventId);
            Assert.Equal(3, worker.Plan.Attempts);
            Assert.Empty(worker.Logs.Notifications);
            await using var context = fixture.CreateContext();
            Assert.Empty(await context.Notifications.ToListAsync());
        }
        else
        {
            var notification = await fixture.WaitForNotificationAsync(message.BookingId, nameof(BookingConfirmedV1));
            Assert.Equal(message.EventId, notification.EventId);
            await NotificationsFixture.WaitUntilAsync(() => Task.FromResult(worker.Plan.Completed == 1));
            Assert.Equal(2, worker.Plan.Attempts);
            Assert.Equal(1, worker.Plan.Completed);
        }
    }

    [Fact]
    public async Task Invalid_payload_goes_to_the_DLQ_without_attempting_persistence()
    {
        await using var worker = await fixture.StartWorkerAsync();
        var message = ConfirmedEvent();
        await fixture.PublishAsync(message, BookingMessaging.ConfirmedRoutingKey, json: "{");

        var delivery = await fixture.WaitForDeadLetterAsync();

        Assert.Equal(message.EventId.ToString(), delivery.BasicProperties.MessageId);
        Assert.Equal(0, worker.Plan.Attempts);
        await using var context = fixture.CreateContext();
        Assert.Empty(await context.Notifications.ToListAsync());
    }

    [Fact]
    public async Task Api_confirmation_survives_a_broker_outage_and_worker_processes_confirmation_and_cancellation_after_recovery()
    {
        var spans = new ConcurrentQueue<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name is BookingTelemetry.SourceName or "Microsoft.AspNetCore",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = spans.Enqueue
        };
        ActivitySource.AddActivityListener(listener);
        var traceId = ActivityTraceId.CreateRandom();
        var traceParent = $"00-{traceId}-{ActivitySpanId.CreateRandom()}-01";
        ActivityContext storedContext = default;
        await using var worker = await fixture.StartWorkerAsync();
        await using var api = fixture.CreateApi();
        using var client = api.CreateClient();
        client.DefaultRequestHeaders.Add("X-Correlation-Id", "end-to-end-notifications");
        var start = DateTimeOffset.UtcNow.AddDays(2);
        var createdResponse = await client.PostAsJsonAsync("/api/bookings",
            new CreateBookingRequest("Room-A", new CustomerDto("Ada", "ada@example.com"), start, start.AddHours(1)));
        Assert.Equal(HttpStatusCode.Created, createdResponse.StatusCode);
        var booking = (await createdResponse.Content.ReadFromJsonAsync<BookingDto>())!;

        await fixture.StopRabbitAsync();
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/bookings/{booking.Id}/confirm");
            request.Headers.Add("traceparent", traceParent);
            request.Headers.Add("tracestate", "demo=luckia");
            var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            await using var context = fixture.CreateBookingsContext();
            var outbox = Assert.Single(await context.OutboxMessages.ToListAsync());
            Assert.Null(outbox.ProcessedAtUtc);
            storedContext = TracePropagation.Parse(outbox.TraceParent, outbox.TraceState);
            Assert.Equal(traceId, storedContext.TraceId);
            Assert.Equal("demo=luckia", storedContext.TraceState);
            await NotificationsFixture.WaitUntilAsync(() => Task.FromResult(
                spans.Any(span => span.TraceId == traceId && span.Kind == ActivityKind.Server)));
            Assert.Equal(storedContext.SpanId, Assert.Single(spans,
                span => span.TraceId == traceId && span.Kind == ActivityKind.Server).SpanId);
        }
        finally
        {
            await fixture.StartRabbitAsync();
            api.Services.GetRequiredService<IOptions<RabbitMqOptions>>().Value.ConnectionString = fixture.RabbitConnectionString;
            worker.Services.GetRequiredService<IOptions<NotificationConsumerOptions>>().Value.ConnectionString = fixture.RabbitConnectionString;
        }

        var confirmation = await fixture.WaitForNotificationAsync(booking.Id, nameof(BookingConfirmedV1));
        Assert.Equal("end-to-end-notifications", confirmation.CorrelationId);
        Assert.Equal(booking.Customer.Email, confirmation.CustomerEmail);
        await NotificationsFixture.WaitUntilAsync(() => Task.FromResult(spans.Any(
            span => span.TraceId == traceId && span.Kind == ActivityKind.Consumer
                && spans.Any(parent => parent.Kind == ActivityKind.Producer && parent.SpanId == span.ParentSpanId))));
        var consumed = Assert.Single(spans, span => span.TraceId == traceId && span.Kind == ActivityKind.Consumer);
        var published = Assert.Single(spans, span => span.TraceId == traceId
            && span.Kind == ActivityKind.Producer && span.SpanId == consumed.ParentSpanId);
        Assert.Equal(storedContext.SpanId, published.ParentSpanId);
        Assert.Equal("demo=luckia", consumed.TraceStateString);
        Assert.Equal(confirmation.EventId.ToString(), consumed.GetTagItem("messaging.message.id"));
        Assert.NotEqual(ActivityStatusCode.Error, published.Status);
        Assert.NotEqual(ActivityStatusCode.Error, consumed.Status);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/bookings/{booking.Id}/cancel",
            new CancelBookingRequest("Customer request"))).StatusCode);
        var cancellation = await fixture.WaitForNotificationAsync(booking.Id, nameof(BookingCancelledV1));
        Assert.Equal(confirmation.CorrelationId, cancellation.CorrelationId);
        Assert.NotEqual(confirmation.EventId, cancellation.EventId);
        await using var notifications = fixture.CreateContext();
        Assert.Equal(2, await notifications.Notifications.CountAsync());
        await NotificationsFixture.WaitUntilAsync(() => Task.FromResult(worker.Logs.Notifications.Count == 2));
    }

    [Fact]
    public async Task Malformed_trace_headers_do_not_prevent_notification_processing()
    {
        await using var worker = await fixture.StartWorkerAsync();
        var message = ConfirmedEvent();
        await fixture.PublishAsync(message, BookingMessaging.ConfirmedRoutingKey, headers: new Dictionary<string, object?>
        {
            ["traceparent"] = Encoding.UTF8.GetBytes("invalid-trace-context"),
            ["tracestate"] = 42
        });

        var notification = await fixture.WaitForNotificationAsync(message.BookingId, nameof(BookingConfirmedV1));

        Assert.Equal(message.EventId, notification.EventId);
        Assert.Equal(message.CorrelationId, notification.CorrelationId);
    }

    private static BookingConfirmedV1 ConfirmedEvent()
    {
        var start = DateTimeOffset.UtcNow.AddDays(1);
        return new BookingConfirmedV1(Guid.NewGuid(), DateTimeOffset.UtcNow, "worker-tests",
            Guid.NewGuid(), "Room-A", start, start.AddHours(1), "ada@example.com");
    }

    private static BookingCancelledV1 CancelledEvent(BookingConfirmedV1 message) =>
        new(message.EventId, message.OccurredAtUtc, message.CorrelationId, message.BookingId,
            message.ResourceId, message.Start, message.End, message.CustomerEmail, "Customer request");
}
