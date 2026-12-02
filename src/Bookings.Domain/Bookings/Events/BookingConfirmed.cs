namespace Bookings.Domain.Bookings.Events;

public sealed record BookingConfirmed : BookingDomainEvent
{
    internal BookingConfirmed(Booking booking, DateTimeOffset occurredAt) : base(booking, occurredAt) { }
}
