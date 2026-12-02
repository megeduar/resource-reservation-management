using Bookings.Domain.Common;
using Xunit;

namespace Bookings.Domain.Tests.Common;

public sealed class BusinessRuleTests
{
    [Fact]
    public void Satisfied_rule_allows_the_entity_to_change()
    {
        var entity = new NamedEntity(Guid.NewGuid(), "Original");

        entity.Rename("Updated");

        Assert.Equal("Updated", entity.Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Broken_rule_throws_its_domain_error_before_changing_the_entity(string name)
    {
        var entity = new NamedEntity(Guid.NewGuid(), "Original");

        var exception = Assert.Throws<DomainException>(() => entity.Rename(name));

        Assert.Equal("test.name_required", exception.Code);
        Assert.Equal("A name is required.", exception.Message);
        Assert.Equal("Original", entity.Name);
    }

    [Fact]
    public void Aggregate_inherits_rule_checking_and_does_not_raise_events_when_the_rule_is_broken()
    {
        var aggregate = new SampleAggregate(Guid.NewGuid());

        Assert.Throws<DomainException>(() => aggregate.Change(new NameIsRequiredRule("")));

        Assert.False(aggregate.HasChanged);
        Assert.Empty(aggregate.DomainEvents);
    }

    [Fact]
    public void Null_rule_is_rejected_before_changing_the_aggregate()
    {
        var aggregate = new SampleAggregate(Guid.NewGuid());

        var exception = Assert.Throws<ArgumentNullException>(() => aggregate.Change(null!));

        Assert.Equal("rule", exception.ParamName);
        Assert.False(aggregate.HasChanged);
        Assert.Empty(aggregate.DomainEvents);
    }

    private sealed class NamedEntity(Guid id, string name) : Entity<Guid>(id)
    {
        public string Name { get; private set; } = name;

        public void Rename(string name)
        {
            CheckRule(new NameIsRequiredRule(name));
            Name = name;
        }
    }

    private sealed class SampleAggregate(Guid id) : AggregateRoot<Guid>(id)
    {
        public bool HasChanged { get; private set; }

        public void Change(IBusinessRule rule)
        {
            CheckRule(rule);
            HasChanged = true;
            RaiseDomainEvent(new SampleEvent(Guid.NewGuid(), DateTimeOffset.UnixEpoch));
        }
    }

    private sealed class NameIsRequiredRule(string name) : IBusinessRule
    {
        public string Code => "test.name_required";

        public string Message => "A name is required.";

        public bool IsBroken() => string.IsNullOrWhiteSpace(name);
    }

    private sealed record SampleEvent : DomainEvent
    {
        public SampleEvent(Guid id, DateTimeOffset occurredAt) : base(id, occurredAt) { }
    }
}
