using System.Text.Json;
using Bookings.Application.Abstractions.Messaging;
using Bookings.Application.Abstractions.Persistence;
using Bookings.Contracts;
using Bookings.Domain.Bookings;
using Bookings.Domain.Bookings.Specifications;
using Bookings.Domain.Common;
using Bookings.Infrastructure.Messaging;
using Bookings.Infrastructure.Messaging.Outbox;
using Bookings.Infrastructure.Messaging.RabbitMq;
using Bookings.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Bookings.Infrastructure.IntegrationTests;

[Collection("Infrastructure")]
public sealed class PersistenceTests(InfrastructureFixture fixture) : IAsyncLifetime
{
    public Task InitializeAsync() => fixture.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Repository_round_trips_value_objects_and_evaluates_the_specification_in_postgresql()
    {
        await using var provider = fixture.CreateProvider();
        var clock = provider.GetRequiredService<TimeProvider>();
        var confirmed = CreateBooking(clock);
        confirmed.Confirm(false, clock);
        var pending = CreateBooking(clock);
        var cancelled = CreateBooking(clock);
        cancelled.Cancel(clock);
        var otherResource = CreateBooking(clock, "Room-B");
        otherResource.Confirm(false, clock);

        await using (var scope = provider.CreateAsyncScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IBookingRepository>();
            foreach (var booking in new[] { confirmed, pending, cancelled, otherResource })
                await repository.AddAsync(booking);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
            Assert.All(new[] { confirmed, pending, cancelled, otherResource }, booking => Assert.Empty(booking.DomainEvents));
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IBookingRepository>();
            var restored = Assert.IsType<Booking>(await repository.GetByIdAsync(confirmed.Id));
            Assert.Equal(confirmed.Customer, restored.Customer);
            Assert.Equal(confirmed.Range, restored.Range);
            Assert.Equal(confirmed.ResourceId, restored.ResourceId);
            Assert.Equal(confirmed.CreatedAtUtc, restored.CreatedAtUtc);
            Assert.Equal(confirmed.ConfirmedAtUtc, restored.ConfirmedAtUtc);
            Assert.Equal(BookingStatus.Confirmed, restored.Status);
            Assert.Empty(restored.DomainEvents);
            Assert.True(await repository.AnyAsync(new ConfirmedOverlappingBookingSpec(confirmed.ResourceId, confirmed.Range)));
            Assert.False(await repository.AnyAsync(new ConfirmedOverlappingBookingSpec(confirmed.ResourceId, confirmed.Range, confirmed.Id)));
            Assert.False(await repository.AnyAsync(new ConfirmedOverlappingBookingSpec(new ResourceId("Missing"), confirmed.Range)));
        }
    }

    [Fact]
    public async Task Exclusion_constraint_rolls_back_the_conflicting_outbox_and_allows_adjacency()
    {
        await using var provider = fixture.CreateProvider();
        var clock = provider.GetRequiredService<TimeProvider>();
        var confirmed = CreateBooking(clock);
        confirmed.Confirm(false, clock);
        var conflicting = CreateBooking(clock, startMinutes: 30, endMinutes: 90);
        var adjacent = CreateBooking(clock, startMinutes: 60, endMinutes: 120);
        await AddAndSaveAsync(provider, confirmed, conflicting, adjacent);

        await using (var scope = provider.CreateAsyncScope())
        {
            var booking = (await scope.ServiceProvider.GetRequiredService<IBookingRepository>().GetByIdAsync(conflicting.Id))!;
            booking.Confirm(false, clock);
            var exception = await Assert.ThrowsAsync<DomainException>(() =>
                scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync());
            Assert.Equal("booking.overlap", exception.Code);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<BookingsDbContext>();
            Assert.Equal(BookingStatus.Pending, (await context.Bookings.SingleAsync(booking => booking.Id == conflicting.Id)).Status);
            Assert.Single(await context.OutboxMessages.ToListAsync());
            var booking = (await scope.ServiceProvider.GetRequiredService<IBookingRepository>().GetByIdAsync(adjacent.Id))!;
            booking.Confirm(false, clock);
            await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
            Assert.Equal(2, await context.OutboxMessages.CountAsync());
        }
    }

