import axios from 'axios';
import { useCallback, useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  DataTable,
  PageHeader,
  StatusBadge,
  useToast,
} from '../../../shared/components';
import type { DataTableFilter, DataTableServerConfig } from '../../../shared/components';
import type { JsonServerTableQuery } from '../../../services/tableQuery';
import type { AuditLog, AuditLogStatus, TableColumn, User } from '../../../shared/types';
import { getEnterpriseAuditLogsPage, getEnterpriseUsersPage } from '../services';

const STATUS_FILTER: DataTableFilter<AuditLog> = {
  key: 'status',
  accessorKey: 'status',
  label: 'Status',
  options: [
    { label: 'Success', value: 'success' },
    { label: 'Failed', value: 'failed' },
  ],
};

function isAuditLogStatus(value: string): value is AuditLogStatus {
  return value === 'success' || value === 'failed';
}

function getStringFilter(query: JsonServerTableQuery, key: string): string | undefined {
  const value = query.filters?.[key];
  return typeof value === 'string' && value.trim().length > 0 ? value.trim() : undefined;
}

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

const AUDIT_COLUMNS: TableColumn<AuditLog>[] = [
  {
    key: 'id',
    accessorKey: 'id',
    header: 'Log ID',
    sortable: true,
    render: (log) => log.code ?? log.id,
  },
  {
    key: 'timestamp',
    accessorKey: 'timestamp',
    header: 'Timestamp',
    sortable: true,
    render: (entry) => formatDateTime(entry.timestamp),
  },
  {
    key: 'userName',
    accessorKey: 'userName',
    header: 'User',
    sortable: true,
    render: (entry) => (
      <div>
        <p className="font-medium text-[var(--text-primary)]">{entry.userName}</p>
        <p className="font-mono text-xs text-[var(--text-muted)]">{entry.userId}</p>
      </div>
    ),
  },
  { key: 'action', accessorKey: 'action', header: 'Action', sortable: true },
  { key: 'resource', accessorKey: 'resource', header: 'Resource', sortable: true },
  {
    key: 'status',
    accessorKey: 'status',
    header: 'Status',
    sortable: true,
    render: (entry) => <StatusBadge status={entry.status} size="sm" />,
  },
];

