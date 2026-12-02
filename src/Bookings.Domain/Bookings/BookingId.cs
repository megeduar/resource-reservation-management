using Bookings.Domain.Common;

namespace Bookings.Domain.Bookings;

public sealed record BookingId : ValueObject
{
    public BookingId(Guid value)
    {
        if (value == Guid.Empty)
        {
            throw new DomainException("booking.invalid_id", "A booking identifier cannot be empty.");
        }

        Value = value;
    }

    public Guid Value { get; }
}
