using Bookings.Domain.Common;

namespace Bookings.Domain.Bookings.Events;

public abstract record BookingDomainEvent : DomainEvent
{
    protected BookingDomainEvent(Booking booking, DateTimeOffset occurredAt)
        : base(Guid.NewGuid(), occurredAt)
    {
        BookingId = booking.Id;
        ResourceId = booking.ResourceId;
        Customer = booking.Customer;
        Range = booking.Range;
    }

    public BookingId BookingId { get; }

    public ResourceId ResourceId { get; }

    public Customer Customer { get; }

    public DateRange Range { get; }
}
