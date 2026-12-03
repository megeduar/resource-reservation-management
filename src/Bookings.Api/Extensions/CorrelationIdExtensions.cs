using Bookings.Application.Abstractions.Messaging;

namespace Bookings.Api.Extensions;

public static class CorrelationIdExtensions
{
    public static WebApplication UseCorrelationId(this WebApplication app)
    {
        const string headerName = "X-Correlation-Id";

        app.Use(async (context, next) =>
        {
            var correlation = context.RequestServices.GetRequiredService<ICorrelationContext>();
            var supplied = context.Request.Headers[headerName].FirstOrDefault();
            correlation.CorrelationId = string.IsNullOrWhiteSpace(supplied) ? context.TraceIdentifier : supplied;
            context.Response.OnStarting(() =>
            {
                context.Response.Headers[headerName] = correlation.CorrelationId;
                return Task.CompletedTask;
            });

            using (app.Logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlation.CorrelationId }))
            {
                await next(context);
            }
        });

        return app;
    }
}
