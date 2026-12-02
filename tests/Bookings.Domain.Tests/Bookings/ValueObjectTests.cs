using Bookings.Domain.Bookings;
using Bookings.Domain.Common;
using Xunit;

namespace Bookings.Domain.Tests.Bookings;

public sealed class ValueObjectTests
{
    [Theory]
    [InlineData(0, 60, true)]
    [InlineData(30, 90, true)]
    [InlineData(15, 45, true)]
    [InlineData(-15, 75, true)]
    [InlineData(60, 120, false)]
    [InlineData(-60, 0, false)]
    [InlineData(90, 120, false)]
    public void Date_ranges_use_symmetric_half_open_intersections(int start, int end, bool overlaps)
    {
        var first = new DateRange(BookingTestData.Now, BookingTestData.Now.AddMinutes(60));
        var second = new DateRange(BookingTestData.Now.AddMinutes(start), BookingTestData.Now.AddMinutes(end));

        Assert.Equal(overlaps, first.Overlaps(second));
        Assert.Equal(overlaps, second.Overlaps(first));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Date_range_rejects_an_end_equal_to_or_before_start(int endOffset)
    {
        var exception = Assert.Throws<DomainException>(() =>
            new DateRange(BookingTestData.Now, BookingTestData.Now.AddMinutes(endOffset)));

        Assert.Equal("booking.invalid_date_range", exception.Code);
    }

    [Fact]
    public void Date_ranges_normalize_offsets_and_compare_the_same_instants_by_value()
    {
        var start = new DateTimeOffset(2030, 1, 15, 10, 0, 0, TimeSpan.FromHours(2));
        var end = new DateTimeOffset(2030, 1, 15, 10, 0, 0, TimeSpan.FromHours(1));
        var range = new DateRange(start, end);
        var equivalent = new DateRange(start.ToUniversalTime(), end.ToUniversalTime());

        Assert.Equal(TimeSpan.Zero, range.Start.Offset);
        Assert.Equal(TimeSpan.Zero, range.End.Offset);
        Assert.Equal(TimeSpan.FromHours(1), range.End - range.Start);
        Assert.Equal(equivalent, range);
        Assert.True(range.Overlaps(equivalent));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(100, true)]
    [InlineData(101, false)]
    public void Customer_name_is_required_and_limited_to_100_characters(int length, bool valid)
    {
        var name = new string('A', length);
        var email = new Email("ada@example.com");

        if (valid)
        {
            Assert.Equal(name, new Customer(name, email).Name);
        }
        else
        {
            var exception = Assert.Throws<DomainException>(() => new Customer(name, email));
            Assert.Equal("customer.invalid_name", exception.Code);
        }
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("Ada <ada@example.com>")]
    public void Email_rejects_invalid_addresses(string value)
    {
        var exception = Assert.Throws<DomainException>(() => new Email(value));

        Assert.Equal("customer.invalid_email", exception.Code);
    }

    [Fact]
    public void Identifiers_reject_empty_values()
    {
        Assert.Equal(
            "booking.invalid_id",
            Assert.Throws<DomainException>(() => new BookingId(Guid.Empty)).Code);
        Assert.Equal(
            "resource.invalid_id",
            Assert.Throws<DomainException>(() => new ResourceId("   ")).Code);
    }
}
