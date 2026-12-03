using System.Text.Json;
using Bookings.Application.Abstractions.Messaging;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace Bookings.Api.Errors;

internal static class ProblemResponses
{
    public static ProblemDetails Create(
        HttpContext context, int status, string code, string? detail = null,
        IDictionary<string, string[]>? errors = null)
    {
        ProblemDetails problem = errors is null ? new ProblemDetails() : new HttpValidationProblemDetails(errors);
        problem.Status = status;
        problem.Title = ReasonPhrases.GetReasonPhrase(status);
        problem.Type = "about:blank";
        problem.Instance = context.Request.Path;
        problem.Detail = detail;
        problem.Extensions["code"] = code;
        problem.Extensions["traceId"] = context.TraceIdentifier;
        problem.Extensions["correlationId"] = context.RequestServices.GetRequiredService<ICorrelationContext>().CorrelationId;
        return problem;
    }

    public static Task WriteAsync(HttpContext context, ProblemDetails problem, CancellationToken cancellationToken = default)
    {
        context.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        return problem is HttpValidationProblemDetails validation
            ? context.Response.WriteAsJsonAsync(validation, options: (JsonSerializerOptions?)null,
                contentType: "application/problem+json", cancellationToken: cancellationToken)
            : context.Response.WriteAsJsonAsync(problem, options: (JsonSerializerOptions?)null,
                contentType: "application/problem+json", cancellationToken: cancellationToken);
    }

    public static Task WriteUnhandledStatusAsync(HttpContext context)
    {
        var code = context.Response.StatusCode switch
        {
            404 => "http.not_found",
            405 => "http.method_not_allowed",
            413 => "http.payload_too_large",
            415 => "http.unsupported_media_type",
            _ => "http.error"
        };
        return WriteAsync(context, Create(context, context.Response.StatusCode, code), context.RequestAborted);
    }

    public static string FieldName(string property)
    {
        if (string.IsNullOrEmpty(property) || property == "$")
            return "request";
        if (property == "BookingId")
            return "id";
        return string.Join('.', property.Replace("$.", "").Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
    }
}
