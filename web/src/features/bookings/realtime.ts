import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import type { QueryClient } from '@tanstack/react-query';
import { config } from '../../config';
import { bookingKeys } from './queries';

export function subscribeToBookingUpdates(client: QueryClient) {
    const connection = new HubConnectionBuilder()
        .withUrl(config.notificationsHubUrl, { withCredentials: false })
        .withAutomaticReconnect()
        .configureLogging(LogLevel.Error)
        .build();
    let disposed = false;
    let retry: ReturnType<typeof setTimeout> | undefined;

    function refreshAll() {
        void client.invalidateQueries({ queryKey: ['bookings'] });
    }

    connection.on('BookingChanged', (event: { bookingId: string }) => {
        void client.invalidateQueries({ queryKey: bookingKeys.lists() });
        void client.invalidateQueries({ queryKey: bookingKeys.detail(event.bookingId) });
    });
    connection.onreconnected(refreshAll);

    // SignalR solo reconecta automáticamente una conexión que ya se había establecido.
    // También reintentamos el arranque y los cortes que agotan esos reintentos.
    function scheduleStart() {
        if (!disposed) retry = setTimeout(() => { void start(); }, 5_000);
    }

    async function start() {
        try {
            await connection.start();
            if (!disposed) refreshAll();
        } catch {
            scheduleStart();
        }
    }

    connection.onclose(scheduleStart);
    void start();

    return () => {
        disposed = true;
        clearTimeout(retry);
        connection.off('BookingChanged');
        void connection.stop();
    };
}
