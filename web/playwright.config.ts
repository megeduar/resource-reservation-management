import { defineConfig, devices } from '@playwright/test';

function required(name: string): string {
    const value = process.env[name];
    if (!value) throw new Error(`Falta ${name}. Ejecuta npm run test:e2e.`);
    return value;
}

const apiUrl = required('E2E_API_URL');
const workerUrl = required('E2E_WORKER_URL');
const webUrl = required('E2E_WEB_URL');

export default defineConfig({
    testDir: './e2e',
    fullyParallel: false,
    workers: 1,
    forbidOnly: Boolean(process.env.CI),
    retries: process.env.CI ? 1 : 0,
    reporter: [['list'], ['html', { open: 'never' }]],
    use: {
        baseURL: webUrl,
        timezoneId: 'UTC',
        trace: 'retain-on-failure',
        screenshot: 'only-on-failure',
    },
    projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
    webServer: [
        {
            command: 'dotnet run --project ../src/Bookings.Api --configuration Release --no-launch-profile',
            url: `${apiUrl}/health`,
            env: {
                ASPNETCORE_ENVIRONMENT: 'Development',
                DOTNET_ENVIRONMENT: 'Development',
                ASPNETCORE_URLS: apiUrl,
                ConnectionStrings__Bookings: required('E2E_CONNECTION_STRING'),
                RabbitMq__ConnectionString: required('E2E_RABBITMQ_URL'),
                Cors__AllowedOrigins__0: webUrl,
                'Logging__LogLevel__Microsoft.EntityFrameworkCore': 'Warning',
            },
            reuseExistingServer: false,
            timeout: 90_000,
            gracefulShutdown: { signal: 'SIGTERM', timeout: 5_000 },
        },
        {
            command: 'dotnet run --project ../src/Bookings.Notifications.Worker --configuration Release --no-launch-profile',
            url: `${workerUrl}/health`,
            env: {
                ASPNETCORE_URLS: workerUrl,
                ConnectionStrings__Notifications: required('E2E_CONNECTION_STRING'),
                RabbitMq__ConnectionString: required('E2E_RABBITMQ_URL'),
                Cors__AllowedOrigins__0: webUrl,
                'Logging__LogLevel__Microsoft.EntityFrameworkCore': 'Warning',
            },
            reuseExistingServer: false,
            timeout: 90_000,
            gracefulShutdown: { signal: 'SIGTERM', timeout: 5_000 },
        },
        {
            command: `npm run preview -- --host 127.0.0.1 --port ${new URL(webUrl).port} --strictPort --outDir dist-e2e`,
            url: webUrl,
            reuseExistingServer: false,
            timeout: 30_000,
            gracefulShutdown: { signal: 'SIGTERM', timeout: 5_000 },
        },
    ],
});
