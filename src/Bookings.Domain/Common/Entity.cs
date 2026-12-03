namespace Bookings.Domain.Common;

public abstract class Entity<TId> : IEquatable<Entity<TId>>
    where TId : notnull
{
    protected Entity() { }

    protected Entity(TId id)
    {
        if (EqualityComparer<TId>.Default.Equals(id, default!))
        {
            throw new ArgumentException("An entity requires a non-default identity.", nameof(id));
        }

        Id = id;
    }

    public TId Id { get; private set; } = default!;

    protected static void CheckRule(IBusinessRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        if (rule.IsBroken())
        {
            throw new DomainException(rule.Code, rule.Message);
        }
    }

    public bool Equals(Entity<TId>? other) =>
        ReferenceEquals(this, other) ||
        (other is not null &&
         GetType() == other.GetType() &&
         EqualityComparer<TId>.Default.Equals(Id, other.Id));

    public override bool Equals(object? obj) => obj is Entity<TId> other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(GetType(), Id);

    public static bool operator ==(Entity<TId>? left, Entity<TId>? right) => Equals(left, right);

    public static bool operator !=(Entity<TId>? left, Entity<TId>? right) => !Equals(left, right);
}
