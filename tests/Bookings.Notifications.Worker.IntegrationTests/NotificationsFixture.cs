using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using Bookings.Contracts;
using Bookings.Infrastructure.Messaging.RabbitMq;
using Bookings.Infrastructure.Persistence;
using Bookings.Notifications.Worker.Messaging;
using Bookings.Notifications.Worker.Persistence;
using Bookings.Realtime;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Xunit;

namespace Bookings.Notifications.Worker.IntegrationTests;

[CollectionDefinition("Notifications", DisableParallelization = true)]
public sealed class NotificationsCollection : ICollectionFixture<NotificationsFixture>;

public sealed class NotificationsFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("notifications_tests").WithUsername("bookings").WithPassword("bookings").Build();
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder()
        .WithImage("rabbitmq:4-management")
        .WithUsername("bookings").WithPassword("bookings").Build();

    public string RabbitConnectionString => _rabbit.GetConnectionString();

    public NotificationsDbContext CreateContext() => new(new DbContextOptionsBuilder<NotificationsDbContext>()
        .UseNpgsql(_postgres.GetConnectionString(),
            npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", NotificationsDbContext.Schema)).Options);

    public BookingsDbContext CreateBookingsContext() => new(new DbContextOptionsBuilder<BookingsDbContext>()
        .UseNpgsql(_postgres.GetConnectionString()).Options);

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbit.StartAsync());
        await using var notifications = CreateContext();
        await notifications.Database.MigrateAsync();
        await using var bookings = CreateBookingsContext();
        await bookings.Database.MigrateAsync();
    }

    public async Task ResetAsync()
    {
        await using var context = CreateContext();
        await context.Database.ExecuteSqlRawAsync(
            "TRUNCATE notifications.notifications, booking.bookings, booking.outbox_messages");
        await using var connection = await OpenRabbitAsync();
        await using var channel = await connection.CreateChannelAsync();
        await NotificationTopology.DeclareAsync(channel);
        await channel.QueuePurgeAsync(BookingMessaging.NotificationsQueue);
        await channel.QueuePurgeAsync(BookingMessaging.DeadLetterQueue);
        await RealtimeTopology.DeclareAsync(channel);
        await channel.QueuePurgeAsync(BookingMessaging.RealtimeQueue);
        await channel.QueuePurgeAsync(BookingMessaging.RealtimeDeadLetterQueue);
    }

    public async Task<WorkerLease> StartWorkerAsync(int failures = 0)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Notifications"] = _postgres.GetConnectionString(),
            ["RabbitMq:ConnectionString"] = RabbitConnectionString,
            ["RabbitMq:MaxAttempts"] = "3",
            ["RabbitMq:RetryDelaySeconds"] = "1",
            ["RabbitMq:ReconnectDelaySeconds"] = "1"
        });
        var logs = new CapturedLogs();
        builder.Logging.ClearProviders();
        builder.Logging.AddProvider(logs);
        builder.Services.AddNotifications(builder.Configuration);
        var plan = new FailurePlan(failures);
        builder.Services.AddSingleton(plan);
        builder.Services.Replace(ServiceDescriptor.Scoped<INotificationStore, TestNotificationStore>());
        var host = builder.Build();
        try
        {
            await host.Services.MigrateNotificationsDatabaseAsync();
            await host.StartAsync();
            await WaitUntilAsync(async () =>
            {
                await using var connection = await OpenRabbitAsync();
                await using var channel = await connection.CreateChannelAsync();
                var queue = await channel.QueueDeclarePassiveAsync(BookingMessaging.NotificationsQueue);
                return queue.ConsumerCount > 0;
            });
            return new WorkerLease(host, plan, logs);
        }
        catch
        {
            await host.StopAsync();
            host.Dispose();
            throw;
        }
    }

    public WebApplicationFactory<Program> CreateApi(int recoveryIntervalSeconds = 2) =>
        new NotificationsApiFactory(_postgres.GetConnectionString(), RabbitConnectionString, recoveryIntervalSeconds);

    public async Task<RealtimeLease> StartRealtimeAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["RabbitMq:ConnectionString"] = RabbitConnectionString,
            ["RabbitMq:ReconnectDelaySeconds"] = "1"
        });
        builder.Logging.ClearProviders();
        builder.Services.AddRealtime(builder.Configuration);
        var app = builder.Build();
        app.UseRealtimeEndpoints();
        try
        {
            await app.StartAsync();
            await WaitUntilAsync(() => Task.FromResult(app.Services.GetRequiredService<RealtimeConsumerStatus>().IsConnected));
            return new RealtimeLease(app);
        }
        catch { await app.DisposeAsync(); throw; }
    }

    public Task<IConnection> OpenConnectionAsync() => OpenRabbitAsync();

    public async Task PublishAsync<T>(T message, string routingKey, string? json = null,
        IDictionary<string, object?>? headers = null) where T : notnull
    {
        var payload = json ?? JsonSerializer.Serialize(message, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var eventId = message switch
        {
            BookingConfirmedV1 confirmed => confirmed.EventId,
            BookingCancelledV1 cancelled => cancelled.EventId,
            _ => throw new ArgumentException("Unsupported test event.", nameof(message))
        };
        var correlationId = message is BookingConfirmedV1 c ? c.CorrelationId : ((BookingCancelledV1)(object)message).CorrelationId;
        await using var connection = await OpenRabbitAsync();
        await using var channel = await connection.CreateChannelAsync(new CreateChannelOptions(
            publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true));
        await channel.BasicPublishAsync(BookingMessaging.Exchange, routingKey, mandatory: true,
            basicProperties: new BasicProperties
            {
                Type = typeof(T).Name, MessageId = eventId.ToString(), CorrelationId = correlationId,
                Persistent = true, ContentType = "application/json", Headers = headers
            }, body: Encoding.UTF8.GetBytes(payload));
    }

    public async Task<BasicGetResult> WaitForDeadLetterAsync()
    {
        await using var connection = await OpenRabbitAsync();
        await using var channel = await connection.CreateChannelAsync();
        BasicGetResult? result = null;
        await WaitUntilAsync(async () =>
        {
            result = await channel.BasicGetAsync(BookingMessaging.DeadLetterQueue, autoAck: true);
            return result is not null;
        });
        return result!;
    }

    public async Task<Notification> WaitForNotificationAsync(Guid bookingId, string eventType)
    {
        Notification? notification = null;
        await WaitUntilAsync(async () =>
        {
            await using var context = CreateContext();
            notification = await context.Notifications.SingleOrDefaultAsync(
                row => row.BookingId == bookingId && row.EventType == eventType);
            return notification is not null;
        });
        return notification!;
    }

    public static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(35));
        while (!await condition())
            await Task.Delay(100, timeout.Token);
    }

    public Task StopRabbitAsync() => _rabbit.StopAsync();
    public Task StartRabbitAsync() => _rabbit.StartAsync();
    private Task<IConnection> OpenRabbitAsync() =>
        new ConnectionFactory { Uri = new Uri(RabbitConnectionString) }.CreateConnectionAsync();

    public Task DisposeAsync() => Task.WhenAll(_postgres.DisposeAsync().AsTask(), _rabbit.DisposeAsync().AsTask());

    private sealed class NotificationsApiFactory(string database, string rabbit, int recoveryIntervalSeconds) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<DbContextOptions<BookingsDbContext>>();
                services.RemoveAll<BookingsDbContext>();
                services.AddDbContext<BookingsDbContext>(options => options.UseNpgsql(database));
                services.Configure<RabbitMqOptions>(options => options.ConnectionString = rabbit);
                services.Configure<Bookings.Infrastructure.Messaging.Outbox.OutboxOptions>(options => options.RecoveryIntervalSeconds = recoveryIntervalSeconds);
            });
        }
    }
}

