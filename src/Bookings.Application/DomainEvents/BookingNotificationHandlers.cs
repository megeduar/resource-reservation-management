using Bookings.Application.Abstractions.Messaging;
using Bookings.Domain.Bookings.Events;
using MediatR;

namespace Bookings.Application.DomainEvents;

internal sealed class BookingConfirmedHandler(IBookingIntegrationEventOutbox outbox)
    : INotificationHandler<DomainEventNotification<BookingConfirmed>>
{
    public Task Handle(DomainEventNotification<BookingConfirmed> notification, CancellationToken cancellationToken)
    {
        outbox.Add(notification.Event);
        return Task.CompletedTask;
    }
}

internal sealed class BookingCancelledHandler(IBookingIntegrationEventOutbox outbox)
    : INotificationHandler<DomainEventNotification<BookingCancelled>>
{
    public Task Handle(DomainEventNotification<BookingCancelled> notification, CancellationToken cancellationToken)
    {
        outbox.Add(notification.Event);
        return Task.CompletedTask;
    }
}
