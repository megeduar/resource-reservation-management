using Bookings.Application.Abstractions.Messaging;
using Bookings.Application.Abstractions.Persistence;
using Bookings.Infrastructure.Messaging;
using Bookings.Infrastructure.Messaging.Outbox;
using Bookings.Infrastructure.Messaging.RabbitMq;
using Bookings.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Bookings.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Bookings")
            ?? throw new InvalidOperationException("ConnectionStrings:Bookings is required.");
        services.AddDbContext<BookingsDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IBookingRepository, BookingRepository>();
        services.AddScoped<IBookingReadService, BookingReadService>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IBookingIntegrationEventOutbox, BookingIntegrationEventOutbox>();
        services.TryAddSingleton(TimeProvider.System);
        services.Configure<RabbitMqOptions>(configuration.GetSection("RabbitMq"));
        services.AddSingleton<IMessagePublisher, RabbitMqPublisher>();
        services.AddScoped<OutboxProcessor>();
        services.AddSingleton<OutboxWakeup>();
        services.AddOptions<OutboxOptions>().Bind(configuration.GetSection("Outbox"))
            .Validate(options => options.RecoveryIntervalSeconds is >= 1 and <= 300,
                "Outbox:RecoveryIntervalSeconds must be between 1 and 300.")
            .ValidateOnStart();
        services.AddHostedService<OutboxBackgroundService>();
        return services;
    }

    public static async Task MigrateBookingsDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<BookingsDbContext>().Database.MigrateAsync(cancellationToken);
    }
}
