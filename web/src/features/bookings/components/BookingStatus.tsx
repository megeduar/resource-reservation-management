import type { BookingStatus as Status } from '../types';

const labels: Record<Status, string> = {
    Pending: 'Pendiente', Confirmed: 'Confirmada', Cancelled: 'Cancelada',
};

export function BookingStatus({ status }: { status: Status }) {
    return <span className={`status status-${status.toLowerCase()}`}>{labels[status]}</span>;
}
