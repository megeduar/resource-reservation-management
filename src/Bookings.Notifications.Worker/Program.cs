var builder = Host.CreateApplicationBuilder(args);

builder.Logging.AddJsonConsole();

using var host = builder.Build();

host.Services.GetRequiredService<ILoggerFactory>()
    .CreateLogger("Bookings.Notifications.Worker")
    .LogInformation("Notifications host started. RabbitMQ consumers are not configured yet.");

await host.RunAsync();
