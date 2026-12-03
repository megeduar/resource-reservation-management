using Bookings.Api.Errors;
using Bookings.Api.HealthChecks;
using Bookings.Api.Serialization;
using Microsoft.AspNetCore.Routing;

namespace Bookings.Api.Extensions;

public static class ApiServiceCollectionExtensions
{
    public static IServiceCollection AddApi(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddProblemDetails();
        services.AddExceptionHandler<ApiExceptionHandler>();
        services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
        services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new OffsetDateTimeJsonConverter()));
        services.AddHealthChecks()
            .AddCheck<PostgresHealthCheck>("postgresql")
            .AddCheck<RabbitMqHealthCheck>("rabbitmq");
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen();
        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? ["http://localhost:5173", "http://127.0.0.1:5173"];
        services.AddCors(options => options.AddDefaultPolicy(policy =>
            policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()
                .WithExposedHeaders("Location", "X-Correlation-Id")));
        return services;
    }
}
