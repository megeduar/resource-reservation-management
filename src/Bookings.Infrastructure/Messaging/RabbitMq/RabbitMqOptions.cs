namespace Bookings.Infrastructure.Messaging.RabbitMq;

public sealed class RabbitMqOptions
{
    public string ConnectionString { get; set; } = "amqp://guest:guest@localhost:5672/";
}
