using Bookings.Application.Bookings.Models;
using Bookings.Domain.Bookings;

namespace Bookings.Application.Abstractions.Persistence;

public interface IBookingReadService
{
    Task<BookingDto?> GetByIdAsync(BookingId id, CancellationToken cancellationToken = default);
    Task<PagedResult<BookingDto>> GetAsync(BookingListCriteria criteria, CancellationToken cancellationToken = default);
}
