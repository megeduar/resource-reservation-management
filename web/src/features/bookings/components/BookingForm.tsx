import { useState } from 'react';
import { useForm } from 'react-hook-form';
import type { FieldPath } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { Link } from 'react-router-dom';
import { InputField } from '../../../components/InputField';
import { ErrorNotice } from '../../../components/ErrorNotice';
import { ApiError } from '../../../lib/api-error';
import { bookingFormSchema, toCreateBookingInput } from '../booking-schema';
import type { BookingFormValues } from '../booking-schema';
import type { CreateBookingInput } from '../types';

interface BookingFormProps {
    onSubmit: (input: CreateBookingInput) => Promise<unknown>;
}

const fields: FieldPath<BookingFormValues>[] = ['resourceId', 'customer.name', 'customer.email', 'start', 'end'];

export function BookingForm({ onSubmit }: BookingFormProps) {
    const [serverError, setServerError] = useState<unknown>(null);
    const { register, handleSubmit, setError, formState: { errors, isSubmitting } } = useForm<BookingFormValues>({
        resolver: zodResolver(bookingFormSchema),
        defaultValues: { resourceId: '', customer: { name: '', email: '' }, start: '', end: '' },
    });

    const submit = handleSubmit(async values => {
        setServerError(null);
        try {
            await onSubmit(toCreateBookingInput(values));
        } catch (error) {
            setServerError(error);
            if (error instanceof ApiError) {
                for (const field of fields) {
                    const messages = error.problem.errors?.[field];
                    if (messages?.length) setError(field, { type: 'server', message: messages.join(' ') });
                }
            }
        }
    });

    return (
        <form className="panel booking-form" onSubmit={submit} noValidate aria-label="Nueva reserva">
            {serverError !== null && <ErrorNotice error={serverError} includeFieldErrors={false} />}
            <fieldset disabled={isSubmitting}>
                <legend>Recurso y cliente</legend>
                <InputField id="resourceId" label="Recurso" required {...register('resourceId')}
                    error={errors.resourceId?.message} placeholder="Por ejemplo, Sala A" />
                <div className="form-grid">
                    <InputField id="customerName" label="Nombre del cliente" autoComplete="name" required
                        {...register('customer.name')} error={errors.customer?.name?.message} />
                    <InputField id="customerEmail" label="Email del cliente" type="email" autoComplete="email" required
                        {...register('customer.email')} error={errors.customer?.email?.message} />
                </div>
                <h2>Horario</h2>
                <p className="muted">Introduce las fechas en tu hora local. La reserva se creará como pendiente.</p>
                <div className="form-grid">
                    <InputField id="start" label="Inicio" type="datetime-local" required {...register('start')}
                        error={errors.start?.message} />
                    <InputField id="end" label="Fin" type="datetime-local" required {...register('end')}
                        error={errors.end?.message} />
                </div>
            </fieldset>
            <div className="button-group">
                <button className="button" type="submit" disabled={isSubmitting}>
                    {isSubmitting ? 'Guardando…' : 'Crear reserva'}
                </button>
                <Link className="button secondary" to="/bookings">Volver al listado</Link>
            </div>
        </form>
    );
}
