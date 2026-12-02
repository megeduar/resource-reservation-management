using Bookings.Domain.Common;

namespace Bookings.Domain.Bookings;

public sealed record ResourceId : ValueObject
{
    public ResourceId(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException("resource.invalid_id", "A resource identifier is required.");
        }

        Value = value.Trim();
    }

    public string Value { get; }
}
