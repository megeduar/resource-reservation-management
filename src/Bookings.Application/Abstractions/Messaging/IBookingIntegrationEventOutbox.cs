using Bookings.Domain.Bookings.Events;

namespace Bookings.Application.Abstractions.Messaging;

public interface IBookingIntegrationEventOutbox
{
    void Add(BookingConfirmed domainEvent);
    void Add(BookingCancelled domainEvent);
}
