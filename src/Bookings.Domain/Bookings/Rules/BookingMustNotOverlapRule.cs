using Bookings.Domain.Common;

namespace Bookings.Domain.Bookings.Rules;

internal sealed class BookingMustNotOverlapRule(bool hasConfirmedOverlap) : IBusinessRule
{
    public string Code => "booking.overlap";

    public string Message => "The resource already has an overlapping confirmed booking.";

    public bool IsBroken() => hasConfirmedOverlap;
}
