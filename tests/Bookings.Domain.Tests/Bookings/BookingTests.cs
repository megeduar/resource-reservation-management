using Bookings.Domain.Bookings;
using Bookings.Domain.Bookings.Events;
using Bookings.Domain.Common;
using Xunit;

namespace Bookings.Domain.Tests.Bookings;

public sealed class BookingTests
{
    [Fact]
    public void Create_confirm_and_cancel_record_their_timestamps_and_event_snapshots()
    {
        var clock = new TestTimeProvider(BookingTestData.Now);

        var booking = BookingTestData.Create(clock);

        Assert.Equal(BookingStatus.Pending, booking.Status);
        Assert.NotEqual(Guid.Empty, booking.Id.Value);
        Assert.Equal(clock.UtcNow, booking.CreatedAtUtc);
        Assert.Null(booking.ConfirmedAtUtc);
        Assert.Null(booking.CancelledAtUtc);
        var created = Assert.IsType<BookingCreated>(Assert.Single(booking.DomainEvents));

        clock.UtcNow = clock.UtcNow.AddMinutes(1);
        booking.Confirm(false, clock);

        Assert.Equal(BookingStatus.Confirmed, booking.Status);
        Assert.Equal(clock.UtcNow, booking.ConfirmedAtUtc);
        var confirmedAt = booking.ConfirmedAtUtc;

        clock.UtcNow = clock.UtcNow.AddMinutes(1);
        booking.Cancel(clock, "  Change of plans  ");

        Assert.Equal(BookingStatus.Cancelled, booking.Status);
        Assert.Equal(confirmedAt, booking.ConfirmedAtUtc);
        Assert.Equal(clock.UtcNow, booking.CancelledAtUtc);
        Assert.Equal("Change of plans", booking.CancellationReason);

        Assert.Collection(
            booking.DomainEvents,
            domainEvent => Assert.Same(created, domainEvent),
            domainEvent => Assert.IsType<BookingConfirmed>(domainEvent),
            domainEvent =>
            {
                var cancelled = Assert.IsType<BookingCancelled>(domainEvent);
                Assert.Equal("Change of plans", cancelled.Reason);
            });

        var events = booking.DomainEvents.Cast<BookingDomainEvent>().ToArray();
        Assert.Equal(3, events.Select(domainEvent => domainEvent.EventId).Distinct().Count());
        Assert.All(events, domainEvent =>
        {
            Assert.NotEqual(Guid.Empty, domainEvent.EventId);
            Assert.Equal(booking.Id, domainEvent.BookingId);
            Assert.Equal(booking.ResourceId, domainEvent.ResourceId);
            Assert.Equal(booking.Customer, domainEvent.Customer);
            Assert.Equal(booking.Range, domainEvent.Range);
            Assert.Equal(TimeSpan.Zero, domainEvent.OccurredAtUtc.Offset);
        });
        Assert.Equal(booking.CreatedAtUtc, events[0].OccurredAtUtc);
        Assert.Equal(booking.ConfirmedAtUtc, events[1].OccurredAtUtc);
        Assert.Equal(booking.CancelledAtUtc, events[2].OccurredAtUtc);
    }

    [Fact]
    public void Pending_booking_can_be_cancelled_without_a_reason()
    {
        var clock = new TestTimeProvider(BookingTestData.Now);
        var booking = BookingTestData.Create(clock);
        booking.ClearDomainEvents();

        booking.Cancel(clock);

        Assert.Equal(BookingStatus.Cancelled, booking.Status);
        Assert.Null(booking.ConfirmedAtUtc);
        Assert.Equal(clock.UtcNow, booking.CancelledAtUtc);
        Assert.Null(booking.CancellationReason);
        Assert.Null(Assert.IsType<BookingCancelled>(Assert.Single(booking.DomainEvents)).Reason);
    }

    [Theory]
    [InlineData(BookingStatus.Confirmed, true)]
    [InlineData(BookingStatus.Cancelled, true)]
    [InlineData(BookingStatus.Cancelled, false)]
    public void Invalid_transitions_preserve_state_timestamps_and_pending_events(
        BookingStatus initialStatus,
        bool confirm)
    {
        var clock = new TestTimeProvider(BookingTestData.Now);
        var booking = BookingTestData.Create(clock);
        if (initialStatus == BookingStatus.Confirmed)
        {
            booking.Confirm(false, clock);
        }
        else
        {
            booking.Cancel(clock, "Original reason");
        }

        booking.ClearDomainEvents();
        var before = (booking.Status, booking.ConfirmedAtUtc, booking.CancelledAtUtc, booking.CancellationReason);
        clock.UtcNow = clock.UtcNow.AddMinutes(1);

        var exception = Assert.Throws<DomainException>(() =>
        {
            if (confirm)
            {
                booking.Confirm(false, clock);
            }
            else
            {
                booking.Cancel(clock, "Different reason");
            }
        });

        Assert.Equal("booking.invalid_transition", exception.Code);
        Assert.Equal(before, (booking.Status, booking.ConfirmedAtUtc, booking.CancelledAtUtc, booking.CancellationReason));
        Assert.Empty(booking.DomainEvents);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void Booking_start_must_be_strictly_after_the_injected_clock(int startOffsetTicks)
    {
        var clock = new TestTimeProvider(BookingTestData.Now);
        var range = new DateRange(clock.UtcNow.AddTicks(startOffsetTicks), clock.UtcNow.AddHours(1));

        var exception = Assert.Throws<DomainException>(() => Booking.Create(
            new ResourceId("Room-A"),
            new Customer("Ada", new Email("ada@example.com")),
            range,
            clock));

        Assert.Equal("booking.start_in_past", exception.Code);
    }

    [Fact]
    public void Overlap_prevents_confirmation_without_changing_the_booking_or_raising_an_event()
    {
        var clock = new TestTimeProvider(BookingTestData.Now);
        var booking = BookingTestData.Create(clock);
        booking.ClearDomainEvents();

        var exception = Assert.Throws<DomainException>(() => booking.Confirm(true, clock));

        Assert.Equal("booking.overlap", exception.Code);
        Assert.Equal(BookingStatus.Pending, booking.Status);
        Assert.Null(booking.ConfirmedAtUtc);
        Assert.Empty(booking.DomainEvents);
    }
}