export default function EnterpriseAuditLogsPage() {
  const { showToast } = useToast();
  const [users, setUsers] = useState<User[]>([]);
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');
  const [query, setQuery] = useState<JsonServerTableQuery>({
    page: 1,
    limit: 10,
    sortBy: 'timestamp',
    sortOrder: 'desc',
  });
  const [exporting, setExporting] = useState(false);

  async function exportAuditLogs(format: 'csv' | 'pdf') {
    const printWindow = format === 'pdf' ? window.open('', '_blank') : null;
    if (format === 'pdf' && !printWindow) {
      showToast({ type: 'error', message: 'Allow pop-ups to print or save audit logs as PDF.' });
      return;
    }

    setExporting(true);
    try {
      const rawStatus = getStringFilter(query, 'status');
      const filter = {
        search: query.search,
        userId: getStringFilter(query, 'userId'),
        status: rawStatus && isAuditLogStatus(rawStatus) ? rawStatus : undefined,
        from: fromDate || undefined,
        to: toDate || undefined,
      };
      const pageSize = 250;
      const rows: AuditLog[] = [];
      let page = 1;
      let total = Number.POSITIVE_INFINITY;

      while (rows.length < total) {
        const result = await getEnterpriseAuditLogsPage(
          { ...filter, page, limit: pageSize, sortBy: 'timestamp', sortOrder: 'desc' },
        );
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
    let cancelled = false;

    async function loadUsers() {
      try {
        const result = await getEnterpriseUsersPage(
          { page: 1, limit: 100, sortBy: 'name', sortOrder: 'asc' },
          controller.signal,
        );
        if (!cancelled) {
          setUsers(result.data);
        }
      } catch (err: unknown) {
        if (cancelled || axios.isCancel(err) || controller.signal.aborted) return;
      }
    }

    void loadUsers();

    return () => {
      cancelled = true;
      controller.abort();
    };
  }, []);

  const userFilter = useMemo<DataTableFilter<AuditLog>>(
    () => ({
      key: 'userId',
      accessorKey: 'userId',
      label: 'User',
      placeholder: 'All users',
      options: users.map((user) => ({
        label: `${user.name} (${user.role})`,
        value: user.id,
      })),
    }),
    [users],
  );

  const loadAuditLogs = useCallback(
    (tableQuery: JsonServerTableQuery, signal: AbortSignal) => {
      const rawStatus = getStringFilter(tableQuery, 'status');

      return getEnterpriseAuditLogsPage(
        {
          page: tableQuery.page,
          limit: tableQuery.limit,
          sortBy: tableQuery.sortBy,
          sortOrder: tableQuery.sortOrder,
          search: tableQuery.search,
          userId: getStringFilter(tableQuery, 'userId'),
          status: rawStatus && isAuditLogStatus(rawStatus) ? rawStatus : undefined,
          from: fromDate || undefined,
          to: toDate || undefined,
        },
        signal,
      );
    },
    [fromDate, toDate],
  );

  const serverConfig = useMemo<DataTableServerConfig<AuditLog>>(
    () => ({
      loadPage: loadAuditLogs,
      query,
      onQueryChange: setQuery,
      refreshKey: `${fromDate}|${toDate}`,
    }),
    [loadAuditLogs, query, fromDate, toDate],
  );

  return (
    <section className="space-y-6">
      <PageHeader
        title="Audit Logs"
        subtitle="Traceability log of administrative actions, configuration changes, and security events."
        actions={(
          <div className="flex flex-wrap items-center gap-2">
            <button
              type="button"
              onClick={() => void exportAuditLogs('csv')}
              disabled={exporting}
              className="rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] px-3.5 py-2 text-sm font-medium text-[var(--text-primary)] transition hover:bg-[var(--bg-card-hover)] disabled:opacity-50"
            >
              {exporting ? 'Exporting…' : 'Export CSV'}
            </button>
            <button
              type="button"
              onClick={() => void exportAuditLogs('pdf')}
              disabled={exporting}
              className="rounded-lg bg-[var(--accent)] px-3.5 py-2 text-sm font-semibold text-white transition hover:bg-[var(--accent-hover)] disabled:opacity-50"
            >
              Save PDF
            </button>
            <Link
              to="/enterprise/settings"
              className="inline-flex items-center rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] px-3.5 py-2 text-sm font-medium text-[var(--text-primary)] transition hover:bg-[var(--bg-card-hover)]"
            >
              Global Settings
            </Link>
          </div>
        )}
      />

      <div className="flex flex-wrap items-end gap-3 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-4 shadow-[var(--shadow-sm)]">
        <label className="flex flex-col gap-1 text-xs font-medium text-[var(--text-secondary)]">
          From date
          <input
            type="date"
            value={fromDate}
            onChange={(event) => {
              setFromDate(event.target.value);
              setQuery((current) => ({ ...current, page: 1 }));
            }}
            className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-1.5 text-sm text-[var(--text-primary)] outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
          />
        </label>

        <label className="flex flex-col gap-1 text-xs font-medium text-[var(--text-secondary)]">
          To date
          <input
            type="date"
            value={toDate}
            onChange={(event) => {
              setToDate(event.target.value);
              setQuery((current) => ({ ...current, page: 1 }));
            }}
            className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-1.5 text-sm text-[var(--text-primary)] outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
          />
        </label>

        {fromDate || toDate ? (
          <button
            type="button"
            onClick={() => {
              setFromDate('');
              setToDate('');
              setQuery((current) => ({ ...current, page: 1 }));
            }}
            className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-1.5 text-sm font-medium text-[var(--text-primary)] hover:bg-[var(--bg-subtle)]"
          >
            Clear Dates
          </button>
        ) : null}
      </div>

      <DataTable<AuditLog>
        columns={AUDIT_COLUMNS}
        filters={[userFilter, STATUS_FILTER]}
        searchPlaceholder="Search logs by ID, user, action, or resource..."
        getRowId={(entry) => entry.id}
        server={serverConfig}
        emptyTitle="No audit logs found"
        emptyDescription="Try adjusting your date range, user, status filter, or search query."
      />
    </section>
  );
}
