import { Link, useLocation, useParams } from 'react-router-dom';
import { ErrorNotice } from '../components/ErrorNotice';
import { BookingActions } from '../features/bookings/components/BookingActions';
import { BookingDetails } from '../features/bookings/components/BookingDetails';
import { useBooking } from '../features/bookings/queries';

export function BookingDetailsPage() {
    const { id = '' } = useParams();
    const location = useLocation();
    const query = useBooking(id);
    const state: unknown = location.state;
    const search = state && typeof state === 'object' && 'bookingsSearch' in state
        && typeof state.bookingsSearch === 'string' ? state.bookingsSearch : '';
    return (
        <>
            <Link className="back-link" to={search ? `/bookings?${search}` : '/bookings'}>← Volver a reservas</Link>
            <header className="page-heading"><h1>Detalle de la reserva</h1>
                <button className="button secondary" type="button" disabled={query.isFetching} onClick={() => void query.refetch()}>Actualizar</button>
            </header>
            {query.isPending && <p role="status" className="panel">Cargando reserva…</p>}
            {query.isError && <ErrorNotice error={query.error} onRetry={() => void query.refetch()} />}
            {query.data && <div className="detail-layout"><BookingDetails booking={query.data} />
                <BookingActions key={`${query.data.id}:${query.data.status}`} booking={query.data} /></div>}
        </>
    );
}
