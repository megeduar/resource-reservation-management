using Bookings.Domain.Bookings;

namespace Bookings.Application.Tests;

internal static class BookingTestData
{
    public static readonly DateTimeOffset Now = new(2030, 1, 15, 9, 0, 0, TimeSpan.Zero);

    public static Booking Create(TimeProvider clock) => Booking.Create(
        new ResourceId("Room-A"),
        new Customer("Ada", new Email("ada@example.com")),
        new DateRange(Now.AddDays(1), Now.AddDays(1).AddHours(1)),
        clock);
}

internal sealed class TestClock : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => BookingTestData.Now;
}
