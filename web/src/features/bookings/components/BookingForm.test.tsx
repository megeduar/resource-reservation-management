import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import { ApiError } from '../../../lib/api-error';
import { toLocalDateTime } from '../../../lib/date-time';
import { BookingForm } from './BookingForm';

function fillForm(start: string, end: string) {
    fireEvent.change(screen.getByLabelText('Recurso'), { target: { value: '  Room-A  ' } });
    fireEvent.change(screen.getByLabelText('Nombre del cliente'), { target: { value: 'Ada' } });
    fireEvent.change(screen.getByLabelText('Email del cliente'), { target: { value: 'ada@example.com' } });
    fireEvent.change(screen.getByLabelText('Inicio'), { target: { value: start } });
    fireEvent.change(screen.getByLabelText('Fin'), { target: { value: end } });
}

function futureDates() {
    const start = new Date(Date.now() + 86_400_000);
    start.setSeconds(0, 0);
    return [toLocalDateTime(start.toISOString()), toLocalDateTime(new Date(start.getTime() + 3_600_000).toISOString())] as const;
}

describe('BookingForm', () => {
    it('valida campos requeridos antes de enviar', async () => {
        const onSubmit = vi.fn();
        render(<MemoryRouter><BookingForm onSubmit={onSubmit} /></MemoryRouter>);
        await userEvent.click(screen.getByRole('button', { name: 'Crear reserva' }));
        expect(await screen.findByText('Indica el recurso.')).toBeVisible();
        expect(screen.getByLabelText('Recurso')).toHaveAttribute('aria-invalid', 'true');
        expect(onSubmit).not.toHaveBeenCalled();
    });

    it('rechaza inicio en el pasado, fin anterior y email inválido', async () => {
        const onSubmit = vi.fn();
        render(<MemoryRouter><BookingForm onSubmit={onSubmit} /></MemoryRouter>);
        fillForm('2000-01-02T10:00', '2000-01-01T10:00');
        fireEvent.change(screen.getByLabelText('Email del cliente'), { target: { value: 'invalid' } });
        await userEvent.click(screen.getByRole('button', { name: 'Crear reserva' }));
        expect(await screen.findByText('El inicio debe estar en el futuro.')).toBeVisible();
        expect(screen.getByText('El fin debe ser posterior al inicio.')).toBeVisible();
        expect(screen.getByText('Introduce un email válido.')).toBeVisible();
        expect(onSubmit).not.toHaveBeenCalled();
    });

    it('normaliza el recurso y convierte fechas locales a ISO UTC al enviar', async () => {
        const onSubmit = vi.fn().mockResolvedValue(undefined);
        render(<MemoryRouter><BookingForm onSubmit={onSubmit} /></MemoryRouter>);
        const [start, end] = futureDates();
        fillForm(start, end);
        await userEvent.click(screen.getByRole('button', { name: 'Crear reserva' }));
        await waitFor(() => expect(onSubmit).toHaveBeenCalledWith({
            resourceId: 'Room-A', customer: { name: 'Ada', email: 'ada@example.com' },
            start: new Date(start).toISOString(), end: new Date(end).toISOString(),
        }));
    });

    it('muestra errores del servidor junto al campo y permite corregir y reenviar', async () => {
        const onSubmit = vi.fn().mockRejectedValueOnce(new ApiError(400, {
            code: 'validation.failed', errors: { 'customer.email': ['Email rechazado por el servidor.'] },
        })).mockResolvedValue(undefined);
        render(<MemoryRouter><BookingForm onSubmit={onSubmit} /></MemoryRouter>);
        const [start, end] = futureDates();
        fillForm(start, end);
        await userEvent.click(screen.getByRole('button', { name: 'Crear reserva' }));
        expect(await screen.findByText('Email rechazado por el servidor.')).toBeVisible();
        expect(screen.getByLabelText('Email del cliente')).toHaveAttribute('aria-invalid', 'true');
        fireEvent.change(screen.getByLabelText('Email del cliente'), { target: { value: 'grace@example.com' } });
        await userEvent.click(screen.getByRole('button', { name: 'Crear reserva' }));
        await waitFor(() => expect(onSubmit).toHaveBeenCalledTimes(2));
        expect(screen.queryByText('Email rechazado por el servidor.')).not.toBeInTheDocument();
    });
});
