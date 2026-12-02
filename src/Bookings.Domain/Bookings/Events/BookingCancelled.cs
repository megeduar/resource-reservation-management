namespace Bookings.Domain.Bookings.Events;

public sealed record BookingCancelled : BookingDomainEvent
{
    internal BookingCancelled(Booking booking, DateTimeOffset occurredAt) : base(booking, occurredAt)
    {
        Reason = booking.CancellationReason;
    }

    public string? Reason { get; }
}
