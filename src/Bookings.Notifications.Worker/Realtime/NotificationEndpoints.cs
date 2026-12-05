namespace Bookings.Notifications.Worker.Realtime;

public static class NotificationEndpoints
{
    public static void MapNotificationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapHub<BookingsHub>("/hubs/bookings");
        endpoints.MapGet("/health", () => Results.Ok(new { status = "Healthy" }));
    }
}
