using Bookings.Domain.Common;

namespace Bookings.Domain.Bookings.Rules;

internal sealed class BookingStartMustBeInFutureRule(DateRange range, DateTimeOffset now) : IBusinessRule
{
    public string Code => "booking.start_in_past";

    public string Message => "The booking must start in the future.";

    public bool IsBroken() => range.Start <= now;
}
