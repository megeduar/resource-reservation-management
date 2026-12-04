import { z } from 'zod';
import { isLocalDateTime, toUtcDateTime } from '../../lib/date-time';

const localDateTime = z.string().refine(isLocalDateTime, 'Introduce una fecha y una hora válidas.');

export const bookingFormSchema = z.object({
    resourceId: z.string().trim().min(1, 'Indica el recurso.'),
    customer: z.object({
        name: z.string().trim().min(1, 'Indica el nombre.').max(100, 'El nombre admite hasta 100 caracteres.'),
        email: z.string().trim().email('Introduce un email válido.'),
    }),
    start: localDateTime,
    end: localDateTime,
}).superRefine((value, context) => {
    if (isLocalDateTime(value.start) && new Date(value.start).getTime() <= Date.now()) {
        context.addIssue({ code: 'custom', path: ['start'], message: 'El inicio debe estar en el futuro.' });
    }
    if (isLocalDateTime(value.start) && isLocalDateTime(value.end)
        && new Date(value.end) <= new Date(value.start)) {
        context.addIssue({ code: 'custom', path: ['end'], message: 'El fin debe ser posterior al inicio.' });
    }
});

export type BookingFormValues = z.infer<typeof bookingFormSchema>;

export function toCreateBookingInput(values: BookingFormValues) {
    return { ...values, start: toUtcDateTime(values.start), end: toUtcDateTime(values.end) };
}
