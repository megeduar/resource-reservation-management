using Bookings.Domain.Bookings.Events;
using Bookings.Domain.Bookings.Rules;
using Bookings.Domain.Bookings.States;
using Bookings.Domain.Common;

namespace Bookings.Domain.Bookings;

public sealed class Booking : AggregateRoot<BookingId>
{
    private Booking(
        BookingId id,
        ResourceId resourceId,
        Customer customer,
        DateRange range,
        DateTimeOffset createdAtUtc) : base(id)
    {
        ResourceId = resourceId;
        Customer = customer;
        Range = range;
        CreatedAtUtc = createdAtUtc;
        Status = BookingStatus.Pending;
    }

    public ResourceId ResourceId { get; private set; }

    public Customer Customer { get; private set; }

    public DateRange Range { get; private set; }

    public BookingStatus Status { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset? ConfirmedAtUtc { get; private set; }

    public DateTimeOffset? CancelledAtUtc { get; private set; }

    public string? CancellationReason { get; private set; }

    public static Booking Create(
        ResourceId resourceId,
        Customer customer,
        DateRange range,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(resourceId);
        ArgumentNullException.ThrowIfNull(customer);
        ArgumentNullException.ThrowIfNull(range);
        ArgumentNullException.ThrowIfNull(timeProvider);

        var now = timeProvider.GetUtcNow().ToUniversalTime();
        CheckRule(new BookingStartMustBeInFutureRule(range, now));

        var booking = new Booking(new BookingId(Guid.NewGuid()), resourceId, customer, range, now);
        booking.RaiseDomainEvent(new BookingCreated(booking, now));

        return booking;
    }

    // The application obtains this fact through ConfirmedOverlappingBookingSpec inside the command transaction.
    public void Confirm(bool hasConfirmedOverlap, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        var nextStatus = BookingState.From(Status).Confirm();
        CheckRule(new BookingMustNotOverlapRule(hasConfirmedOverlap));
        var now = timeProvider.GetUtcNow().ToUniversalTime();

        Status = nextStatus;
        ConfirmedAtUtc = now;
        RaiseDomainEvent(new BookingConfirmed(this, now));
    }

    public void Cancel(TimeProvider timeProvider, string? reason = null)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        var nextStatus = BookingState.From(Status).Cancel();
        var now = timeProvider.GetUtcNow().ToUniversalTime();

        Status = nextStatus;
        CancelledAtUtc = now;
        CancellationReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        RaiseDomainEvent(new BookingCancelled(this, now));
    }
}
