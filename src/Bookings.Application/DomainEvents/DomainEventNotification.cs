using Bookings.Domain.Common;
using MediatR;

namespace Bookings.Application.DomainEvents;

public sealed record DomainEventNotification<TEvent>(TEvent Event) : INotification
    where TEvent : IDomainEvent;
