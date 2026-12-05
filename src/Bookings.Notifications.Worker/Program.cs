using Bookings.Notifications.Worker;
using Bookings.Notifications.Worker.Realtime;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(options => options.IncludeScopes = true);
builder.Services.AddNotifications(builder.Configuration);

await using var app = builder.Build();
await app.Services.MigrateNotificationsDatabaseAsync();
app.UseCors();
app.MapNotificationEndpoints();
await app.RunAsync();
