import { useTranslation } from 'react-i18next';
import { useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  DataTable,
  PageHeader,
  StatusBadge,
  useToast,
} from '../../../shared/components';
import type { DataTableFilter } from '../../../shared/components';
import { downloadAuditLogExport, getAuditLogUsers, loadAuditLogsPage, type AuditLogTableRow } from '../../../services/api/auditLogsApi';
import { useServerTable } from '../../../shared/hooks/useServerTable';
import type { TableColumn } from '../../../shared/types';

const STATUS_FILTER: DataTableFilter<AuditLogTableRow> = {
  key: 'status',
  accessorKey: 'status',
  label: 'table.headers.status',
  options: [
    { label: 'Success', labelKey: 'common.success', value: 'success' },
    { label: 'Failed', labelKey: 'common.failed', value: 'failed' },
  ],
};

function formatDateTime(isoString: string): string {
  const parsed = new Date(isoString);
  if (Number.isNaN(parsed.getTime())) return isoString;
  return parsed.toLocaleString('en-IN', {
    dateStyle: 'medium',
    timeStyle: 'short',
  });
}

const AUDIT_COLUMNS: TableColumn<AuditLogTableRow>[] = [
  { key: 'code', accessorKey: 'code', header: 'columns.logId', sortable: true },
  {
    key: 'timestampUtc',
    accessorKey: 'timestamp',
    header: 'columns.timestamp',
    sortable: true,
    render: (entry) => formatDateTime(entry.timestamp),
  },
  {
    key: 'userName',
    accessorKey: 'userName',
    header: 'columns.user',
    sortable: true,
    render: (entry) => (
      <div>
        <p className="font-medium text-[var(--text-primary)]">{entry.userName || 'System'}</p>
        {entry.userId ? (
          <p className="font-mono text-xs text-[var(--text-muted)]">{entry.userId}</p>
        ) : null}
      </div>
    ),
  },
  {
    key: 'action',
    accessorKey: 'action',
    header: 'columns.action',
    sortable: true,
    render: (entry) => (
      <div className="max-w-md">
        <p className="font-medium text-[var(--text-primary)]">{entry.action}</p>
        {entry.details ? (
          <p className="text-xs text-[var(--text-muted)]">{entry.details}</p>
        ) : null}
      </div>
    ),
  },
  {
    key: 'resource',
    accessorKey: 'resource',
    header: 'table.headers.resource',
    sortable: true,
    render: (entry) => (
      <div>
        <p className="font-medium text-[var(--text-primary)]">{entry.resource}</p>
        {entry.resourceId ? (
          <p className="font-mono text-xs text-[var(--text-muted)]">{entry.resourceId}</p>
        ) : null}
      </div>
    ),
  },
  {
    key: 'status',
    accessorKey: 'status',
    header: 'table.headers.status',
    sortable: true,
    render: (entry) => <StatusBadge status={entry.status} size="sm" />,
  },
];

