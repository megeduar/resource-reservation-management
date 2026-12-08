using Bookings.Application;
using Bookings.Infrastructure;
using Bookings.Infrastructure.Messaging;
using Bookings.Infrastructure.Messaging.RabbitMq;
using Bookings.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RabbitMQ.Client;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Xunit;
using Bookings.Contracts;
using Bookings.Infrastructure.Messaging.Outbox;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Bookings.Infrastructure.IntegrationTests;

[CollectionDefinition("Infrastructure", DisableParallelization = true)]
public sealed class InfrastructureCollection : ICollectionFixture<InfrastructureFixture>;

public sealed class InfrastructureFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("bookings_tests").WithUsername("bookings").WithPassword("bookings").Build();
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder()
        .WithImage("rabbitmq:4-management")
        .WithUsername("bookings").WithPassword("bookings").Build();

    public ServiceProvider CreateProvider(IMessagePublisher? publisher = null, TestClock? clock = null,
        int recoveryIntervalSeconds = 2, DbCommandInterceptor? interceptor = null)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Bookings"] = _postgres.GetConnectionString(),
            ["RabbitMq:ConnectionString"] = _rabbit.GetConnectionString()
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(clock ?? new TestClock());
        services.AddApplication();
        services.AddInfrastructure(config);
        services.Configure<OutboxOptions>(options => options.RecoveryIntervalSeconds = recoveryIntervalSeconds);
        if (interceptor is not null)
        {
            services.RemoveAll<DbContextOptions<BookingsDbContext>>();
            services.RemoveAll<BookingsDbContext>();
            services.AddDbContext<BookingsDbContext>(options =>
                options.UseNpgsql(_postgres.GetConnectionString()).AddInterceptors(interceptor));
        }
        if (publisher is not null)
        {
            services.Replace(ServiceDescriptor.Singleton(publisher));
        }
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbit.StartAsync());
        await using var provider = CreateProvider();
        await provider.MigrateBookingsDatabaseAsync();
    }

    public async Task ResetAsync()
    {
        await using var provider = CreateProvider();
        await using var scope = provider.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<BookingsDbContext>().Database
            .ExecuteSqlRawAsync("TRUNCATE booking.bookings, booking.outbox_messages");
        await using var connection = await OpenRabbitConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();
        await RabbitMqTopology.DeclareAsync(channel);
        await channel.QueuePurgeAsync(RabbitMqTopology.NotificationsQueue);
        await channel.QueuePurgeAsync(BookingMessaging.RealtimeQueue);
        await channel.QueuePurgeAsync(BookingMessaging.RealtimeDeadLetterQueue);
    }

    public Task<IConnection> OpenRabbitConnectionAsync() =>
        new ConnectionFactory { Uri = new Uri(_rabbit.GetConnectionString()) }.CreateConnectionAsync();

    public Task DisposeAsync() => Task.WhenAll(_postgres.DisposeAsync().AsTask(), _rabbit.DisposeAsync().AsTask());
}

public sealed class TestClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2030, 1, 15, 9, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => Now;
}
