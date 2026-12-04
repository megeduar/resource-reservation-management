import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { bookingsApi } from './api';
import type { Booking, BookingListFilters, CancelBookingInput, CreateBookingInput } from './types';

export const bookingKeys = {
    lists: () => ['bookings', 'list'] as const,
    list: (filters: BookingListFilters) => [...bookingKeys.lists(), filters] as const,
    detail: (id: string) => ['bookings', 'detail', id] as const,
};

export function useBookings(filters: BookingListFilters) {
    return useQuery({
        queryKey: bookingKeys.list(filters),
        queryFn: ({ signal }) => bookingsApi.list(filters, signal),
    });
}

export function useBooking(id: string) {
    return useQuery({
        queryKey: bookingKeys.detail(id),
        queryFn: ({ signal }) => bookingsApi.get(id, signal),
        enabled: Boolean(id),
    });
}

function useBookingMutation<TInput>(mutationFn: (input: TInput) => Promise<Booking>) {
    const client = useQueryClient();
    return useMutation({
        mutationFn,
        onSuccess: async booking => {
            client.setQueryData(bookingKeys.detail(booking.id), booking);
            await client.invalidateQueries({ queryKey: bookingKeys.lists() });
        },
    });
}

export function useCreateBooking() {
    return useBookingMutation((input: CreateBookingInput) => bookingsApi.create(input));
}

export function useConfirmBooking(id: string) {
    return useBookingMutation((_input: void) => bookingsApi.confirm(id));
}

export function useCancelBooking(id: string) {
    return useBookingMutation((input: CancelBookingInput) => bookingsApi.cancel(id, input));
}
