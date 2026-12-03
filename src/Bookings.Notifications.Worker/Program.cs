using Bookings.Notifications.Worker;

var builder = Host.CreateApplicationBuilder(args);
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(options => options.IncludeScopes = true);
builder.Services.AddNotifications(builder.Configuration);

using var host = builder.Build();
await host.Services.MigrateNotificationsDatabaseAsync();
await host.RunAsync();
