using Bookings.Api.Errors;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Bookings.Api.HealthChecks;

internal static class HealthResponseWriter
{
    public static Task WriteAsync(HttpContext context, HealthReport report)
    {
        if (context.Response.StatusCode >= 400)
            return ProblemResponses.WriteAsync(context,
                ProblemResponses.Create(context, context.Response.StatusCode, "dependencies.unavailable"),
                context.RequestAborted);

        context.Response.ContentType = "text/plain";
        return context.Response.WriteAsync(report.Status.ToString(), context.RequestAborted);
    }
}
