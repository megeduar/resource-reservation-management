import type { Booking } from '../features/bookings/types';

export const booking: Booking = {
    id: '5be5930c-37e8-47d1-8692-87eebc5fa282',
    resourceId: 'Room-A',
    customer: { name: 'Ada Lovelace', email: 'ada@example.com' },
    start: '2035-01-15T10:00:00+00:00',
    end: '2035-01-15T11:00:00+00:00',
    status: 'Pending',
    createdAt: '2035-01-01T10:00:00+00:00',
    confirmedAt: null,
    cancelledAt: null,
    cancellationReason: null,
};

export function jsonResponse(body: unknown, status = 200) {
    return new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } });
}
