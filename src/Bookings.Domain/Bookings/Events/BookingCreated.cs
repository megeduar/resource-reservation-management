namespace Bookings.Domain.Bookings.Events;

public sealed record BookingCreated : BookingDomainEvent
{
    internal BookingCreated(Booking booking, DateTimeOffset occurredAt) : base(booking, occurredAt) { }
}
