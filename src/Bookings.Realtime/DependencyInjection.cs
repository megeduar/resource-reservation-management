using Bookings.Observability;

namespace Bookings.Realtime;

public static class DependencyInjection
{
    public static IServiceCollection AddRealtime(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSignalR();
        services.AddBookingTracing(configuration, "Bookings.Realtime");
        services.AddSingleton<RealtimeConsumerStatus>();
        services.AddOptions<RealtimeOptions>().Bind(configuration.GetSection("RabbitMq"))
            .Validate(options => Uri.TryCreate(options.ConnectionString, UriKind.Absolute, out var uri)
                && uri.Scheme is "amqp" or "amqps", "RabbitMq:ConnectionString must be an AMQP URI.")
            .Validate(options => options.ReconnectDelaySeconds is >= 1 and <= 60, "Invalid reconnect delay.")
            .ValidateOnStart();
        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? ["http://localhost:5173", "http://127.0.0.1:5173"];
        services.AddCors(options => options.AddDefaultPolicy(policy => policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));
        services.AddHostedService<BookingEventConsumer>();
        return services;
    }

    public static void UseRealtimeEndpoints(this WebApplication app)
    {
        var origins = app.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? ["http://localhost:5173", "http://127.0.0.1:5173"];
        app.Use(async (context, next) =>
        {
            // CORS no restringe por sí solo el handshake WebSocket.
            var origin = context.Request.Headers.Origin.ToString();
            if (context.Request.Path.StartsWithSegments("/hubs") && origin.Length > 0
                && !origins.Contains(origin, StringComparer.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return;
            }
            await next(context);
        });
        app.UseCors();
        app.MapHub<BookingsHub>("/hubs/bookings");
        app.MapGet("/health", (RealtimeConsumerStatus status) => status.IsConnected
            ? Results.Ok(new { status = "Healthy" }) : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));
    }
}
