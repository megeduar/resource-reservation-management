import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { render } from '@testing-library/react';
import { createMemoryRouter, RouterProvider } from 'react-router-dom';
import { afterEach } from 'vitest';
import { routes } from '../app/router';

const active: { client: QueryClient; router: ReturnType<typeof createMemoryRouter> }[] = [];

afterEach(() => {
    for (const { client, router } of active) {
        client.clear();
        router.dispose();
    }
    active.length = 0;
});

export function renderRoute(path: string) {
    const client = new QueryClient({ defaultOptions: { queries: { retry: false, gcTime: 0 }, mutations: { retry: false } } });
    const router = createMemoryRouter(routes, { initialEntries: [path] });
    active.push({ client, router });
    return { client, router, ...render(<QueryClientProvider client={client}><RouterProvider router={router} /></QueryClientProvider>) };
}
