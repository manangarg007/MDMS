import axios from 'axios';
import { useCallback, useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  DataTable,
  PageHeader,
  StatusBadge,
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

const AUDIT_COLUMNS: TableColumn<AuditLog>[] = [
  { key: 'id', accessorKey: 'id', header: 'Log ID', sortable: true },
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
  const [users, setUsers] = useState<User[]>([]);
  const [fromDate, setFromDate] = useState('');
  const [toDate, setToDate] = useState('');
  const [query, setQuery] = useState<JsonServerTableQuery>({
    page: 1,
    limit: 10,
    sortBy: 'timestamp',
    sortOrder: 'desc',
  });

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
        actions={
          <Link
            to="/enterprise/settings"
            className="inline-flex items-center rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] px-3.5 py-2 text-sm font-medium text-[var(--text-primary)] transition hover:bg-[var(--bg-card-hover)]"
          >
            Global Settings
          </Link>
        }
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
