using Microsoft.AspNetCore.SignalR;

namespace Bookings.Realtime;

public sealed class BookingsHub : Hub;

public sealed class RealtimeConsumerStatus
{
    private int _connected;
    public bool IsConnected { get => Volatile.Read(ref _connected) == 1; set => Volatile.Write(ref _connected, value ? 1 : 0); }
}

public sealed class RealtimeOptions
{
    public string ConnectionString { get; set; } = "";
    public int ReconnectDelaySeconds { get; set; } = 5;
}
