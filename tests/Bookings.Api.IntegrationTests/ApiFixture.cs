using System.Text.Json;
using Bookings.Contracts;
using Bookings.Infrastructure.Messaging.RabbitMq;
using Bookings.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Xunit;

namespace Bookings.Api.IntegrationTests;

[CollectionDefinition("Api", DisableParallelization = true)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>;

public sealed class ApiFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("api_tests").WithUsername("bookings").WithPassword("bookings").Build();
    private readonly RabbitMqContainer _rabbit = new RabbitMqBuilder()
        .WithImage("rabbitmq:4-management")
        .WithUsername("bookings").WithPassword("bookings").Build();

    public WebApplicationFactory<Program> Factory { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _rabbit.StartAsync());
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
        Factory = new ApiFactory(_postgres.GetConnectionString(), _rabbit.GetConnectionString());
    }

    public HttpClient CreateClient(WebApplicationFactory<Program>? factory = null)
    {
        var client = (factory ?? Factory).CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add("X-Correlation-Id", "api-tests");
        client.DefaultRequestHeaders.Add("Origin", "http://localhost:5173");
        return client;
    }

    public BookingsDbContext CreateContext() => new(new DbContextOptionsBuilder<BookingsDbContext>()
        .UseNpgsql(_postgres.GetConnectionString()).Options);

    public async Task ResetAsync()
    {
        await using var context = CreateContext();
        await context.Database.ExecuteSqlRawAsync("TRUNCATE booking.bookings, booking.outbox_messages");
        await using var connection = await OpenRabbitAsync();
        await using var channel = await connection.CreateChannelAsync();
        await RabbitMqTopology.DeclareAsync(channel);
        await channel.QueuePurgeAsync(RabbitMqTopology.NotificationsQueue);
        await channel.QueuePurgeAsync(BookingMessaging.RealtimeQueue);
        await channel.QueuePurgeAsync(BookingMessaging.RealtimeDeadLetterQueue);
    }

    public Task StopRabbitAsync() => _rabbit.StopAsync();
    public async Task StartRabbitAsync()
    {
        await _rabbit.StartAsync();
        // Docker can assign a different random host port after a container restart.
        Factory.Services.GetRequiredService<IOptions<RabbitMqOptions>>().Value.ConnectionString = _rabbit.GetConnectionString();
    }

    public async Task<BookingConfirmedV1> WaitForConfirmedAsync(Guid bookingId)
    {
        await using var connection = await OpenRabbitAsync();
        await using var channel = await connection.CreateChannelAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        while (!timeout.IsCancellationRequested)
        {
            var delivery = await channel.BasicGetAsync(RabbitMqTopology.NotificationsQueue, autoAck: true,
                cancellationToken: timeout.Token);
            if (delivery is not null && delivery.BasicProperties.Type == nameof(BookingConfirmedV1))
            {
                var message = JsonSerializer.Deserialize<BookingConfirmedV1>(delivery.Body.Span,
                    new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
                if (message.BookingId == bookingId)
                    return message;
            }
            await Task.Delay(100, timeout.Token);
        }
        throw new TimeoutException("The confirmation event was not published.");
    }

    private Task<IConnection> OpenRabbitAsync() =>
        new ConnectionFactory { Uri = new Uri(_rabbit.GetConnectionString()) }.CreateConnectionAsync();

    public async Task DisposeAsync()
    {
        if (Factory is not null)
            await Factory.DisposeAsync();
        await Task.WhenAll(_postgres.DisposeAsync().AsTask(), _rabbit.DisposeAsync().AsTask());
    }

    private sealed class ApiFactory(string connectionString, string rabbitConnectionString) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            // Expected 4xx/5xx scenarios are asserted by the tests, not console log levels.
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<DbContextOptions<BookingsDbContext>>();
                services.RemoveAll<BookingsDbContext>();
                services.AddDbContext<BookingsDbContext>(options => options.UseNpgsql(connectionString));
                services.Configure<RabbitMqOptions>(options => options.ConnectionString = rabbitConnectionString);
            });
        }
    }
}
