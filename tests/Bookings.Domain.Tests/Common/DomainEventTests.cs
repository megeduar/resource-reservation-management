using Bookings.Domain.Common;
using Xunit;

namespace Bookings.Domain.Tests.Common;

public sealed class DomainEventTests
{
    [Fact]
    public void Event_timestamp_is_normalized_to_utc_without_changing_the_instant()
    {
        var occurredAt = new DateTimeOffset(2026, 12, 2, 15, 30, 0, TimeSpan.FromHours(2));

        var domainEvent = new TestEvent(Guid.NewGuid(), occurredAt);

        Assert.Equal(TimeSpan.Zero, domainEvent.OccurredAtUtc.Offset);
        Assert.Equal(
            new DateTimeOffset(2026, 12, 2, 13, 30, 0, TimeSpan.Zero),
            domainEvent.OccurredAtUtc);
    }

    [Fact]
    public void Empty_event_id_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => new TestEvent(Guid.Empty, DateTimeOffset.UnixEpoch));
    }

    private sealed record TestEvent : DomainEvent
    {
        public TestEvent(Guid id, DateTimeOffset occurredAt) : base(id, occurredAt) { }
    }
}
