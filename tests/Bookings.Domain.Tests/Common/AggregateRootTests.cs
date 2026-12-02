using Bookings.Domain.Common;
using Xunit;

namespace Bookings.Domain.Tests.Common;

public sealed class AggregateRootTests
{
    [Fact]
    public void Events_remain_pending_in_order_until_explicitly_cleared()
    {
        var aggregate = new TestAggregate(Guid.NewGuid());
        var first = new TestEvent(Guid.NewGuid(), DateTimeOffset.UnixEpoch);
        var second = new TestEvent(Guid.NewGuid(), DateTimeOffset.UnixEpoch.AddMinutes(1));

        aggregate.Raise(first);
        aggregate.Raise(second);

        IAggregateRoot trackedAggregate = aggregate;
        Assert.Collection(
            trackedAggregate.DomainEvents,
            domainEvent => Assert.Same(first, domainEvent),
            domainEvent => Assert.Same(second, domainEvent));
        Assert.Equal(2, trackedAggregate.DomainEvents.Count);

        trackedAggregate.ClearDomainEvents();

        Assert.Empty(trackedAggregate.DomainEvents);

        aggregate.Raise(first);
        Assert.Same(first, Assert.Single(trackedAggregate.DomainEvents));
    }

    [Fact]
    public void External_code_cannot_mutate_the_pending_event_collection()
    {
        var aggregate = new TestAggregate(Guid.NewGuid());
        var domainEvent = new TestEvent(Guid.NewGuid(), DateTimeOffset.UnixEpoch);
        aggregate.Raise(domainEvent);

        var collection = Assert.IsAssignableFrom<ICollection<IDomainEvent>>(aggregate.DomainEvents);

        Assert.True(collection.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => collection.Clear());
        Assert.Throws<NotSupportedException>(() => collection.Add(domainEvent));
        Assert.Same(domainEvent, Assert.Single(aggregate.DomainEvents));
    }

    private sealed class TestAggregate(Guid id) : AggregateRoot<Guid>(id)
    {
        public void Raise(IDomainEvent domainEvent) => RaiseDomainEvent(domainEvent);
    }

    private sealed record TestEvent : DomainEvent
    {
        public TestEvent(Guid id, DateTimeOffset occurredAt) : base(id, occurredAt) { }
    }
}
