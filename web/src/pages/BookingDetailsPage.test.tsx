import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { booking, jsonResponse } from '../test/bookings';
import { renderRoute } from '../test/render-route';

describe('BookingDetailsPage', () => {
    it('un solape muestra un error comprensible y mantiene Pending', async () => {
        const fetchMock = vi.fn().mockResolvedValueOnce(jsonResponse(booking))
            .mockResolvedValueOnce(jsonResponse({ code: 'booking.overlap', status: 409 }, 409));
        vi.stubGlobal('fetch', fetchMock);
        renderRoute('/bookings/' + booking.id);
        expect(await screen.findByText('Pendiente')).toBeVisible();
        await userEvent.click(screen.getByRole('button', { name: 'Confirmar reserva' }));
        expect(await screen.findByRole('alert')).toHaveTextContent('El recurso ya tiene una reserva confirmada');
        expect(screen.getByText('Pendiente')).toBeVisible();
        expect(screen.queryByText('Confirmada', { selector: 'span' })).not.toBeInTheDocument();
        expect(fetchMock).toHaveBeenCalledTimes(2);
    });

    it('actualiza el detalle y las acciones tras confirmar y cancelar con motivo', async () => {
        const confirmed = { ...booking, status: 'Confirmed', confirmedAt: '2035-01-02T10:00:00Z' };
        const cancelled = { ...confirmed, status: 'Cancelled', cancelledAt: '2035-01-02T11:00:00Z', cancellationReason: 'Cambio de planes' };
        const fetchMock = vi.fn().mockResolvedValueOnce(jsonResponse(booking))
            .mockResolvedValueOnce(jsonResponse(confirmed)).mockResolvedValueOnce(jsonResponse(cancelled));
        vi.stubGlobal('fetch', fetchMock);
        renderRoute('/bookings/' + booking.id);
        await screen.findByText('Pendiente');
        await userEvent.click(screen.getByRole('button', { name: 'Confirmar reserva' }));
        expect(await screen.findByText('Confirmada', { selector: 'span' })).toBeVisible();
        expect(screen.queryByRole('button', { name: 'Confirmar reserva' })).not.toBeInTheDocument();
        await userEvent.click(screen.getByRole('button', { name: 'Cancelar reserva' }));
        await userEvent.type(screen.getByLabelText('Motivo (opcional)'), 'Cambio de planes');
        await userEvent.click(screen.getByRole('button', { name: 'Confirmar cancelación' }));
        expect(await screen.findByText('Cancelada', { selector: 'span' })).toBeVisible();
        expect(screen.getByText('Cambio de planes')).toBeVisible();
        expect(screen.queryByRole('button', { name: 'Cancelar reserva' })).not.toBeInTheDocument();
        const [, options] = fetchMock.mock.calls[2] as [string, RequestInit];
        expect(JSON.parse(String(options.body))).toEqual({ reason: 'Cambio de planes' });
    });

    it('muestra errores de carga y permite reintentar', async () => {
        const fetchMock = vi.fn().mockRejectedValueOnce(new TypeError('Network unavailable'))
            .mockResolvedValueOnce(jsonResponse(booking));
        vi.stubGlobal('fetch', fetchMock);
        renderRoute('/bookings/' + booking.id);
        expect(await screen.findByRole('alert')).toHaveTextContent('No podemos conectar');
        await userEvent.click(screen.getByRole('button', { name: 'Reintentar' }));
        await waitFor(() => expect(screen.getByText('Pendiente')).toBeVisible());
        expect(screen.queryByRole('alert')).not.toBeInTheDocument();
    });

    it('limpia el error de una transición fallida al actualizar a un estado diferente', async () => {
        const confirmed = { ...booking, status: 'Confirmed', confirmedAt: '2035-01-02T10:00:00Z' };
        const fetchMock = vi.fn().mockResolvedValueOnce(jsonResponse(booking))
            .mockResolvedValueOnce(jsonResponse({ code: 'booking.invalid_transition', status: 422 }, 422))
            .mockResolvedValueOnce(jsonResponse(confirmed));
        vi.stubGlobal('fetch', fetchMock);
        renderRoute('/bookings/' + booking.id);
        await screen.findByText('Pendiente');
        await userEvent.click(screen.getByRole('button', { name: 'Confirmar reserva' }));
        expect(await screen.findByRole('alert')).toHaveTextContent('Esta acción no está permitida');
        await userEvent.click(screen.getByRole('button', { name: 'Actualizar' }));
        expect(await screen.findByText('Confirmada', { selector: 'span' })).toBeVisible();
        expect(screen.queryByRole('alert')).not.toBeInTheDocument();
    });

});
