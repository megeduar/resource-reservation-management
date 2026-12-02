namespace Bookings.Domain.Common;

public sealed class DomainException : Exception
{
    public DomainException(string code, string message) : base(message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        Code = code;
    }

    public string Code { get; }
}
