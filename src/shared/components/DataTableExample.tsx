import { useState } from 'react';
import type { Meter } from '../types';
import { useServerTable } from '../hooks/useServerTable';
import { DataTable } from './DataTable';
import type { DataTableFilter } from './DataTable';

export function DataTableExample() {
  const table = useServerTable<Meter>('meters');
  const [selectedIds, setSelectedIds] = useState<string[]>([]);
  const filters: DataTableFilter<Meter>[] = [
    {
      key: 'status', accessorKey: 'status', label: 'Status',
      options: [
        { label: 'Active', value: 'active' },
        { label: 'Deactivated', value: 'deactivated' },
        { label: 'Maintenance', value: 'maintenance' },
      ],
    },
    {
      key: 'zoneId', accessorKey: 'zoneId', label: 'Zone',
      options: [
        { label: 'Mangalore', value: 'Z01' },
        { label: 'Udupi', value: 'Z02' },
        { label: 'Surathkal', value: 'Z03' },
        { label: 'Mulki', value: 'Z04' },
        { label: 'Bajpe', value: 'Z05' },
        { label: 'Kotekar', value: 'Z06' },
      ],
    },
  ];
  return (
    <div className="space-y-4">
      <div>
        <h2 className="text-lg font-semibold text-slate-900 dark:text-slate-100">Meter directory</h2>
        <p className="mt-1 text-sm text-slate-600 dark:text-slate-400">
          API-backed sample. Search, filters, sort and pagination are saved in the URL.
        </p>
      </div>
      <DataTable
        data={table.data}
        getRowId={(meter) => meter.id}
        searchPlaceholder="Search meters..."
        loading={table.loading}
        emptyTitle="No meters found"
        emptyDescription="Try changing your search or filters."
        selection={{ selectedIds, onChange: setSelectedIds }}
        filters={filters}
        columns={[
          { key: 'meterNumber', accessorKey: 'meterNumber', header: 'Meter', sortable: true },
          { key: 'ownerName', accessorKey: 'ownerName', header: 'Owner', sortable: true },
          { key: 'lastReading', accessorKey: 'lastReading', header: 'Last reading', sortable: true, align: 'right' },
          { key: 'status', accessorKey: 'status', header: 'Status', sortable: true },
          { key: 'zoneName', accessorKey: 'zoneName', header: 'Zone', sortable: true },
        ]}
        server={{
          query: {
            page: table.page,
            limit: table.pageSize,
            sortBy: table.sortField,
            sortOrder: table.sortOrder,
            search: table.search,
            filters: table.filters,
          },
          onQueryChange: (query) => table.setQuery({
            page: query.page,
            pageSize: query.limit,
            sortField: query.sortBy,
            sortOrder: query.sortOrder,
            search: query.search,
            filters: query.filters,
          }),
          result: { data: table.data, total: table.total, loading: table.loading, error: table.error },
        }}
      />
    </div>
  );
}
