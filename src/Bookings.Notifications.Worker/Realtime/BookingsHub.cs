using System.Text.Json;
using Microsoft.AspNetCore.SignalR;

namespace Bookings.Notifications.Worker.Realtime;

public sealed record BookingUpdate(
    Guid EventId,
    Guid BookingId,
    string EventType,
    JsonElement Payload);

public interface IBookingUpdatesClient
{
    Task BookingChanged(BookingUpdate update);
}

public sealed class BookingsHub : Hub<IBookingUpdatesClient>;
