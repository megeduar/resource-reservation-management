using Bookings.Domain.Common;

namespace Bookings.Domain.Bookings.States;

internal abstract class BookingState
{
    public virtual BookingStatus Confirm() =>
        throw new DomainException("booking.invalid_transition", "This booking cannot be confirmed.");

    public virtual BookingStatus Cancel() =>
        throw new DomainException("booking.invalid_transition", "This booking cannot be cancelled.");

    public static BookingState From(BookingStatus status) => status switch
    {
        BookingStatus.Pending => PendingBookingState.Instance,
        BookingStatus.Confirmed => ConfirmedBookingState.Instance,
        BookingStatus.Cancelled => CancelledBookingState.Instance,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown booking status.")
    };
}

internal sealed class PendingBookingState : BookingState
{
    public static PendingBookingState Instance { get; } = new();

    private PendingBookingState() { }

    public override BookingStatus Confirm() => BookingStatus.Confirmed;

    public override BookingStatus Cancel() => BookingStatus.Cancelled;
}

internal sealed class ConfirmedBookingState : BookingState
{
    public static ConfirmedBookingState Instance { get; } = new();

    private ConfirmedBookingState() { }

    public override BookingStatus Cancel() => BookingStatus.Cancelled;
}

internal sealed class CancelledBookingState : BookingState
{
    public static CancelledBookingState Instance { get; } = new();

    private CancelledBookingState() { }
}
