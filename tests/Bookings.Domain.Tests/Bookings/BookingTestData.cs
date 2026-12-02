using Bookings.Domain.Bookings;

namespace Bookings.Domain.Tests.Bookings;

internal static class BookingTestData
{
    public static readonly DateTimeOffset Now = new(2030, 1, 15, 9, 0, 0, TimeSpan.Zero);

    public static Booking Create(
        TimeProvider clock,
        string resource = "Room-A",
        int startMinutes = 60,
        int endMinutes = 120) =>
        Booking.Create(
            new ResourceId(resource),
            new Customer("Ada Lovelace", new Email("ada@example.com")),
            new DateRange(Now.AddMinutes(startMinutes), Now.AddMinutes(endMinutes)),
            clock);
}

internal sealed class TestTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    public DateTimeOffset UtcNow { get; set; } = utcNow;

    public override DateTimeOffset GetUtcNow() => UtcNow;
}
