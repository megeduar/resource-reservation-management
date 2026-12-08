import { randomUUID } from 'node:crypto';
import { expect, test } from '@playwright/test';
import type { Page } from '@playwright/test';

test('Crear y confirmar una reserva; rechazar un solape y conservarlo pendiente', async ({ page }) => {
    const resource = `E2E Sala ${randomUUID()}`;
    const start = new Date();
    start.setUTCDate(start.getUTCDate() + 2);
    start.setUTCHours(10, 0, 0, 0);
    const dateTime = (minutes: number) => new Date(start.getTime() + minutes * 60_000).toISOString().slice(0, 16);

    async function createBooking(customer: string, from: number, to: number) {
        await page.getByRole('navigation', { name: 'Navegación principal' })
            .getByRole('link', { name: 'Crear reserva', exact: true }).click();
        const form = page.getByRole('form', { name: 'Nueva reserva' });
        await form.getByLabel('Recurso', { exact: true }).fill(resource);
        await form.getByLabel('Nombre del cliente').fill(customer);
        await form.getByLabel('Email del cliente').fill('e2e@example.com');
        await form.getByLabel('Inicio', { exact: true }).fill(dateTime(from));
        await form.getByLabel('Fin', { exact: true }).fill(dateTime(to));
        const response = page.waitForResponse(response =>
            response.request().method() === 'POST' && new URL(response.url()).pathname === '/api/bookings');
        await form.getByRole('button', { name: 'Crear reserva', exact: true }).click();
        expect((await response).status()).toBe(201);
        await expect(page.getByRole('heading', { name: 'Detalle de la reserva', exact: true })).toBeVisible();
        await expect(status(page)).toHaveText('Pendiente');
        return new URL(page.url()).pathname;
    }

    async function filterList() {
        await page.getByRole('link', { name: '← Volver a reservas' }).click();
        const filters = page.getByRole('form', { name: 'Filtrar reservas' });
        await filters.getByLabel('Recurso', { exact: true }).fill(resource);
        await filters.getByRole('button', { name: 'Aplicar filtros' }).click();
        await expect(page).toHaveURL(url => url.searchParams.get('resourceId') === resource);
    }

    await page.goto('/bookings');
    const first = await createBooking('Cliente A E2E', 0, 60);
    const confirmed = page.waitForResponse(response =>
        response.request().method() === 'POST' && new URL(response.url()).pathname === `/api${first}/confirm`);
    await page.getByRole('button', { name: 'Confirmar reserva', exact: true }).click();
    expect((await confirmed).status()).toBe(200);
    await expect(status(page)).toHaveText('Confirmada');
    await filterList();
    await expect(page.getByRole('row').filter({ hasText: 'Cliente A E2E' })).toContainText('Confirmada');

    const second = await createBooking('Cliente B E2E', 30, 90);
    const overlap = page.waitForResponse(response =>
        response.request().method() === 'POST' && new URL(response.url()).pathname === `/api${second}/confirm`);
    await page.getByRole('button', { name: 'Confirmar reserva', exact: true }).click();
    const rejected = await overlap;
    expect(rejected.status()).toBe(409);
    expect(await rejected.json()).toMatchObject({ code: 'booking.overlap' });
    await expect(page.getByRole('alert')).toContainText('El recurso ya tiene una reserva confirmada en ese horario.');
    await expect(status(page)).toHaveText('Pendiente');
    await page.reload();
    await expect(status(page)).toHaveText('Pendiente');

    await filterList();
    await expect(page.getByRole('row').filter({ hasText: 'Cliente A E2E' })).toContainText('Confirmada');
    await expect(page.getByRole('row').filter({ hasText: 'Cliente B E2E' })).toContainText('Pendiente');
});

function status(page: Page) {
    return page.getByRole('region', { name: 'Datos de la reserva' }).locator('.status');
}

test('Realtime actualiza listado y detalle con el worker apagado y sondeo de recuperación de 120 segundos', async ({ context, request }) => {
    const api = `${process.env.E2E_API_URL}/api/bookings`;
    const resource = `Realtime ${randomUUID()}`;
    const start = new Date(Date.now() + 2 * 24 * 60 * 60_000);
    const createdResponse = await request.post(api, { data: {
        resourceId: resource,
        customer: { name: 'Cliente tiempo real', email: 'realtime@example.com' },
        start: start.toISOString(),
        end: new Date(start.getTime() + 60 * 60_000).toISOString(),
    } });
    expect(createdResponse.status()).toBe(201);
    const booking = await createdResponse.json() as { id: string };
    const list = await context.newPage();
    const detail = await context.newPage();

    async function openConnected(page: Page, path: string) {
        const ready = page.waitForEvent('websocket', { predicate: socket => socket.url().startsWith(
            `${process.env.E2E_REALTIME_URL!.replace('http:', 'ws:')}/hubs/bookings`) })
            .then(socket => socket.waitForEvent('framereceived', {
                predicate: frame => String(frame.payload).includes('{}\u001e'),
            }));
        await page.goto(path);
        await ready;
    }

    const listPath = `/bookings?resourceId=${encodeURIComponent(resource)}&sort=-start&page=1&pageSize=20`;
    await Promise.all([
        openConnected(list, listPath),
        openConnected(detail, `/bookings/${booking.id}`),
    ]);
    const row = list.getByRole('row').filter({ hasText: 'Cliente tiempo real' });
    await expect(row).toContainText('Pendiente');
    await expect(status(detail)).toHaveText('Pendiente');

    // Peticiones desde otra sesión HTTP: ninguna página observadora ejecuta la mutación.
    expect((await request.post(`${api}/${booking.id}/confirm`)).status()).toBe(200);
    await expect(row).toContainText('Confirmada');
    await expect(status(detail)).toHaveText('Confirmada');
    await expect(detail.getByRole('button', { name: 'Confirmar reserva', exact: true })).toHaveCount(0);

    expect((await request.post(`${api}/${booking.id}/cancel`, { data: { reason: 'Cambio desde otra sesión' } })).status()).toBe(200);
    await expect(row).toContainText('Cancelada');
    await expect(status(detail)).toHaveText('Cancelada');
    await expect(detail.getByText('Cambio desde otra sesión')).toBeVisible();
    await expect(detail.getByRole('button', { name: 'Cancelar reserva', exact: true })).toHaveCount(0);
    expect(new URL(list.url()).search).toBe(new URL(listPath, list.url()).search);
});
