export type BookingStatus = 'Pending' | 'Confirmed' | 'Cancelled';

export interface Customer {
    name: string;
    email: string;
}

export interface Booking {
    id: string;
    resourceId: string;
    customer: Customer;
    start: string;
    end: string;
    status: BookingStatus;
    createdAt: string;
    confirmedAt: string | null;
    cancelledAt: string | null;
    cancellationReason: string | null;
}

export interface CreateBookingInput {
    resourceId: string;
    customer: Customer;
    start: string;
    end: string;
}

export interface CancelBookingInput {
    reason: string | null;
}

export interface PagedResult<T> {
    items: T[];
    page: number;
    pageSize: number;
    totalCount: number;
}

export const bookingSorts = {
    start: 'Inicio ascendente',
    '-start': 'Inicio descendente',
    end: 'Fin ascendente',
    '-end': 'Fin descendente',
    createdAt: 'Más antiguas primero',
    '-createdAt': 'Más recientes primero',
} as const;

export type BookingSort = keyof typeof bookingSorts;

export interface BookingListFilters {
    resourceId: string;
    from: string;
    to: string;
    page: number;
    pageSize: number;
    sort: BookingSort;
}
