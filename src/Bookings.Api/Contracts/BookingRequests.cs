using Bookings.Api.Serialization;
using Bookings.Application.Bookings.Models;
using Bookings.Application.Bookings.Queries;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Mvc;

namespace Bookings.Api.Contracts;

public sealed record CreateBookingRequest(string ResourceId, CustomerDto Customer, DateTimeOffset Start, DateTimeOffset End);

public sealed record CancelBookingRequest(string? Reason);

public sealed class BookingListRequest
{
    [FromQuery(Name = "resourceId")] public string? ResourceId { get; init; }
    [FromQuery(Name = "from")] public string? From { get; init; }
    [FromQuery(Name = "to")] public string? To { get; init; }
    [FromQuery(Name = "page")] public int? Page { get; init; }
    [FromQuery(Name = "pageSize")] public int? PageSize { get; init; }
    [FromQuery(Name = "sort")] public string? Sort { get; init; }

    public GetBookingsQuery ToQuery()
    {
        var errors = new List<ValidationFailure>();
        var from = ParseDate(From, "from", errors);
        var to = ParseDate(To, "to", errors);
        if (errors.Count != 0)
            throw new ValidationException(errors);

        var sort = (Sort ?? "start").Trim().ToLowerInvariant() switch
        {
            "start" => BookingSort.StartAscending,
            "-start" => BookingSort.StartDescending,
            "end" => BookingSort.EndAscending,
            "-end" => BookingSort.EndDescending,
            "createdat" => BookingSort.CreatedAtAscending,
            "-createdat" => BookingSort.CreatedAtDescending,
            _ => (BookingSort)(-1)
        };
        return new GetBookingsQuery(ResourceId, from, to, Page ?? 1, PageSize ?? 20, sort);
    }

    private static DateTimeOffset? ParseDate(string? value, string field, List<ValidationFailure> errors)
    {
        if (value is null)
            return null;
        if (OffsetDateTime.TryParse(value, out var result))
            return result;

        errors.Add(new ValidationFailure(field, "Use an ISO 8601 date with an explicit offset.")
        {
            ErrorCode = "request.invalid_date"
        });
        return null;
    }
}
