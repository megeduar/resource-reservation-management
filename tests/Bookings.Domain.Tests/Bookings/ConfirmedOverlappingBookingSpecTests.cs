using Bookings.Domain.Bookings;
using Bookings.Domain.Bookings.Specifications;
using Xunit;

namespace Bookings.Domain.Tests.Bookings;

public sealed class ConfirmedOverlappingBookingSpecTests
{
    [Theory]
    [InlineData(BookingStatus.Confirmed, "Room-A", 90, 150, false, true)]
    [InlineData(BookingStatus.Confirmed, "Room-B", 90, 150, false, false)]
    [InlineData(BookingStatus.Pending, "Room-A", 90, 150, false, false)]
    [InlineData(BookingStatus.Cancelled, "Room-A", 90, 150, false, false)]
    [InlineData(BookingStatus.Confirmed, "Room-A", 120, 180, false, false)]
    [InlineData(BookingStatus.Confirmed, "Room-A", 90, 150, true, false)]
    public void Specification_only_matches_other_confirmed_overlapping_bookings_of_the_same_resource(
        BookingStatus status,
        string resource,
        int startMinutes,
        int endMinutes,
        bool excludeCandidate,
        bool matches)
    {
        var clock = new TestTimeProvider(BookingTestData.Now);
        var candidate = BookingTestData.Create(clock, resource, startMinutes, endMinutes);
        if (status == BookingStatus.Confirmed)
        {
            candidate.Confirm(false, clock);
        }
        else if (status == BookingStatus.Cancelled)
        {
            candidate.Cancel(clock);
        }

        var requestedRange = new DateRange(BookingTestData.Now.AddMinutes(60), BookingTestData.Now.AddMinutes(120));
        var spec = new ConfirmedOverlappingBookingSpec(
            new ResourceId("Room-A"),
            requestedRange,
            excludeCandidate ? candidate.Id : null);

        Assert.Equal(matches, spec.ToExpression().Compile()(candidate));
    }
}