public sealed class WorkerLease(IHost host, FailurePlan plan, CapturedLogs logs) : IAsyncDisposable
{
    public IServiceProvider Services => host.Services;
    public FailurePlan Plan => plan;
    public CapturedLogs Logs => logs;

    public async ValueTask DisposeAsync()
    {
        await host.StopAsync();
        host.Dispose();
    }
}

public sealed class RealtimeLease(WebApplication app) : IAsyncDisposable
{
    public TestServer Server => app.GetTestServer();
    public async ValueTask DisposeAsync() { await app.StopAsync(); await app.DisposeAsync(); }
}

public sealed class FailurePlan(int failures)
{
    private int _attempts;
    private int _completed;
    public int Attempts => Volatile.Read(ref _attempts);
    public int Completed => Volatile.Read(ref _completed);

    public void OnAttempt()
    {
        if (Interlocked.Increment(ref _attempts) <= failures)
            throw new InvalidOperationException("Simulated storage outage.");
    }
    public void OnCompleted() => Interlocked.Increment(ref _completed);
}

internal sealed class TestNotificationStore(NotificationsDbContext context, FailurePlan plan) : INotificationStore
{
    public async Task<bool> TryAddAsync(Notification notification, CancellationToken cancellationToken)
    {
        plan.OnAttempt();
        var result = await new NotificationStore(context).TryAddAsync(notification, cancellationToken);
        plan.OnCompleted();
        return result;
    }
}

public sealed class CapturedLogs : ILoggerProvider, ISupportExternalScope
{
    private IExternalScopeProvider _scopes = new LoggerExternalScopeProvider();
    public ConcurrentQueue<IReadOnlyDictionary<string, object?>> Notifications { get; } = new();
    public ILogger CreateLogger(string categoryName) => new CaptureLogger(this);
    public void SetScopeProvider(IExternalScopeProvider scopeProvider) => _scopes = scopeProvider;
    public void Dispose() { }

    private sealed class CaptureLogger(CapturedLogs owner) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => owner._scopes.Push(state);
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!formatter(state, exception).StartsWith("Simulated notification recorded", StringComparison.Ordinal))
                return;
            var properties = new Dictionary<string, object?>();
            owner._scopes.ForEachScope((scope, values) =>
            {
                if (scope is IEnumerable<KeyValuePair<string, object>> entries)
                    foreach (var entry in entries) values[entry.Key] = entry.Value;
            }, properties);
            if (state is IEnumerable<KeyValuePair<string, object?>> fields)
                foreach (var field in fields) properties[field.Key] = field.Value;
            owner.Notifications.Enqueue(properties);
        }
    }
}
