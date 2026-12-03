using System.Text.Json;
using Bookings.Application.Abstractions.Messaging;
using Bookings.Contracts;
using Bookings.Domain.Bookings.Events;
using Bookings.Infrastructure.Messaging.RabbitMq;
using Bookings.Infrastructure.Persistence;

namespace Bookings.Infrastructure.Messaging.Outbox;

internal sealed class BookingIntegrationEventOutbox(BookingsDbContext context, ICorrelationContext correlation)
    : IBookingIntegrationEventOutbox
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public void Add(BookingConfirmed domainEvent)
    {
        var message = new BookingConfirmedV1(
            domainEvent.EventId, domainEvent.OccurredAtUtc, correlation.CorrelationId,
            domainEvent.BookingId.Value, domainEvent.ResourceId.Value,
            domainEvent.Range.Start, domainEvent.Range.End, domainEvent.Customer.Email.Value);
        Enqueue(domainEvent, message, RabbitMqTopology.ConfirmedRoutingKey);
    }

    public void Add(BookingCancelled domainEvent)
    {
        var message = new BookingCancelledV1(
            domainEvent.EventId, domainEvent.OccurredAtUtc, correlation.CorrelationId,
            domainEvent.BookingId.Value, domainEvent.ResourceId.Value,
            domainEvent.Range.Start, domainEvent.Range.End, domainEvent.Customer.Email.Value, domainEvent.Reason);
        Enqueue(domainEvent, message, RabbitMqTopology.CancelledRoutingKey);
    }

    private void Enqueue<T>(BookingDomainEvent domainEvent, T message, string routingKey) =>
        context.OutboxMessages.Add(new OutboxMessage(
            domainEvent.EventId, domainEvent.OccurredAtUtc, correlation.CorrelationId,
            typeof(T).Name, routingKey, JsonSerializer.Serialize(message, JsonOptions)));
}
