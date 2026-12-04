import { useState } from 'react';
import { ErrorNotice } from '../../../components/ErrorNotice';
import { useCancelBooking, useConfirmBooking } from '../queries';
import type { Booking } from '../types';

export function BookingActions({ booking }: { booking: Booking }) {
    const confirm = useConfirmBooking(booking.id);
    const cancel = useCancelBooking(booking.id);
    const [showCancellation, setShowCancellation] = useState(false);
    const [reason, setReason] = useState('');
    const busy = confirm.isPending || cancel.isPending;
    const error = confirm.error ?? cancel.error;
    const canConfirm = booking.status === 'Pending';
    const canCancel = booking.status === 'Pending' || booking.status === 'Confirmed';

    function clearErrors() {
        confirm.reset();
        cancel.reset();
    }

    return (
        <section className="panel" aria-label="Acciones de la reserva">
            <h2>Acciones</h2>
            {error && <ErrorNotice error={error} />}
            {!canCancel && <p className="muted">Esta reserva está cancelada y no admite más cambios.</p>}
            <div className="button-group">
                {canConfirm && <button className="button" type="button" disabled={busy}
                    onClick={() => { clearErrors(); confirm.mutate(); }}>
                    {confirm.isPending ? 'Confirmando…' : 'Confirmar reserva'}
                </button>}
                {canCancel && !showCancellation && <button className="button secondary" type="button" disabled={busy}
                    onClick={() => { clearErrors(); setShowCancellation(true); }}>Cancelar reserva</button>}
            </div>
            {canCancel && showCancellation && (
                <form className="cancel-form" aria-label="Cancelar reserva" onSubmit={event => {
                    event.preventDefault();
                    clearErrors();
                    cancel.mutate({ reason: reason.trim() || null }, { onSuccess: () => {
                        setShowCancellation(false);
                        setReason('');
                    } });
                }}>
                    <div className="field">
                        <label htmlFor="cancellationReason">Motivo (opcional)</label>
                        <textarea id="cancellationReason" value={reason} onChange={event => setReason(event.target.value)} disabled={busy} />
                    </div>
                    <div className="button-group">
                        <button className="button danger" type="submit" disabled={busy}>
                            {cancel.isPending ? 'Cancelando…' : 'Confirmar cancelación'}
                        </button>
                        <button className="button secondary" type="button" disabled={busy}
                            onClick={() => setShowCancellation(false)}>Volver</button>
                    </div>
                </form>
            )}
        </section>
    );
}
