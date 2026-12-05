using System.Text.Json;
using Bookings.Notifications.Worker.Persistence;
using Microsoft.AspNetCore.SignalR;

namespace Bookings.Notifications.Worker.Realtime;

public sealed class BookingUpdates(IHubContext<BookingsHub, IBookingUpdatesClient> hub)
{
    public Task PublishAsync(Notification notification) =>
        hub.Clients.All.BookingChanged(new BookingUpdate(
            notification.EventId, notification.BookingId, notification.EventType,
            JsonSerializer.Deserialize<JsonElement>(notification.Payload)));
}
