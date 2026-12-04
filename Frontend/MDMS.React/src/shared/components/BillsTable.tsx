import { useTranslation } from 'react-i18next';
import { useNavigate } from 'react-router-dom';
import { loadBillsPage, type BillTableRow } from '../../services/api/billsApi';
import { formatDate, formatInr, formatMonth } from '../../features/end-user/utils/formatters';
import { useServerTable } from '../hooks/useServerTable';
import type { TableColumn, TableRowAction } from '../types';
import { DataTable, type DataTableFilter } from './DataTable';
import { StatusBadge } from './StatusBadge';

const STATUS_FILTER: DataTableFilter<BillTableRow> = {
  key: 'status',
  label: 'table.headers.status',
  accessorKey: 'status',
  options: [
    { value: 'pending', label: 'Pending', labelKey: 'common.pending' },
    { value: 'paid', label: 'Paid', labelKey: 'common.paid' },
    { value: 'overdue', label: 'Overdue', labelKey: 'common.overdue' },
  ],
};

const COLUMNS: TableColumn<BillTableRow>[] = [
  { key: 'code', header: 'table.headers.billId', accessorKey: 'code', sortable: true },
  {
    key: 'billingMonth', header: 'table.headers.month', sortable: true,
    render: (bill) => formatMonth(bill.month),
  },
  {
    key: 'units', header: 'columns.units', sortable: true, align: 'right',
    render: (bill) => bill.units.toFixed(1),
  },
  {
    key: 'amount', header: 'columns.amountInr', sortable: true, align: 'right',
    render: (bill) => formatInr(bill.amount),
  },
  {
    key: 'dueDate', header: 'table.headers.dueDate', sortable: true,
    render: (bill) => formatDate(bill.dueDate),
  },
  {
    key: 'status', header: 'table.headers.status', sortable: true,
    render: (bill) => <StatusBadge status={bill.status} />,
  },
];

const ZONE_COLUMNS: TableColumn<BillTableRow>[] = [
  COLUMNS[0],
  { key: 'userName', header: 'table.headers.customer', accessorKey: 'userName', sortable: true },
  { key: 'meterNumber', header: 'columns.meter', accessorKey: 'meterNumber' },
  ...COLUMNS.slice(1),
];

export function BillsTable({ zoneView = false }: { zoneView?: boolean }) {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const table = useServerTable(loadBillsPage, { sortField: 'billingMonth', sortOrder: 'desc' });
  const rowActions: TableRowAction<BillTableRow>[] | undefined = zoneView ? undefined : [
    { id: 'view', label: 'buttons.view', onClick: (bill) => navigate(`/user/bills/${bill.id}`) },
    {
      id: 'pay',
      label: 'Pay',
      hidden: (bill) => bill.status === 'paid',
      onClick: (bill) => navigate(`/user/bills/${bill.id}`),
    },
  ];

  return (
    <DataTable
      columns={zoneView ? ZONE_COLUMNS : COLUMNS}
      filters={[STATUS_FILTER]}
      filterSlot={(
        <div className="flex flex-wrap gap-3">
          <label className="flex flex-col gap-1 text-xs">
            {t('forms.generatedFrom')}
            <input
              className="rounded-md border border-[var(--border-default)] bg-[var(--bg-surface)] px-2 py-1.5 text-sm"
              type="date"
              value={String(table.filters.fromDate ?? '')}
              max={String(table.filters.toDate ?? '') || undefined}
              onChange={(event) => table.setFilter('fromDate', event.target.value)}
            />
          </label>
          <label className="flex flex-col gap-1 text-xs">
            {t('forms.generatedThrough')}
            <input
              className="rounded-md border border-[var(--border-default)] bg-[var(--bg-surface)] px-2 py-1.5 text-sm"
              type="date"
              value={String(table.filters.toDate ?? '')}
              min={String(table.filters.fromDate ?? '') || undefined}
              onChange={(event) => table.setFilter('toDate', event.target.value)}
            />
          </label>
        </div>
      )}
      getRowId={(bill) => bill.id}
      rowActions={rowActions}
      searchPlaceholder={t('common.searchBills')}
      server={table.server}
      emptyTitle="No bills found"
    />
  );
}
