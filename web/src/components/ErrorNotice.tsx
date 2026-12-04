import { ApiError, errorMessage } from '../lib/api-error';

interface ErrorNoticeProps {
    error: unknown;
    onRetry?: () => void;
    includeFieldErrors?: boolean;
}

export function ErrorNotice({ error, onRetry, includeFieldErrors = true }: ErrorNoticeProps) {
    const fields = error instanceof ApiError && includeFieldErrors ? error.problem.errors : undefined;
    return (
        <div role="alert" className="error-notice">
            <p>{errorMessage(error)}</p>
            {fields && <ul>{Object.entries(fields).map(([field, messages]) =>
                <li key={field}>{field}: {messages.join(' ')}</li>,
            )}</ul>}
            {onRetry && <button type="button" className="button secondary" onClick={onRetry}>Reintentar</button>}
        </div>
    );
}
