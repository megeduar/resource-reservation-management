import { z } from 'zod';

const problemSchema = z.object({
    status: z.number().optional(),
    code: z.string().optional(),
    detail: z.string().optional(),
    correlationId: z.string().optional(),
    errors: z.record(z.string(), z.array(z.string())).optional(),
});

export type ProblemDetails = z.infer<typeof problemSchema>;

export class ApiError extends Error {
    constructor(public readonly status: number, public readonly problem: ProblemDetails) {
        super(problem.detail ?? problem.code ?? 'Request failed');
        this.name = 'ApiError';
    }
}

export function parseApiError(status: number, body: unknown): ApiError {
    const parsed = problemSchema.safeParse(body);
    return new ApiError(status, parsed.success ? parsed.data : {});
}

const messages: Record<string, string> = {
    'validation.failed': 'Revisa los campos indicados.',
    'booking.overlap': 'El recurso ya tiene una reserva confirmada en ese horario.',
    'booking.invalid_transition': 'Esta acción no está permitida en el estado actual de la reserva.',
    'booking.not_found': 'No encontramos esta reserva.',
    'http.not_found': 'No encontramos el recurso solicitado.',
    'booking.start_in_past': 'El inicio de la reserva debe estar en el futuro.',
    'booking.invalid_range': 'El fin debe ser posterior al inicio.',
    'booking.concurrent_update': 'La reserva ha cambiado. Actualiza el detalle antes de continuar.',
    'network.unavailable': 'No podemos conectar con el servidor. Comprueba la conexión e inténtalo de nuevo.',
};

export function errorMessage(error: unknown): string {
    if (error instanceof ApiError) {
        return messages[error.problem.code ?? '']
            ?? (error.status >= 500 ? 'El servidor no pudo completar la operación. Inténtalo de nuevo.' : error.problem.detail)
            ?? 'No se pudo completar la operación.';
    }
    return 'Ha ocurrido un error inesperado. Inténtalo de nuevo.';
}
