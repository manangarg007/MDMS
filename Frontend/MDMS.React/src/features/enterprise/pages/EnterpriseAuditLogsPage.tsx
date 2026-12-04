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
import { getAuditLogUsers, loadAuditLogsPage, type AuditLogTableRow } from '../../../services/api/auditLogsApi';
import { useServerTable } from '../../../shared/hooks/useServerTable';
import type { AuditLog, TableColumn } from '../../../shared/types';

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

function escapeCsvCell(value: string): string {
  return `"${value.replaceAll('"', '""')}"`;
}

function escapeHtml(value: string): string {
  return value
    .replaceAll('&', '&amp;')
    .replaceAll('<', '&lt;')
    .replaceAll('>', '&gt;')
    .replaceAll('"', '&quot;')
    .replaceAll("'", '&#39;');
}

function saveCsv(fileName: string, rows: AuditLog[]) {
  const lines = [
    ['Log ID', 'Timestamp', 'User ID', 'User', 'Action', 'Resource', 'Status'],
    ...rows.map((row) => [
      row.id,
      row.timestamp,
      row.userId,
      row.userName,
      row.action,
      row.resource,
      row.status,
    ]),
  ];
  const csv = lines.map((line) => line.map(escapeCsvCell).join(',')).join('\r\n');
  const url = URL.createObjectURL(new Blob([csv], { type: 'text/csv;charset=utf-8' }));
  const link = document.createElement('a');
  link.href = url;
  link.download = fileName;
  link.click();
  window.setTimeout(() => URL.revokeObjectURL(url), 1000);
}

function writeAuditPrintDocument(
  printWindow: Window,
  title: string,
  rows: AuditLog[],
  rangeLabel: string,
) {
  const rowsHtml = rows
    .map((row) => {
      const cells = [
        row.id,
        formatDateTime(row.timestamp),
        `${row.userName} (${row.userId})`,
        row.action,
        row.resource,
        row.status,
      ];
      return `<tr>${cells.map((cell) => `<td>${escapeHtml(cell)}</td>`).join('')}</tr>`;
    })
    .join('');
  const documentHtml = `<!doctype html><html><head><title>${escapeHtml(title)}</title>
    <style>body{font:12px Arial,sans-serif;color:#172033;margin:28px}h1{font-size:22px}p{color:#475569}table{width:100%;border-collapse:collapse;margin-top:18px}th,td{border:1px solid #cbd5e1;padding:7px;text-align:left;vertical-align:top}th{background:#f1f5f9}td{overflow-wrap:anywhere}</style>
    </head><body><h1>Enterprise audit logs</h1><p>${escapeHtml(rangeLabel)} · ${rows.length} records</p>
    <table><thead><tr><th>Log ID</th><th>Timestamp</th><th>User</th><th>Action</th><th>Resource</th><th>Status</th></tr></thead>
    <tbody>${rowsHtml}</tbody></table></body></html>`;
  printWindow.document.write(documentHtml);
  printWindow.document.close();
  printWindow.focus();
  window.setTimeout(() => printWindow.print(), 250);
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
        <p className="font-medium text-[var(--text-primary)]">{entry.userName}</p>
        <p className="font-mono text-xs text-[var(--text-muted)]">{entry.userId}</p>
      </div>
    ),
  },
  { key: 'action', accessorKey: 'action', header: 'columns.action', sortable: true },
  { key: 'resource', accessorKey: 'resource', header: 'table.headers.resource', sortable: true },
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
    const printWindow = format === 'pdf' ? window.open('', '_blank') : null;
    if (format === 'pdf' && !printWindow) {
      showToast({ type: 'error', message: 'Allow pop-ups to print or save audit logs as PDF.' });
      return;
    }

    setExporting(true);
    try {
      const query = table.server.query;
      const pageSize = 100;
      const rows: AuditLog[] = [];
      let page = 1;
      let total = Number.POSITIVE_INFINITY;

      while (rows.length < total) {
        const result = await loadAuditLogsPage({ ...query, page, limit: pageSize });
        rows.push(...result.data);
        total = result.total;
        if (result.data.length === 0) break;
        page += 1;
      }

      const fileStem = `enterprise-audit-logs-${fromDate || 'all'}-to-${toDate || 'all'}`;
      if (format === 'csv') {
        saveCsv(`${fileStem}.csv`, rows);
      } else if (printWindow) {
        writeAuditPrintDocument(
          printWindow,
          fileStem,
          rows,
          `Date range: ${fromDate || 'any'} to ${toDate || 'any'}`,
        );
      }
      showToast({ type: 'success', message: `Exported ${rows.length} audit log records as ${format.toUpperCase()}.` });
    } catch (error: unknown) {
      printWindow?.close();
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
