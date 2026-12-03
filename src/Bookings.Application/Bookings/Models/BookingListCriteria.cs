using Bookings.Domain.Bookings;

namespace Bookings.Application.Bookings.Models;

public enum BookingSort
{
    StartAscending,
    StartDescending,
    EndAscending,
    EndDescending,
    CreatedAtAscending,
    CreatedAtDescending
}

public sealed record BookingListCriteria(
    ResourceId? ResourceId,
    DateTimeOffset? From,
    DateTimeOffset? To,
    int Page,
    int PageSize,
    BookingSort Sort);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);
