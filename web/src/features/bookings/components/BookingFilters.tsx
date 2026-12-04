import { useState } from 'react';
import type { FormEvent } from 'react';
import { InputField } from '../../../components/InputField';
import { isLocalDateTime, toLocalDateTime, toUtcDateTime } from '../../../lib/date-time';
import { bookingSorts } from '../types';
import type { BookingListFilters, BookingSort } from '../types';

interface BookingFiltersProps {
    filters: BookingListFilters;
    onApply: (filters: Omit<BookingListFilters, 'page'>) => void;
    onClear: () => void;
}

export function BookingFilters({ filters, onApply, onClear }: BookingFiltersProps) {
    const [rangeError, setRangeError] = useState('');
    function submit(event: FormEvent<HTMLFormElement>) {
        event.preventDefault();
        const data = new FormData(event.currentTarget);
        const from = String(data.get('from') ?? '');
        const to = String(data.get('to') ?? '');
        if ((from && !isLocalDateTime(from)) || (to && !isLocalDateTime(to))) {
            setRangeError('Introduce fechas válidas para filtrar.');
            return;
        }
        if (from && to && new Date(from) >= new Date(to)) {
            setRangeError('Hasta debe ser posterior a Desde.');
            return;
        }
        setRangeError('');
        onApply({
            resourceId: String(data.get('resourceId') ?? '').trim(),
            from: from ? toUtcDateTime(from) : '',
            to: to ? toUtcDateTime(to) : '',
            sort: String(data.get('sort')) as BookingSort,
            pageSize: Number(data.get('pageSize')),
        });
    }

    return (
        <form className="panel filters" aria-label="Filtrar reservas" onSubmit={submit}>
            <InputField id="filterResource" label="Recurso" name="resourceId" defaultValue={filters.resourceId}
                placeholder="Buscar por nombre, p. ej. sala" />
            <InputField id="filterFrom" label="Desde" name="from" type="datetime-local"
                defaultValue={filters.from ? toLocalDateTime(filters.from) : ''} />
            <InputField id="filterTo" label="Hasta" name="to" type="datetime-local"
                defaultValue={filters.to ? toLocalDateTime(filters.to) : ''} error={rangeError || undefined} />
            <div className="field">
                <label htmlFor="filterSort">Orden</label>
                <select id="filterSort" name="sort" defaultValue={filters.sort}>
                    {Object.entries(bookingSorts).map(([value, label]) => <option key={value} value={value}>{label}</option>)}
                </select>
            </div>
            <div className="field">
                <label htmlFor="pageSize">Por página</label>
                <select id="pageSize" name="pageSize" defaultValue={filters.pageSize}>
                    {[...new Set([10, 20, 50, filters.pageSize])].sort((a, b) => a - b).map(size =>
                        <option key={size} value={size}>{size}</option>,
                    )}
                </select>
            </div>
            <div className="button-group filter-actions">
                <button className="button" type="submit">Aplicar filtros</button>
                <button className="button secondary" type="reset" onClick={() => { setRangeError(''); onClear(); }}>Limpiar</button>
            </div>
        </form>
    );
}
