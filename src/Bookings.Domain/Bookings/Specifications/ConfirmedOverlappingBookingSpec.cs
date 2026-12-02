using System.Linq.Expressions;
using Bookings.Domain.Common;

namespace Bookings.Domain.Bookings.Specifications;

public sealed class ConfirmedOverlappingBookingSpec : ISpecification<Booking>
{
    private readonly ResourceId _resourceId;
    private readonly DateRange _range;
    private readonly BookingId? _excludeId;

    public ConfirmedOverlappingBookingSpec(ResourceId resourceId, DateRange range, BookingId? excludeId = null)
    {
        ArgumentNullException.ThrowIfNull(resourceId);
        ArgumentNullException.ThrowIfNull(range);

        _resourceId = resourceId;
        _range = range;
        _excludeId = excludeId;
    }

    public Expression<Func<Booking, bool>> ToExpression() =>
        booking => booking.Status == BookingStatus.Confirmed &&
                   booking.ResourceId == _resourceId &&
                   (_excludeId == null || booking.Id != _excludeId) &&
                   booking.Range.Start < _range.End &&
                   _range.Start < booking.Range.End;
}
