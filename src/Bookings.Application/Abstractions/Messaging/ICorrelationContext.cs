namespace Bookings.Application.Abstractions.Messaging;

public interface ICorrelationContext
{
    string CorrelationId { get; set; }
}

internal sealed class CorrelationContext : ICorrelationContext
{
    public string CorrelationId { get; set; } = Guid.NewGuid().ToString("N");
}
