import { request } from '../../lib/http-client';
import { writeBookingFilters } from './filters';
import type { Booking, BookingListFilters, CancelBookingInput, CreateBookingInput, PagedResult } from './types';

export const bookingsApi = {
    list: (filters: BookingListFilters, signal?: AbortSignal) =>
        request<PagedResult<Booking>>('/bookings?' + writeBookingFilters(filters), { signal }),
    get: (id: string, signal?: AbortSignal) =>
        request<Booking>('/bookings/' + encodeURIComponent(id), { signal }),
    create: (input: CreateBookingInput) =>
        request<Booking>('/bookings', { method: 'POST', body: JSON.stringify(input) }),
    confirm: (id: string) =>
        request<Booking>(`/bookings/${encodeURIComponent(id)}/confirm`, { method: 'POST' }),
    cancel: (id: string, input: CancelBookingInput) =>
        request<Booking>(`/bookings/${encodeURIComponent(id)}/cancel`, { method: 'POST', body: JSON.stringify(input) }),
};
