namespace Bookings.Application.Bookings;

public sealed class BookingNotFoundException(Guid bookingId)
    : Exception($"Booking '{bookingId}' was not found.")
{
    public string Code => "booking.not_found";

    public Guid BookingId { get; } = bookingId;
}
