import { config } from '../config';
import { ApiError, parseApiError } from './api-error';

export async function request<T>(path: string, options: RequestInit = {}): Promise<T> {
    const headers = new Headers(options.headers);
    headers.set('Accept', 'application/json');
    headers.set('X-Correlation-Id', crypto.randomUUID());
    if (options.body !== undefined) headers.set('Content-Type', 'application/json');

    let response: Response;
    try {
        response = await fetch(config.apiBaseUrl.replace(/\/$/, '') + path, { ...options, headers });
    } catch (error) {
        if (error instanceof Error && error.name === 'AbortError') throw error;
        throw new ApiError(0, { code: 'network.unavailable' });
    }

    const body: unknown = await response.json().catch(() => undefined);
    if (!response.ok) throw parseApiError(response.status, body);
    if (body === undefined) throw new ApiError(502, { code: 'http.invalid_response' });
    return body as T;
}
