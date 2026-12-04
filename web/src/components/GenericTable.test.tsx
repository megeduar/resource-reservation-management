import { fireEvent, render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { GenericTable } from './GenericTable';

const items = [{ id: 'one', name: 'Primero' }, { id: 'two', name: 'Segundo' }];
const props = {
    items, columnCount: 1, caption: 'Elementos',
    header: <th scope="col">Nombre</th>,
    getRowKey: (item: typeof items[number]) => item.id,
    renderRow: (item: typeof items[number]) => <td>{item.name}</td>,
};

describe('GenericTable', () => {
    it('renderiza cabecera y filas sin conocer el dominio', () => {
        render(<GenericTable {...props} />);
        const table = screen.getByRole('table', { name: 'Elementos' });
        expect(within(table).getByRole('columnheader', { name: 'Nombre' })).toBeVisible();
        expect(within(table).getAllByRole('row')).toHaveLength(3);
        expect(within(table).getByText('Segundo')).toBeVisible();
        expect(within(table).getByRole('row', { name: 'Primero' })).not.toHaveAttribute('tabindex');
    });

    it('muestra el texto vacío y distingue la carga', () => {
        const { rerender } = render(<GenericTable {...props} items={[]} emptyText="No hay elementos" />);
        expect(screen.getByText('No hay elementos')).toBeVisible();
        rerender(<GenericTable {...props} items={[]} emptyText="No hay elementos" loading />);
        expect(screen.getByRole('status')).toHaveTextContent('Cargando');
        expect(screen.queryByText('No hay elementos')).not.toBeInTheDocument();
    });

    it('entrega el mismo item al hacer click o pulsar Enter en una fila', async () => {
        const user = userEvent.setup();
        const onRowClick = vi.fn();
        render(<GenericTable {...props} onRowClick={onRowClick} />);
        const first = screen.getByRole('row', { name: 'Primero' });
        await user.click(first);
        first.focus();
        await user.keyboard('{Enter}');
        expect(onRowClick).toHaveBeenNthCalledWith(1, items[0]);
        expect(onRowClick).toHaveBeenNthCalledWith(2, items[0]);
        fireEvent.keyDown(first, { key: ' ' });
        expect(onRowClick).toHaveBeenCalledTimes(2);
    });

    it('respeta los controles interactivos dentro de las filas', async () => {
        const user = userEvent.setup();
        const onRowClick = vi.fn();
        const onAction = vi.fn();
        render(<GenericTable {...props} onRowClick={onRowClick}
            renderRow={item => <td><button onClick={onAction}>{item.name}</button></td>} />);
        await user.click(screen.getByRole('button', { name: 'Primero' }));
        expect(onAction).toHaveBeenCalledOnce();
        expect(onRowClick).not.toHaveBeenCalled();
    });
});
