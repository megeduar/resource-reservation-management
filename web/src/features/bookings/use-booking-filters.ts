import { useSearchParams } from 'react-router-dom';
import { readBookingFilters, writeBookingFilters } from './filters';
import type { BookingListFilters } from './types';

export function useBookingFilters() {
    const [params, setParams] = useSearchParams();
    const filters = readBookingFilters(params);
    return {
        filters,
        search: params.toString(),
        applyFilters: (next: Omit<BookingListFilters, 'page'>) => setParams(writeBookingFilters({ ...next, page: 1 })),
        changePage: (page: number) => setParams(writeBookingFilters({ ...filters, page })),
        clearFilters: () => setParams({}),
    };
}
