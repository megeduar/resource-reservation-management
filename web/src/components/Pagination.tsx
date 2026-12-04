interface PaginationProps {
    page: number;
    pageSize: number;
    totalCount: number;
    disabled?: boolean;
    onPageChange: (page: number) => void;
}

export function Pagination({ page, pageSize, totalCount, disabled, onPageChange }: PaginationProps) {
    const pages = Math.max(1, Math.ceil(totalCount / pageSize));
    return (
        <nav className="pagination" aria-label="Paginación">
            <p>{totalCount} {totalCount === 1 ? 'reserva' : 'reservas'} · Página {page} de {pages}</p>
            <div className="button-group">
                <button type="button" className="button secondary" disabled={disabled || page <= 1}
                    onClick={() => onPageChange(page - 1)}>Anterior</button>
                <button type="button" className="button secondary" disabled={disabled || page >= pages}
                    onClick={() => onPageChange(page + 1)}>Siguiente</button>
            </div>
        </nav>
    );
}
