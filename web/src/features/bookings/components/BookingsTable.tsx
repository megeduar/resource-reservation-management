import { Link } from 'react-router-dom';
import { GenericTable } from '../../../components/GenericTable';
import { formatDateTime } from '../../../lib/date-time';
import { BookingStatus } from './BookingStatus';
import type { Booking } from '../types';

interface BookingsTableProps {
    bookings: Booking[];
    loading: boolean;
    search: string;
    onOpen: (booking: Booking) => void;
}

export function BookingsTable({ bookings, loading, search, onOpen }: BookingsTableProps) {
    return (
        <GenericTable items={bookings} loading={loading} getRowKey={booking => booking.id} onRowClick={onOpen}
            columnCount={5} caption="Reservas de recursos" emptyText="No hay reservas con estos filtros."
            header={<><th scope="col">Recurso</th><th scope="col">Cliente</th><th scope="col">Inicio</th>
                <th scope="col">Fin</th><th scope="col">Estado</th></>}
            renderRow={booking => <>
                <td><Link to={`/bookings/${booking.id}`} state={{ bookingsSearch: search }}>{booking.resourceId}</Link></td>
                <td>{booking.customer.name}<span className="cell-secondary">{booking.customer.email}</span></td>
                <td><time dateTime={booking.start}>{formatDateTime(booking.start)}</time></td>
                <td><time dateTime={booking.end}>{formatDateTime(booking.end)}</time></td>
                <td><BookingStatus status={booking.status} /></td>
            </>} />
    );
}
