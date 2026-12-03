using System.Text.Json;
using Bookings.Application.Bookings;
using Bookings.Domain.Common;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Bookings.Api.Errors;

public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problem = exception switch
        {
            ValidationException validation => ProblemResponses.Create(httpContext, 400, "validation.failed",
                errors: validation.Errors.GroupBy(error => ProblemResponses.FieldName(error.PropertyName))
                    .ToDictionary(group => group.Key, group => group.Select(error => error.ErrorMessage).Distinct().ToArray())),
            BookingNotFoundException missing => ProblemResponses.Create(httpContext, 404, missing.Code, missing.Message),
            DomainException domain => DomainProblem(httpContext, domain),
            BadHttpRequestException bad => BadRequestProblem(httpContext, bad),
            _ => ProblemResponses.Create(httpContext, 500, "server.error", "An unexpected error occurred.")
        };

        if (problem.Status == StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Unhandled error while processing {Path}", httpContext.Request.Path);

        await ProblemResponses.WriteAsync(httpContext, problem, cancellationToken);
        return true;
    }

    private static ProblemDetails DomainProblem(HttpContext context, DomainException exception)
    {
        var status = exception.Code switch
        {
            "booking.overlap" or "booking.concurrent_update" => 409,
            "booking.invalid_transition" => 422,
            "booking.start_in_past" or "booking.invalid_date_range" or "booking.invalid_id" or
            "resource.invalid_id" or "customer.invalid_name" or "customer.invalid_email" => 400,
            _ => 422
        };
        var field = exception.Code switch
        {
            "booking.start_in_past" => "start",
            "booking.invalid_date_range" => "end",
            "booking.invalid_id" => "id",
            "resource.invalid_id" => "resourceId",
            "customer.invalid_name" => "customer.name",
            "customer.invalid_email" => "customer.email",
            _ => "request"
        };
        return ProblemResponses.Create(context, status, exception.Code, exception.Message,
            status == 400 ? new Dictionary<string, string[]> { [field] = [exception.Message] } : null);
    }

    private static ProblemDetails BadRequestProblem(HttpContext context, BadHttpRequestException exception)
    {
        if (exception.StatusCode != 400)
        {
            var code = exception.StatusCode == 415 ? "http.unsupported_media_type" : "http.bad_request";
            return ProblemResponses.Create(context, exception.StatusCode, code);
        }

        var json = exception.InnerException as JsonException;
        var field = ProblemResponses.FieldName(json?.Path ?? "request");
        return ProblemResponses.Create(context, 400, "validation.failed",
            errors: new Dictionary<string, string[]> { [field] = ["The request body or parameter value is invalid."] });
    }
}
