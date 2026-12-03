using Bookings.Application.Abstractions.Persistence;
using Bookings.Domain.Bookings;
using Bookings.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Bookings.Infrastructure.Persistence;

internal sealed class BookingRepository(BookingsDbContext context) : IBookingRepository
{
    public Task<Booking?> GetByIdAsync(BookingId id, CancellationToken cancellationToken = default) =>
        context.Bookings.SingleOrDefaultAsync(booking => booking.Id == id, cancellationToken);

    public async Task AddAsync(Booking booking, CancellationToken cancellationToken = default)
    {
        await context.Bookings.AddAsync(booking, cancellationToken);
    }

    public Task<bool> AnyAsync(ISpecification<Booking> specification, CancellationToken cancellationToken = default) =>
        context.Bookings.AnyAsync(specification.ToExpression(), cancellationToken);
}
