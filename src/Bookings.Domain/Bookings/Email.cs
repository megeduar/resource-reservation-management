using System.Net.Mail;
using Bookings.Domain.Common;

namespace Bookings.Domain.Bookings;

public sealed record Email : ValueObject
{
    public Email(string value)
    {
        var candidate = value?.Trim();

        if (string.IsNullOrWhiteSpace(candidate) ||
            !MailAddress.TryCreate(candidate, out var address) ||
            !string.Equals(address.Address, candidate, StringComparison.Ordinal))
        {
            throw new DomainException("customer.invalid_email", "A valid email address is required.");
        }

        Value = candidate;
    }

    public string Value { get; }
}
