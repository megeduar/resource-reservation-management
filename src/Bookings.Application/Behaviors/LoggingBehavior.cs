using System.Diagnostics;
using Bookings.Application.Abstractions.Messaging;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Bookings.Application.Behaviors;

public sealed class LoggingBehavior<TRequest, TResponse>(
    ILogger<LoggingBehavior<TRequest, TResponse>> logger,
    ICorrelationContext correlation) : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var requestType = typeof(TRequest).Name;
        var started = Stopwatch.GetTimestamp();
        using var scope = logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlation.CorrelationId });
        logger.LogInformation("Handling {RequestType}", requestType);
        try
        {
            var response = await next();
            logger.LogInformation("Handled {RequestType} in {ElapsedMs} ms",
                requestType, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            return response;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Failed {RequestType} after {ElapsedMs} ms",
                requestType, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            throw;
        }
    }
}
