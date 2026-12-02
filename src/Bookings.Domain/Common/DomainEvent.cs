namespace Bookings.Domain.Common;

public abstract record DomainEvent : IDomainEvent
{
    protected DomainEvent(Guid eventId, DateTimeOffset occurredAt)
    {
        if (eventId == Guid.Empty)
        {
            throw new ArgumentException("A domain event requires a non-empty identity.", nameof(eventId));
        }

        EventId = eventId;
        OccurredAtUtc = occurredAt.ToUniversalTime();
    }

    public Guid EventId { get; }

    public DateTimeOffset OccurredAtUtc { get; }
}