    [Fact]
    public async Task Simultaneous_overlapping_confirmations_allow_only_one_commit_and_one_outbox_message()
    {
        await using var provider = fixture.CreateProvider();
        var clock = provider.GetRequiredService<TimeProvider>();
        var first = CreateBooking(clock);
        var second = CreateBooking(clock);
        await AddAndSaveAsync(provider, first, second);

        await using var firstScope = provider.CreateAsyncScope();
        await using var secondScope = provider.CreateAsyncScope();
        var firstRepository = firstScope.ServiceProvider.GetRequiredService<IBookingRepository>();
        var secondRepository = secondScope.ServiceProvider.GetRequiredService<IBookingRepository>();
        first = (await firstRepository.GetByIdAsync(first.Id))!;
        second = (await secondRepository.GetByIdAsync(second.Id))!;
        Assert.False(await firstRepository.AnyAsync(new ConfirmedOverlappingBookingSpec(first.ResourceId, first.Range, first.Id)));
        Assert.False(await secondRepository.AnyAsync(new ConfirmedOverlappingBookingSpec(second.ResourceId, second.Range, second.Id)));
        first.Confirm(false, clock);
        second.Confirm(false, clock);

        var results = await Task.WhenAll(
            SaveOutcomeAsync(firstScope.ServiceProvider),
            SaveOutcomeAsync(secondScope.ServiceProvider));

        Assert.Single(results, result => result == "committed");
        Assert.Single(results, result => result == "booking.overlap");
        await using var verification = provider.CreateAsyncScope();
        var context = verification.ServiceProvider.GetRequiredService<BookingsDbContext>();
        Assert.Equal(1, await context.Bookings.CountAsync(booking => booking.Status == BookingStatus.Confirmed));
        Assert.Single(await context.OutboxMessages.ToListAsync());
    }

    [Fact]
    public async Task Xmin_rejects_a_stale_update_of_the_same_booking_without_an_extra_outbox_message()
    {
        await using var provider = fixture.CreateProvider();
        var clock = provider.GetRequiredService<TimeProvider>();
        var booking = CreateBooking(clock);
        booking.Confirm(false, clock);
        await AddAndSaveAsync(provider, booking);

        await using var firstScope = provider.CreateAsyncScope();
        await using var secondScope = provider.CreateAsyncScope();
        var first = (await firstScope.ServiceProvider.GetRequiredService<IBookingRepository>().GetByIdAsync(booking.Id))!;
        var second = (await secondScope.ServiceProvider.GetRequiredService<IBookingRepository>().GetByIdAsync(booking.Id))!;
        first.Cancel(clock, "First request");
        second.Cancel(clock, "Stale request");
        await firstScope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();

        var exception = await Assert.ThrowsAsync<DomainException>(() =>
            secondScope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync());

        Assert.Equal("booking.concurrent_update", exception.Code);
        await using var verification = provider.CreateAsyncScope();
        var context = verification.ServiceProvider.GetRequiredService<BookingsDbContext>();
        Assert.Equal("First request", (await context.Bookings.SingleAsync()).CancellationReason);
        Assert.Equal(2, await context.OutboxMessages.CountAsync());
    }

    [Fact]
    public async Task Outbox_retries_a_failed_publish_and_marks_processed_only_after_acknowledgement()
    {
        var publisher = new RecordingPublisher { Fail = true };
        var clock = new TestClock();
        await using var provider = fixture.CreateProvider(publisher, clock);
        var booking = CreateBooking(clock);
        booking.Confirm(false, clock);
        await AddAndSaveAsync(provider, booking);

        Assert.Equal(1, await ProcessAsync(provider));
        await using (var scope = provider.CreateAsyncScope())
        {
            var message = await scope.ServiceProvider.GetRequiredService<BookingsDbContext>().OutboxMessages.SingleAsync();
            Assert.Null(message.ProcessedAtUtc);
            Assert.Equal(1, message.Attempts);
            Assert.NotNull(message.LastError);
            Assert.True(message.NextAttemptAtUtc > clock.Now);
        }

        Assert.Equal(0, await ProcessAsync(provider));
        publisher.Fail = false;
        clock.Now = clock.Now.AddSeconds(3);
        Assert.Equal(1, await ProcessAsync(provider));
        Assert.Equal(0, await ProcessAsync(provider));
        await using (var scope = provider.CreateAsyncScope())
        {
            var message = await scope.ServiceProvider.GetRequiredService<BookingsDbContext>().OutboxMessages.SingleAsync();
            Assert.NotNull(message.ProcessedAtUtc);
            Assert.Null(message.LastError);
            Assert.Equal(message.Id, Assert.Single(publisher.PublishedIds));
        }
    }

