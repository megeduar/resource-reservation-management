using Bookings.Application.Abstractions.Persistence;
using Bookings.Application.Bookings.Models;
using Bookings.Domain.Bookings;
using Microsoft.EntityFrameworkCore;

namespace Bookings.Infrastructure.Persistence;

internal sealed class BookingReadService(BookingsDbContext context) : IBookingReadService
{
    public Task<BookingDto?> GetByIdAsync(BookingId id, CancellationToken cancellationToken = default) =>
        context.Bookings.AsNoTracking().Where(booking => booking.Id == id)
            .Select(BookingDto.Projection).SingleOrDefaultAsync(cancellationToken);

    public async Task<PagedResult<BookingDto>> GetAsync(
        BookingListCriteria criteria,
        CancellationToken cancellationToken = default)
    {
        var query = context.Bookings.AsNoTracking();
        if (criteria.ResourceId is not null)
        {
            var term = criteria.ResourceId.Value.Replace("!", "!!").Replace("%", "!%").Replace("_", "!_");
            var pattern = $"%{term}%";

            query = context.Bookings.FromSqlInterpolated($"""
                SELECT b.*, b.xmin,
                    b.start AS "Range_Start", b."end" AS "Range_End",
                    b.customer_name AS "Customer_Name", b.customer_email AS "Customer_Email"
                FROM booking.bookings AS b
                WHERE b.resource_id ILIKE {pattern} ESCAPE '!'
                """).AsNoTracking();
        }
        if (criteria.From.HasValue)
            query = query.Where(booking => booking.Range.End > criteria.From.Value);
        if (criteria.To.HasValue)
            query = query.Where(booking => booking.Range.Start < criteria.To.Value);

        var totalCount = await query.CountAsync(cancellationToken);
        var ordered = criteria.Sort switch
        {
            BookingSort.StartAscending => query.OrderBy(booking => booking.Range.Start),
            BookingSort.StartDescending => query.OrderByDescending(booking => booking.Range.Start),
            BookingSort.EndAscending => query.OrderBy(booking => booking.Range.End),
            BookingSort.EndDescending => query.OrderByDescending(booking => booking.Range.End),
            BookingSort.CreatedAtAscending => query.OrderBy(booking => booking.CreatedAtUtc),
            BookingSort.CreatedAtDescending => query.OrderByDescending(booking => booking.CreatedAtUtc),
            _ => throw new ArgumentOutOfRangeException(nameof(criteria.Sort))
        };
        var items = await ordered.ThenBy(booking => booking.Id)
            .Skip(checked((criteria.Page - 1) * criteria.PageSize)).Take(criteria.PageSize)
            .Select(BookingDto.Projection).ToListAsync(cancellationToken);

        return new PagedResult<BookingDto>(items, criteria.Page, criteria.PageSize, totalCount);
    }
}
