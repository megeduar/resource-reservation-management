import type { ReactNode } from 'react';

export interface GenericTableProps<T> {
    items: T[];
    header: ReactNode;
    renderRow: (item: T) => ReactNode;
    getRowKey: (item: T) => string;
    onRowClick?: (item: T) => void;
    emptyText?: string;
    loading?: boolean;
    columnCount: number;
    caption: string;
}

export function GenericTable<T>({
    items, header, renderRow, getRowKey, onRowClick, emptyText = 'Sin datos',
    loading = false, columnCount, caption,
}: GenericTableProps<T>) {
    return (
        <div className="table-scroll">
            <table aria-busy={loading}>
                <caption className="sr-only">{caption}</caption>
                <thead><tr>{header}</tr></thead>
                <tbody>
                    {loading
                        ? <tr><td colSpan={columnCount} role="status">Cargando…</td></tr>
                        : items.length === 0
                            ? <tr><td colSpan={columnCount}>{emptyText}</td></tr>
                            : items.map(item => (
                                <tr key={getRowKey(item)} tabIndex={onRowClick ? 0 : undefined}
                                    className={onRowClick ? 'interactive-row' : undefined}
                                    onClick={event => {
                                        if (event.target instanceof Element
                                            && event.target.closest('a, button, input, select, textarea')) return;
                                        onRowClick?.(item);
                                    }}
                                    onKeyDown={event => {
                                        if (event.key === 'Enter' && event.target === event.currentTarget && onRowClick) {
                                            event.preventDefault();
                                            onRowClick(item);
                                        }
                                    }}>
                                    {renderRow(item)}
                                </tr>
                            ))}
                </tbody>
            </table>
        </div>
    );
}
