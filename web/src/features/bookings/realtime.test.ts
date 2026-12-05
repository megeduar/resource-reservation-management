import { QueryClient } from '@tanstack/react-query';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { bookingKeys } from './queries';
import { subscribeToBookingUpdates } from './realtime';

const hub = vi.hoisted(() => ({
    start: vi.fn(), stop: vi.fn(), on: vi.fn(), off: vi.fn(),
    onreconnected: vi.fn(), onclose: vi.fn(),
}));

vi.mock('@microsoft/signalr', () => ({
    LogLevel: { Error: 4 },
    HubConnectionBuilder: class {
        withUrl() { return this; }
        withAutomaticReconnect() { return this; }
        configureLogging() { return this; }
        build() { return hub; }
    },
}));

afterEach(() => {
    vi.useRealTimers();
    vi.resetAllMocks();
});

describe('actualizaciones de reservas por SignalR', () => {
    it('invalida las listas y el detalle afectado, y recupera todo tras reconectar', async () => {
        hub.start.mockResolvedValue(undefined);
        hub.stop.mockResolvedValue(undefined);
        const client = new QueryClient();
        const invalidate = vi.spyOn(client, 'invalidateQueries');
        const dispose = subscribeToBookingUpdates(client);
        await Promise.resolve();
        expect(invalidate).toHaveBeenCalledWith({ queryKey: ['bookings'] });
        invalidate.mockClear();

        const changed = hub.on.mock.calls[0]![1] as (event: { bookingId: string }) => void;
        changed({ bookingId: 'booking-1' });
        expect(invalidate.mock.calls).toEqual([
            [{ queryKey: bookingKeys.lists() }],
            [{ queryKey: bookingKeys.detail('booking-1') }],
        ]);
        invalidate.mockClear();
        (hub.onreconnected.mock.calls[0]![0] as () => void)();
        expect(invalidate).toHaveBeenCalledWith({ queryKey: ['bookings'] });
        dispose();
        expect(hub.off).toHaveBeenCalledWith('BookingChanged');
        expect(hub.stop).toHaveBeenCalledOnce();
        client.clear();
    });

    it('reintenta el arranque y un cierre definitivo, y cancela los reintentos al desmontar', async () => {
        vi.useFakeTimers();
        hub.start.mockRejectedValueOnce(new Error('offline')).mockResolvedValue(undefined);
        hub.stop.mockResolvedValue(undefined);
        const client = new QueryClient();
        const dispose = subscribeToBookingUpdates(client);
        await vi.advanceTimersByTimeAsync(5_000);
        expect(hub.start).toHaveBeenCalledTimes(2);
        (hub.onclose.mock.calls[0]![0] as () => void)();
        await vi.advanceTimersByTimeAsync(5_000);
        expect(hub.start).toHaveBeenCalledTimes(3);
        (hub.onclose.mock.calls[0]![0] as () => void)();
        dispose();
        await vi.advanceTimersByTimeAsync(10_000);
        expect(hub.start).toHaveBeenCalledTimes(3);
        client.clear();
    });
});
