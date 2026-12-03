using Bookings.Infrastructure.Messaging.Outbox;

namespace Bookings.Infrastructure.Messaging;

public interface IMessagePublisher
{
    Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken);
}
