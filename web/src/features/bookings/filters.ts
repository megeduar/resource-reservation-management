import { bookingSorts } from './types';
import type { BookingListFilters, BookingSort } from './types';

function positiveInteger(value: string | null, fallback: number, max = Number.MAX_SAFE_INTEGER): number {
    const parsed = Number(value);
    return Number.isSafeInteger(parsed) && parsed > 0 && parsed <= max ? parsed : fallback;
}

export function readBookingFilters(params: URLSearchParams): BookingListFilters {
    const sort = params.get('sort') ?? 'start';
    return {
        resourceId: params.get('resourceId')?.trim() ?? '',
        from: params.get('from') ?? '',
        to: params.get('to') ?? '',
        page: positiveInteger(params.get('page'), 1),
        pageSize: positiveInteger(params.get('pageSize'), 20, 100),
        sort: Object.hasOwn(bookingSorts, sort) ? sort as BookingSort : 'start',
    };
}

export function writeBookingFilters(filters: BookingListFilters): URLSearchParams {
    const params = new URLSearchParams();
    if (filters.resourceId) params.set('resourceId', filters.resourceId);
    if (filters.from) params.set('from', filters.from);
    if (filters.to) params.set('to', filters.to);
    params.set('page', String(filters.page));
    params.set('pageSize', String(filters.pageSize));
    params.set('sort', filters.sort);
    return params;
}
