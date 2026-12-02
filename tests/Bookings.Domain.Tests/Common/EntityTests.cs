using Bookings.Domain.Common;
using Xunit;

namespace Bookings.Domain.Tests.Common;

public sealed class EntityTests
{
    [Fact]
    public void Entities_with_the_same_type_and_identity_are_equal_despite_different_attributes()
    {
        var id = Guid.NewGuid();
        var first = new TestEntity(id, "First");
        var second = new TestEntity(id, "Second");

        Assert.Equal(first, second);
        Assert.True(first == second);
        Assert.False(first != second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.Single(new HashSet<Entity<Guid>> { first, second });
    }

    [Fact]
    public void Entities_with_different_identities_are_not_equal()
    {
        var first = new TestEntity(Guid.NewGuid(), "Same name");
        var second = new TestEntity(Guid.NewGuid(), "Same name");

        Assert.NotEqual(first, second);
        Assert.True(first != second);
    }

    [Fact]
    public void Different_entity_types_do_not_share_identity()
    {
        var id = Guid.NewGuid();
        Entity<Guid> first = new TestEntity(id, "First");
        Entity<Guid> second = new OtherEntity(id);

        Assert.NotEqual(first, second);
        Assert.False(first == second);
    }

    [Fact]
    public void Default_identities_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => new TestEntity(Guid.Empty, "Invalid"));
    }

    private sealed class TestEntity(Guid id, string name) : Entity<Guid>(id)
    {
        public string Name { get; } = name;
    }

    private sealed class OtherEntity(Guid id) : Entity<Guid>(id);
}
