using Bookings.Domain.Common;

namespace Bookings.Domain.Bookings;

public sealed record DateRange : ValueObject
{
    public DateRange(DateTimeOffset start, DateTimeOffset end)
    {
        if (start >= end)
        {
            throw new DomainException("booking.invalid_date_range", "Start must be earlier than End.");
        }

        Start = start.ToUniversalTime();
        End = end.ToUniversalTime();
    }

    public DateTimeOffset Start { get; }

    public DateTimeOffset End { get; }

    public bool Overlaps(DateRange other)
    {
        ArgumentNullException.ThrowIfNull(other);

        return Start < other.End && other.Start < End;
    }
}
