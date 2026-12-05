import { QueryClientProvider } from '@tanstack/react-query';
import { RouterProvider } from 'react-router-dom';
import { useEffect } from 'react';
import { subscribeToBookingUpdates } from '../features/bookings/realtime';
import { createQueryClient } from './query-client';
import { createAppRouter } from './router';

const queryClient = createQueryClient();
const router = createAppRouter();

export function AppProviders() {
    useEffect(() => subscribeToBookingUpdates(queryClient), []);
    return <QueryClientProvider client={queryClient}><RouterProvider router={router} /></QueryClientProvider>;
}
