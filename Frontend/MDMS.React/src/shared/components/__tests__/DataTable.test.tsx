import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import type { TableColumn } from '../../types';
import { DataTable } from '../DataTable';

interface SampleMeterRow {
  id: string;
  code: string;
  zone: string;
  reading: number;
}

const COLUMNS: TableColumn<SampleMeterRow>[] = [
  { key: 'code', accessorKey: 'code', header: 'Code', sortable: true },
  { key: 'zone', accessorKey: 'zone', header: 'Zone', sortable: true },
  { key: 'reading', accessorKey: 'reading', header: 'Reading', sortable: true },
];

const SAMPLE_ROWS: SampleMeterRow[] = [
  { id: '1', code: 'M003', zone: 'North', reading: 300 },
  { id: '2', code: 'M001', zone: 'South', reading: 100 },
  { id: '3', code: 'M002', zone: 'North', reading: 200 },
];

describe('DataTable', () => {
  it('renders rows and filters by search query', () => {
    render(
      <DataTable
        data={SAMPLE_ROWS}
        columns={COLUMNS}
        searchPlaceholder="Search meters"
        getRowId={(row) => row.id}
      />,
    );

    expect(screen.getByText('M001')).toBeInTheDocument();
    expect(screen.getByText('M003')).toBeInTheDocument();

    fireEvent.change(screen.getByPlaceholderText('Search meters'), {
      target: { value: 'South' },
    });

    expect(screen.getByText('M001')).toBeInTheDocument();
    expect(screen.queryByText('M003')).not.toBeInTheDocument();
  });

  it('sorts rows when clicking a sortable column header', () => {
    render(
      <DataTable
        data={SAMPLE_ROWS}
        columns={COLUMNS}
        getRowId={(row) => row.id}
      />,
    );

    fireEvent.click(screen.getByRole('button', { name: /Code/i }));

    const cells = screen.getAllByRole('cell');
    expect(cells[0]).toHaveTextContent('M001');
  });

  it('paginates rows when page size is smaller than total rows', () => {
    render(
      <DataTable
        data={SAMPLE_ROWS}
        columns={COLUMNS}
        initialPageSize={2}
        getRowId={(row) => row.id}
      />,
    );

    expect(screen.getByText('M003')).toBeInTheDocument();
    expect(screen.getByText('M001')).toBeInTheDocument();
    expect(screen.queryByText('M002')).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: /Next/i }));
    expect(screen.getByText('M002')).toBeInTheDocument();
  });

  it('renders empty state when data is empty', () => {
    render(
      <DataTable
        data={[]}
        columns={COLUMNS}
        emptyTitle="No meters available"
        emptyDescription="Try clearing your filters."
      />,
    );

    expect(screen.getByText('No meters available')).toBeInTheDocument();
    expect(screen.getByText('Try clearing your filters.')).toBeInTheDocument();
  });
});
