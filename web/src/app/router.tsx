import { Navigate, createBrowserRouter } from 'react-router-dom';
import type { RouteObject } from 'react-router-dom';
import { Layout } from './Layout';
import { BookingsPage } from '../pages/BookingsPage';
import { BookingDetailsPage } from '../pages/BookingDetailsPage';
import { NewBookingPage } from '../pages/NewBookingPage';
import { NotFoundPage } from '../pages/NotFoundPage';

export const routes: RouteObject[] = [{
    element: <Layout />,
    children: [
        { path: '/', element: <Navigate to="/bookings" replace /> },
        { path: '/bookings', element: <BookingsPage /> },
        { path: '/bookings/new', element: <NewBookingPage /> },
        { path: '/bookings/:id', element: <BookingDetailsPage /> },
        { path: '*', element: <NotFoundPage /> },
    ],
}];

export function createAppRouter() {
    return createBrowserRouter(routes);
}
