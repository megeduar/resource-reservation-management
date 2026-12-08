import { spawn, execFileSync } from 'node:child_process';
import { randomUUID } from 'node:crypto';
import { mkdirSync, writeFileSync } from 'node:fs';
import { createServer } from 'node:net';
import { fileURLToPath } from 'node:url';

const root = fileURLToPath(new URL('../', import.meta.url));
const web = fileURLToPath(new URL('../web/', import.meta.url));
const project = `bookings-e2e-${randomUUID().slice(0, 8)}`;
const compose = ['compose', '-p', project, '-f', 'docker-compose.e2e.yml'];
let activeChild;
let interrupted = false;

for (const signal of ['SIGINT', 'SIGTERM']) {
    process.on(signal, () => {
        interrupted = true;
        activeChild?.kill(signal);
    });
}

function run(command, args, options = {}) {
    if (interrupted) return Promise.reject(new Error('E2E interrumpido.'));
    return new Promise((resolve, reject) => {
        activeChild = spawn(command, args, { cwd: root, stdio: 'inherit', ...options });
        activeChild.once('error', reject);
        activeChild.once('exit', (code, signal) => {
            activeChild = undefined;
            if (code === 0) resolve();
            else reject(new Error(`${command} terminó con ${signal ?? code}.`));
        });
    });
}

function freePort() {
    return new Promise((resolve, reject) => {
        const server = createServer();
        server.once('error', reject);
        server.listen(0, '127.0.0.1', () => {
            const { port } = server.address();
            server.close(error => error ? reject(error) : resolve(port));
        });
    });
}

function servicePort(service, port) {
    return execFileSync('docker', [...compose, 'port', service, String(port)], {
        cwd: root, encoding: 'utf8',
    }).trim().split(':').at(-1);
}

try {
    await run('docker', [...compose, 'up', '-d', '--wait']);
    const apiPort = await freePort();
    let webPort = await freePort();
    while (webPort === apiPort) webPort = await freePort();
    let realtimePort = await freePort();
    while (realtimePort === apiPort || realtimePort === webPort) realtimePort = await freePort();
    const apiUrl = `http://127.0.0.1:${apiPort}`;
    const env = {
        ...process.env,
        E2E_API_URL: apiUrl,
        E2E_REALTIME_URL: `http://127.0.0.1:${realtimePort}`,
        E2E_WEB_URL: `http://127.0.0.1:${webPort}`,
        E2E_CONNECTION_STRING: `Host=127.0.0.1;Port=${servicePort('postgres', 5432)};Database=bookings_e2e;Username=bookings;Password=bookings`,
        E2E_RABBITMQ_URL: `amqp://guest:guest@127.0.0.1:${servicePort('rabbitmq', 5672)}/`,
        VITE_API_BASE_URL: `${apiUrl}/api`,
        VITE_REALTIME_HUB_URL: `http://127.0.0.1:${realtimePort}/hubs/bookings`,
    };
    await run('npm', ['run', 'build', '--', '--outDir', 'dist-e2e'], { cwd: web, env });
    await run(process.execPath, [
        'node_modules/@playwright/test/cli.js', 'test', ...process.argv.slice(2),
    ], { cwd: web, env });
} catch (error) {
    console.error(error.message);
    process.exitCode = 1;
} finally {
    try {
        mkdirSync(new URL('../artifacts/e2e/', import.meta.url), { recursive: true });
        writeFileSync(new URL('../artifacts/e2e/services.log', import.meta.url),
            execFileSync('docker', [...compose, 'logs', '--no-color'], { cwd: root }));
    } catch (error) {
        console.error('No se pudieron guardar los logs:', error.message);
    }
    try {
        // Solo elimina los recursos de esta ejecución, incluidos los volúmenes anónimos.
        const cleanup = spawn('docker', [...compose, 'down', '--volumes', '--remove-orphans'], {
            cwd: root, stdio: 'inherit',
        });
        await new Promise((resolve, reject) => {
            cleanup.once('error', reject);
            cleanup.once('exit', code => code === 0 ? resolve() : reject(new Error(`Cleanup: ${code}`)));
        });
    } catch (error) {
        console.error(error.message);
        process.exitCode = 1;
    }
}