export default function EnterpriseAuditLogsPage() {
  const { t } = useTranslation();
  const { showToast } = useToast();
  const [users, setUsers] = useState<{ id: string; name: string }[]>([]);
  const table = useServerTable(loadAuditLogsPage, { sortField: 'timestampUtc', sortOrder: 'desc' });
  const fromDate = String(table.filters.fromDate ?? '');
  const toDate = String(table.filters.toDate ?? '');
  const [exporting, setExporting] = useState(false);

  async function exportAuditLogs(format: 'csv' | 'pdf') {
    setExporting(true);
    try {
      const query = table.server.query;
      const { userId, resource, status, fromDate, toDate } = query.filters ?? {};
      await downloadAuditLogExport(format, {
        userId: typeof userId === 'string' ? userId || undefined : undefined,
        resource: typeof resource === 'string' ? resource.trim() || undefined : undefined,
        status: status === 'success' || status === 'failed' ? status : undefined,
        fromUtc: typeof fromDate === 'string' && fromDate ? `${fromDate}T00:00:00Z` : undefined,
        toUtc: typeof toDate === 'string' && toDate ? `${toDate}T23:59:59.9999999Z` : undefined,
        search: query.search?.trim() || undefined,
        sortBy: query.sortBy,
        sortDirection: query.sortOrder,
      });
      showToast({ type: 'success', message: `Downloaded audit log export as ${format.toUpperCase()}.` });
    } catch (error: unknown) {
      showToast({
        type: 'error',
        message: error instanceof Error ? error.message : 'Unable to export audit logs.',
      });
    } finally {
      setExporting(false);
    }
  }
  useEffect(() => {
    const controller = new AbortController();
    void getAuditLogUsers(controller.signal)
      .then((items) => {
        if (!controller.signal.aborted) setUsers(items);
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) return;
        showToast({ type: 'error', message: error instanceof Error ? error.message : 'Unable to load users.' });
      });

    return () => controller.abort();
  }, [showToast]);

  const userFilter = useMemo<DataTableFilter<AuditLogTableRow>>(
    () => ({
      key: 'userId',
      accessorKey: 'userId',
      label: 'columns.user',
      placeholder: 'common.allUsers',
      options: users.map((user) => ({
        label: user.name,
        value: user.id,
      })),
    }),
    [users],
  );

  return (
    <section className="space-y-6">
      <PageHeader
        title={t('navigation.auditLogs')}
        subtitle="Traceability log of administrative actions, configuration changes, and security events."
        actions={(
          <div className="flex flex-wrap items-center gap-2">
            <button
              type="button"
              onClick={() => void exportAuditLogs('csv')}
              disabled={exporting}
              className="rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] px-3.5 py-2 text-sm font-medium text-[var(--text-primary)] transition hover:bg-[var(--bg-card-hover)] disabled:opacity-50"
            >
              {exporting ? 'Exporting…' : t('buttons.exportCsv')}
            </button>
            <button
              type="button"
              onClick={() => void exportAuditLogs('pdf')}
              disabled={exporting}
              className="rounded-lg bg-[var(--accent)] px-3.5 py-2 text-sm font-semibold text-white transition hover:bg-[var(--accent-hover)] disabled:opacity-50"
            >
              {t('actions.savePdf')}
            </button>
            <Link
              to="/enterprise/settings"
              className="inline-flex items-center rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] px-3.5 py-2 text-sm font-medium text-[var(--text-primary)] transition hover:bg-[var(--bg-card-hover)]"
            >
              {t('pageTitles.globalSettings')}
            </Link>
          </div>
        )}
      />

      <div className="flex flex-wrap items-end gap-3 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-4 shadow-[var(--shadow-sm)]">
        <label className="flex flex-col gap-1 text-xs font-medium text-[var(--text-secondary)]">
          {t('common.fromDate')}
          <input
            type="date"
            value={fromDate}
            max={toDate || undefined}
            onChange={(event) => table.setFilter('fromDate', event.target.value)}
            className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-1.5 text-sm text-[var(--text-primary)] outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
          />
        </label>

        <label className="flex flex-col gap-1 text-xs font-medium text-[var(--text-secondary)]">
          {t('common.toDate')}
          <input
            type="date"
            value={toDate}
            min={fromDate || undefined}
            onChange={(event) => table.setFilter('toDate', event.target.value)}
            className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-1.5 text-sm text-[var(--text-primary)] outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
          />
        </label>

        <label className="flex flex-col gap-1 text-xs font-medium text-[var(--text-secondary)]">
          {t('table.headers.resource')}
          <input
            type="search"
            value={String(table.filters.resource ?? '')}
            onChange={(event) => table.setFilter('resource', event.target.value)}
            className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-1.5 text-sm text-[var(--text-primary)]"
          />
        </label>

        {fromDate || toDate ? (
          <button
            type="button"
            onClick={() => {
              table.setFilters({ ...table.filters, fromDate: undefined, toDate: undefined });
            }}
            className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-1.5 text-sm font-medium text-[var(--text-primary)] hover:bg-[var(--bg-subtle)]"
          >
            {t('actions.clearDates')}
          </button>
        ) : null}
      </div>

      <DataTable<AuditLogTableRow>
        columns={AUDIT_COLUMNS}
        filters={[userFilter, STATUS_FILTER]}
        searchPlaceholder={t('common.searchAudit')}
        getRowId={(entry) => entry.id}
        server={table.server}
        emptyTitle="No audit logs found"
        emptyDescription="Try adjusting your date range, user, resource, status, or search."
      />
    </section>
  );
}
