import { Link, useNavigate } from 'react-router-dom';
import { ErrorNotice } from '../components/ErrorNotice';
import { Pagination } from '../components/Pagination';
import { BookingFilters } from '../features/bookings/components/BookingFilters';
import { BookingsTable } from '../features/bookings/components/BookingsTable';
import { useBookings } from '../features/bookings/queries';
import { useBookingFilters } from '../features/bookings/use-booking-filters';

export function BookingsPage() {
    const navigate = useNavigate();
    const { filters, search, applyFilters, changePage, clearFilters } = useBookingFilters();
    const query = useBookings(filters);
    return (
        <>
            <header className="page-heading">
                <div><h1>Reservas</h1><p className="muted">Consulta la disponibilidad y gestiona las reservas de tus recursos.</p></div>
                <Link className="button" to="/bookings/new">Nueva reserva</Link>
            </header>
            <BookingFilters key={search} filters={filters} onApply={applyFilters} onClear={clearFilters} />
            {query.isError && <ErrorNotice error={query.error} onRetry={() => void query.refetch()} />}
            {(!query.isError || query.data) && (
                <section className="panel table-panel" aria-label="Listado de reservas">
                    <BookingsTable bookings={query.data?.items ?? []} loading={query.isPending} search={search}
                        onOpen={booking => navigate(`/bookings/${booking.id}`, { state: { bookingsSearch: search } })} />
                    {query.data && <Pagination page={query.data.page} pageSize={query.data.pageSize}
                        totalCount={query.data.totalCount} disabled={query.isFetching} onPageChange={changePage} />}
                </section>
            )}
        </>
    );
}
