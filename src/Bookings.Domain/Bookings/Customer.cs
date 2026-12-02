using Bookings.Domain.Common;

namespace Bookings.Domain.Bookings;

public sealed record Customer : ValueObject
{
    public Customer(string name, Email email)
    {
        var candidate = name?.Trim();

        if (string.IsNullOrWhiteSpace(candidate) || candidate.Length > 100)
        {
            throw new DomainException(
                "customer.invalid_name",
                "The customer name is required and cannot exceed 100 characters.");
        }

        ArgumentNullException.ThrowIfNull(email);

        Name = candidate;
        Email = email;
    }

    public string Name { get; }

    public Email Email { get; }
}