    [Fact]
    public async Task Rabbitmq_receives_both_versioned_contracts_with_the_original_correlation_and_event_ids()
    {
        await using var provider = fixture.CreateProvider();
        var clock = provider.GetRequiredService<TimeProvider>();
        var booking = CreateBooking(clock);
        await using (var scope = provider.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<ICorrelationContext>().CorrelationId = "test-correlation";
            await scope.ServiceProvider.GetRequiredService<IBookingRepository>().AddAsync(booking);
            booking.Confirm(false, clock);
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            await unitOfWork.SaveChangesAsync();
            booking.Cancel(clock, "Changed plans");
            await unitOfWork.SaveChangesAsync();
        }

        Assert.Equal(2, await ProcessAsync(provider));
        await using var connection = await fixture.OpenRabbitConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();
        var receivedTypes = new HashSet<string>();
        for (var i = 0; i < 2; i++)
        {
            var message = await channel.BasicGetAsync(RabbitMqTopology.NotificationsQueue, autoAck: true);
            Assert.NotNull(message);
            var realtimeCopy = await channel.BasicGetAsync(BookingMessaging.RealtimeQueue, autoAck: true);
            Assert.NotNull(realtimeCopy);
            Assert.Equal(message.BasicProperties.MessageId, realtimeCopy.BasicProperties.MessageId);
            Assert.Equal(message.Body.ToArray(), realtimeCopy.Body.ToArray());
            using var json = JsonDocument.Parse(message.Body);
            var payload = json.RootElement;
            Assert.Equal("test-correlation", message.BasicProperties.CorrelationId);
            Assert.Equal("test-correlation", payload.GetProperty("correlationId").GetString());
            Assert.Equal(booking.Id.Value, payload.GetProperty("bookingId").GetGuid());
            Assert.Equal(payload.GetProperty("eventId").GetGuid().ToString(), message.BasicProperties.MessageId);
            Assert.Equal(booking.Customer.Email.Value, payload.GetProperty("customerEmail").GetString());
            var type = message.BasicProperties.Type!;
            receivedTypes.Add(type);
            if (type == nameof(BookingCancelledV1))
                Assert.Equal("Changed plans", payload.GetProperty("reason").GetString());
        }
        Assert.Contains(nameof(BookingConfirmedV1), receivedTypes);
        Assert.Contains(nameof(BookingCancelledV1), receivedTypes);
    }

    private static Booking CreateBooking(TimeProvider clock, string resource = "Room-A", int startMinutes = 0, int endMinutes = 60)
    {
        var start = clock.GetUtcNow().AddDays(1);
        return Booking.Create(new ResourceId(resource), new Customer("Ada", new Email("ada@example.com")),
            new DateRange(start.AddMinutes(startMinutes).ToOffset(TimeSpan.FromHours(2)),
                start.AddMinutes(endMinutes).ToOffset(TimeSpan.FromHours(-3))), clock);
    }

    private static async Task AddAndSaveAsync(ServiceProvider provider, params Booking[] bookings)
    {
        await using var scope = provider.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IBookingRepository>();
        foreach (var booking in bookings)
            await repository.AddAsync(booking);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
    }

    private static async Task<string> SaveOutcomeAsync(IServiceProvider services)
    {
        try
        {
            await services.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
            return "committed";
        }
        catch (DomainException exception) { return exception.Code; }
    }

    private static async Task<int> ProcessAsync(ServiceProvider provider)
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<OutboxProcessor>().ProcessBatchAsync();
    }

    private sealed class RecordingPublisher : IMessagePublisher
    {
        public bool Fail { get; set; }
        public List<Guid> PublishedIds { get; } = [];

        public Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken)
        {
            if (Fail) throw new IOException("Broker unavailable.");
            PublishedIds.Add(message.Id);
            return Task.CompletedTask;
        }
    }
}
