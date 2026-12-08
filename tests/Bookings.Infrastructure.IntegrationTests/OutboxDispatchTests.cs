using System.Collections.Concurrent;
using System.Data.Common;
using Bookings.Application.Abstractions.Persistence;
using Bookings.Domain.Bookings;
using Bookings.Domain.Common;
using Bookings.Infrastructure.Messaging;
using Bookings.Infrastructure.Messaging.Outbox;
using Bookings.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Bookings.Infrastructure.IntegrationTests;

[Collection("Infrastructure")]
public sealed class OutboxDispatchTests(InfrastructureFixture fixture) : IAsyncLifetime
{
    public Task InitializeAsync() => fixture.ResetAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Commit_wakes_the_idle_publisher_without_waiting_for_the_120_second_recovery_poll()
    {
        var observer = new OutboxQueryObserver();
        var publisher = new CallbackPublisher();
        await using var provider = fixture.CreateProvider(publisher, recoveryIntervalSeconds: 120, interceptor: observer);
        var published = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        publisher.OnPublish = async (message, cancellationToken) =>
        {
            await using var verification = provider.CreateAsyncScope();
            published.TrySetResult(await verification.ServiceProvider.GetRequiredService<BookingsDbContext>()
                .OutboxMessages.AnyAsync(row => row.Id == message.Id, cancellationToken));
        };
        var service = provider.GetServices<IHostedService>().Single();
        await service.StartAsync(default);
        try
        {
            // La primera consulta ya se ejecutó vacía: el siguiente recorrido exige un aviso.
            await observer.FirstQuery.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await SaveConfirmedAsync(provider, "Immediate Room");
            Assert.True(await published.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        }
        finally { await service.StopAsync(default); }
    }

    [Fact]
    public async Task Coalesced_wakeup_drains_a_backlog_larger_than_two_batches()
    {
        var publisher = new CallbackPublisher();
        await using var provider = fixture.CreateProvider(publisher, recoveryIntervalSeconds: 120);
        var ids = new ConcurrentDictionary<Guid, byte>();
        var drained = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        const int count = OutboxProcessor.BatchSize * 3 + 1;
        publisher.OnPublish = (message, _) =>
        {
            ids.TryAdd(message.Id, 0);
            if (ids.Count == count) drained.TrySetResult();
            return Task.CompletedTask;
        };
        for (var index = 0; index < count; index++)
            await SaveConfirmedAsync(provider, $"Backlog Room {index}");

        var service = provider.GetServices<IHostedService>().Single();
        await service.StartAsync(default);
        try
        {
            await drained.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(count, ids.Count);
        }
        finally { await service.StopAsync(default); }
    }

    [Fact]
    public async Task Rolled_back_save_does_not_wake_the_publisher_or_store_an_event()
    {
        await using var provider = fixture.CreateProvider();
        await SaveConfirmedAsync(provider, "Conflicting Room");
        var wakeup = provider.GetRequiredService<OutboxWakeup>();
        Assert.True(await wakeup.WaitAsync(TimeSpan.FromSeconds(1), default));
        var error = await Assert.ThrowsAsync<DomainException>(() => SaveConfirmedAsync(provider, "Conflicting Room"));
        Assert.Equal("booking.overlap", error.Code);
        Assert.False(await wakeup.WaitAsync(TimeSpan.FromMilliseconds(100), default));
        await using var scope = provider.CreateAsyncScope();
        Assert.Single(await scope.ServiceProvider.GetRequiredService<BookingsDbContext>().OutboxMessages.ToListAsync());
    }

    [Fact]
    public async Task Recovery_poll_finds_a_commit_made_in_an_external_transaction_without_a_wakeup()
    {
        var observer = new OutboxQueryObserver();
        var publisher = new CallbackPublisher();
        var published = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        publisher.OnPublish = (_, _) => { published.TrySetResult(); return Task.CompletedTask; };
        await using var provider = fixture.CreateProvider(publisher, recoveryIntervalSeconds: 1, interceptor: observer);
        var service = provider.GetServices<IHostedService>().Single();
        await service.StartAsync(default);
        try
        {
            await observer.FirstQuery.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await using var scope = provider.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<BookingsDbContext>();
            await using var transaction = await context.Database.BeginTransactionAsync();
            await AddConfirmedAsync(scope.ServiceProvider, "External Transaction Room");
            await transaction.CommitAsync();
            await published.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally { await service.StopAsync(default); }
    }

    private static async Task SaveConfirmedAsync(ServiceProvider provider, string resource)
    {
        await using var scope = provider.CreateAsyncScope();
        await AddConfirmedAsync(scope.ServiceProvider, resource);
    }

    private static async Task AddConfirmedAsync(IServiceProvider services, string resource)
    {
        var clock = services.GetRequiredService<TimeProvider>();
        var start = clock.GetUtcNow().AddDays(1);
        var booking = Booking.Create(new ResourceId(resource), new Customer("Ada", new Email("ada@example.com")),
            new DateRange(start, start.AddHours(1)), clock);
        booking.Confirm(false, clock);
        await services.GetRequiredService<IBookingRepository>().AddAsync(booking);
        await services.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
    }

    private sealed class CallbackPublisher : IMessagePublisher
    {
        public Func<OutboxMessage, CancellationToken, Task> OnPublish { get; set; } = (_, _) => Task.CompletedTask;
        public Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken) => OnPublish(message, cancellationToken);
    }

    private sealed class OutboxQueryObserver : DbCommandInterceptor
    {
        public TaskCompletionSource FirstQuery { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
            DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("FROM booking.outbox_messages", StringComparison.Ordinal))
                FirstQuery.TrySetResult();
            return new ValueTask<DbDataReader>(result);
        }
    }
}
