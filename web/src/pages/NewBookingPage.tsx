import { useNavigate } from 'react-router-dom';
import { BookingForm } from '../features/bookings/components/BookingForm';
import { useCreateBooking } from '../features/bookings/queries';

export function NewBookingPage() {
    const navigate = useNavigate();
    const create = useCreateBooking();
    return (
        <>
            <header className="page-heading"><div><h1>Nueva reserva</h1><p className="muted">Elige un recurso y un horario para tu cliente.</p></div></header>
            <BookingForm onSubmit={async input => {
                const booking = await create.mutateAsync(input);
                navigate(`/bookings/${booking.id}`);
            }} />
        </>
    );
}
