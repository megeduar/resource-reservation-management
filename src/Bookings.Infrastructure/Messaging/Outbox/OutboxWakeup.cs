using System.Threading.Channels;

namespace Bookings.Infrastructure.Messaging.Outbox;

public sealed class OutboxOptions
{
    public int RecoveryIntervalSeconds { get; set; } = 2;
}

// La base de datos conserva los eventos. Este canal solo agrupa avisos de trabajo nuevo.
public sealed class OutboxWakeup
{
    private readonly Channel<bool> _channel = Channel.CreateBounded<bool>(new BoundedChannelOptions(1)
    {
        SingleReader = true,
        SingleWriter = false,
        FullMode = BoundedChannelFullMode.DropWrite,
        AllowSynchronousContinuations = false
    });

    public void Signal() => _channel.Writer.TryWrite(true);

    public async Task<bool> WaitAsync(TimeSpan recoveryInterval, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(recoveryInterval);
        try { return await _channel.Reader.ReadAsync(timeout.Token); }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return false; }
    }
}
