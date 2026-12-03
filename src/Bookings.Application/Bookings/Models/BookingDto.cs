using System.Linq.Expressions;
using Bookings.Domain.Bookings;

namespace Bookings.Application.Bookings.Models;

public sealed record CustomerDto(string Name, string Email);

public sealed record BookingDto(
    Guid Id,
    string ResourceId,
    CustomerDto Customer,
    DateTimeOffset Start,
    DateTimeOffset End,
    string Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ConfirmedAt,
    DateTimeOffset? CancelledAt,
    string? CancellationReason)
{
    public static Expression<Func<Booking, BookingDto>> Projection { get; } = booking => new BookingDto(
        booking.Id.Value,
        booking.ResourceId.Value,
        new CustomerDto(booking.Customer.Name, booking.Customer.Email.Value),
        booking.Range.Start,
        booking.Range.End,
        booking.Status.ToString(),
        booking.CreatedAtUtc,
        booking.ConfirmedAtUtc,
        booking.CancelledAtUtc,
        booking.CancellationReason);

    private static readonly Func<Booking, BookingDto> Map = Projection.Compile();

    public static BookingDto From(Booking booking) => Map(booking);
}
