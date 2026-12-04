import { act, fireEvent, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { booking, jsonResponse } from '../test/bookings';
import { renderRoute } from '../test/render-route';

describe('BookingsPage', () => {
    it('restaura filtros de la URL y conserva su historial al paginar y aplicar cambios', async () => {
        const requested: URL[] = [];
        vi.stubGlobal('fetch', vi.fn(async (input: string) => {
            const url = new URL(input);
            requested.push(url);
            const resource = url.searchParams.get('resourceId') ?? 'Room-A';
            const page = Number(url.searchParams.get('page'));
            return jsonResponse({ items: [{ ...booking, resourceId: resource }], page, pageSize: 1, totalCount: 2 });
        }));
        const { router } = renderRoute('/bookings?resourceId=Room-A&page=2&pageSize=1&sort=-start&from=2035-01-01T10%3A00%3A00Z');
        expect(await screen.findByRole('link', { name: 'Room-A' })).toBeVisible();
        expect(screen.getByLabelText('Recurso')).toHaveValue('Room-A');
        expect(screen.getByLabelText('Orden')).toHaveValue('-start');
        expect(screen.getByText('2 reservas · Página 2 de 2')).toBeVisible();
        expect(requested[0]?.searchParams.get('from')).toBe('2035-01-01T10:00:00Z');
        await userEvent.click(screen.getByRole('button', { name: 'Anterior' }));
        await waitFor(() => expect(new URLSearchParams(router.state.location.search).get('page')).toBe('1'));
        fireEvent.change(screen.getByLabelText('Recurso'), { target: { value: 'Room-B' } });
        await userEvent.click(screen.getByRole('button', { name: 'Aplicar filtros' }));
        expect(await screen.findByRole('link', { name: 'Room-B' })).toBeVisible();
        const params = new URLSearchParams(router.state.location.search);
        expect(params.get('resourceId')).toBe('Room-B');
        expect(params.get('page')).toBe('1');
        expect(params.get('sort')).toBe('-start');
        await act(() => router.navigate(-1));
        await waitFor(() => expect(screen.getByLabelText('Recurso')).toHaveValue('Room-A'));
        expect(requested.some(url => url.searchParams.get('resourceId') === 'Room-B')).toBe(true);
    });

    it('muestra el estado vacío y carga el detalle al pulsar Enter en una fila', async () => {
        const fetchMock = vi.fn().mockResolvedValueOnce(jsonResponse({ items: [], page: 1, pageSize: 20, totalCount: 0 }))
            .mockResolvedValueOnce(jsonResponse({ items: [booking], page: 1, pageSize: 20, totalCount: 1 }))
            .mockResolvedValueOnce(jsonResponse(booking));
        vi.stubGlobal('fetch', fetchMock);
        const { router } = renderRoute('/bookings');
        expect(await screen.findByText('No hay reservas con estos filtros.')).toBeVisible();
        fireEvent.change(screen.getByLabelText('Recurso'), { target: { value: 'Borrador' } });
        await userEvent.click(screen.getByRole('button', { name: 'Limpiar' }));
        expect(screen.getByLabelText('Recurso')).toHaveValue('');
        fireEvent.change(screen.getByLabelText('Recurso'), { target: { value: 'Room-A' } });
        await userEvent.click(screen.getByRole('button', { name: 'Aplicar filtros' }));
        const row = await screen.findByRole('row', { name: /Room-A/ });
        row.focus();
        await userEvent.keyboard('{Enter}');
        expect(await screen.findByRole('heading', { name: 'Detalle de la reserva' })).toBeVisible();
        expect(router.state.location.pathname).toBe('/bookings/' + booking.id);
        expect(screen.getByRole('link', { name: /Volver a reservas/ }).getAttribute('href')).toContain('resourceId=Room-A');
    });
});
