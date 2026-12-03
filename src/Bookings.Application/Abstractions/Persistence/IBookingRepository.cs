using Bookings.Domain.Bookings;
using Bookings.Domain.Common;

namespace Bookings.Application.Abstractions.Persistence;

public interface IBookingRepository
{
    Task<Booking?> GetByIdAsync(BookingId id, CancellationToken cancellationToken = default);
    Task AddAsync(Booking booking, CancellationToken cancellationToken = default);
    Task<bool> AnyAsync(ISpecification<Booking> specification, CancellationToken cancellationToken = default);
}
