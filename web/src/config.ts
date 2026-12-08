export const config = {
    apiBaseUrl: import.meta.env.VITE_API_BASE_URL ?? 'http://localhost:5080/api',
    realtimeHubUrl: import.meta.env.VITE_REALTIME_HUB_URL ?? 'http://localhost:5081/hubs/bookings',
};
