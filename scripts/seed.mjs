import { randomUUID } from 'node:crypto';

const apiBaseUrl = (process.env.API_BASE_URL ?? 'http://localhost:5080/api').replace(/\/$/, '');
const correlationId = `seed-${randomUUID()}`;
const resourceId = `Sala Demo ${randomUUID().slice(0, 8)}`;
const start = new Date();
start.setUTCDate(start.getUTCDate() + 1);
start.setUTCHours(10, 0, 0, 0);

async function post(path, body) {
    const response = await fetch(apiBaseUrl + path, {
        method: 'POST',
        headers: {
            'Content-Type': 'application/json',
            'X-Correlation-Id': correlationId,
        },
        body: body === undefined ? undefined : JSON.stringify(body),
    });
    const result = await response.json();
    if (!response.ok) {
        throw new Error(`POST ${path}: HTTP ${response.status} ${JSON.stringify(result)}`);
    }
    return result;
}

try {
    const bookings = [];
    for (const [name, from, to] of [
        ['Resource confirmada', 0, 60],
        ['Resource solapada', 30, 90],
        ['Resource adyacente', 60, 120],
    ]) {
        bookings.push(await post('/bookings', {
            resourceId,
            customer: { name, email: 'resource@example.com' },
            start: new Date(start.getTime() + from * 60_000).toISOString(),
            end: new Date(start.getTime() + to * 60_000).toISOString(),
        }));
    }
    bookings[0] = await post(`/bookings/${bookings[0].id}/confirm`);
    console.log(JSON.stringify({ resourceId, correlationId, bookings }, null, 2));
} catch (error) {
    console.error(error instanceof Error ? error.message : String(error));
    process.exitCode = 1;
}
