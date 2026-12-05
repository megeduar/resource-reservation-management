export const config = {
    apiBaseUrl: import.meta.env.VITE_API_BASE_URL ?? 'http://localhost:5080/api',
    notificationsHubUrl: import.meta.env.VITE_NOTIFICATIONS_HUB_URL ?? 'http://localhost:5081/hubs/bookings',
};
