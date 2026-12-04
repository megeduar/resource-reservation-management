import { forwardRef } from 'react';
import type { InputHTMLAttributes } from 'react';

interface InputFieldProps extends InputHTMLAttributes<HTMLInputElement> {
    id: string;
    label: string;
    error?: string;
}

export const InputField = forwardRef<HTMLInputElement, InputFieldProps>(
    function InputField({ id, label, error, ...props }, ref) {
        return (
            <div className="field">
                <label htmlFor={id}>{label}</label>
                <input {...props} id={id} ref={ref} aria-invalid={Boolean(error)}
                    aria-describedby={error ? `${id}-error` : undefined} />
                {error && <p id={`${id}-error`} className="field-error">{error}</p>}
            </div>
        );
    },
);
