import { formatDateTime } from '../../../lib/date-time';
import { BookingStatus } from './BookingStatus';
import type { Booking } from '../types';

export function BookingDetails({ booking }: { booking: Booking }) {
    return (
        <section className="panel" aria-label="Datos de la reserva">
            <div className="section-heading"><h2>{booking.resourceId}</h2><BookingStatus status={booking.status} /></div>
            <dl className="details-grid">
                <div><dt>Cliente</dt><dd>{booking.customer.name}</dd></div>
                <div><dt>Email</dt><dd>{booking.customer.email}</dd></div>
                <div><dt>Inicio · hora local</dt><dd><time dateTime={booking.start}>{formatDateTime(booking.start)}</time></dd></div>
                <div><dt>Fin · hora local</dt><dd><time dateTime={booking.end}>{formatDateTime(booking.end)}</time></dd></div>
                <div><dt>Creada</dt><dd>{formatDateTime(booking.createdAt)}</dd></div>
                <div><dt>Confirmada</dt><dd>{formatDateTime(booking.confirmedAt)}</dd></div>
                <div><dt>Cancelada</dt><dd>{formatDateTime(booking.cancelledAt)}</dd></div>
                {booking.cancellationReason && <div><dt>Motivo de cancelación</dt><dd>{booking.cancellationReason}</dd></div>}
            </dl>
        </section>
    );
}
