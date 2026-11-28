import { useCallback, useMemo, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import {
  ConfirmDialog,
  DataTable,
  PageHeader,
  StatusBadge,
} from '../../../shared/components';
import type {
  DataTableFilter,
  DataTableServerConfig,
} from '../../../shared/components';
import { DEMO_ZONE_ID } from '../../../shared/config/demo';
import type { JsonServerTableQuery } from '../../../services/tableQuery';
import type {
  Alert,
  AlertSeverity,
  TableColumn,
  TableRowAction,
} from '../../../shared/types';
import {
  acknowledgeZoneAlert,
  getZoneAlertsPage,
  resolveZoneAlert,
} from '../services';
import type { ZoneAlertsQuery } from '../types';

type AlertStatusFilter = 'open' | 'resolved' | '';

interface PendingAlertAction {
  alert: Alert;
  status: 'acknowledged' | 'resolved';
}

const ACTIVE_ZONE_STORAGE_KEY = 'mdms_active_zone_id';

const ALERT_SEVERITY_FILTER: DataTableFilter<Alert> = {
  key: 'severity',
  accessorKey: 'severity',
  label: 'Severity',
  options: [
    { label: 'Critical', value: 'critical' },
    { label: 'Warning', value: 'warning' },
    { label: 'Info', value: 'info' },
  ],
};

const ALERT_STATUS_FILTER: DataTableFilter<Alert> = {
  key: 'status',
  accessorKey: 'status',
  label: 'Status',
  options: [
    { label: 'Open', value: 'open' },
    { label: 'Resolved', value: 'resolved' },
  ],
};

const ALERT_COLUMNS: TableColumn<Alert>[] = [
  {
    key: 'title',
    accessorKey: 'title',
    header: 'Alert',
    sortable: true,
  },
  {
    key: 'meterNumber',
    accessorKey: 'meterNumber',
    header: 'Meter',
    sortable: true,
    render: (alert) => alert.meterNumber ?? alert.meterId ?? '—',
  },
  {
    key: 'severity',
    accessorKey: 'severity',
    header: 'Severity',
    sortable: true,
    render: (alert) => <StatusBadge status={alert.severity} />,
  },
  {
    key: 'status',
    accessorKey: 'status',
    header: 'Status',
    sortable: true,
    render: (alert) => <StatusBadge status={alert.status} />,
  },
  {
    key: 'createdAt',
    accessorKey: 'createdAt',
    header: 'Created',
    sortable: true,
    render: (alert) => {
      const date = new Date(alert.createdAt);
      return Number.isNaN(date.getTime()) ? alert.createdAt : date.toLocaleString();
    },
  },
];

function resolveActiveZoneId(searchParams: URLSearchParams): string {
  const fromQuery = searchParams.get('zoneId')?.trim();
  if (fromQuery) return fromQuery;

  if (typeof window !== 'undefined') {
    const fromStorage = window.localStorage
      .getItem(ACTIVE_ZONE_STORAGE_KEY)
      ?.trim();
    if (fromStorage) return fromStorage;
  }
  return DEMO_ZONE_ID;
}

function getSeverityFilter(query: JsonServerTableQuery): AlertSeverity | undefined {
  const value = query.filters?.severity;
  return value === 'critical' || value === 'warning' || value === 'info'
    ? value
    : undefined;
}

function getStatusFilter(query: JsonServerTableQuery): AlertStatusFilter {
  const value = query.filters?.status;
  return value === 'open' || value === 'resolved' ? value : '';
}

export default function ZoneAlertsPage() {
  const [searchParams] = useSearchParams();
  const zoneId = resolveActiveZoneId(searchParams);
  const [query, setQuery] = useState<JsonServerTableQuery>({
    page: 1,
    limit: 10,
    sortBy: 'createdAt',
    sortOrder: 'desc',
    search: '',
    filters: { zoneId },
  });
  const [tableRevision, setTableRevision] = useState(0);
  const [pendingAction, setPendingAction] = useState<PendingAlertAction | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const [isSaving, setIsSaving] = useState(false);

  const controlledQuery = useMemo<JsonServerTableQuery>(
    () => ({ ...query, filters: { ...query.filters, zoneId } }),
    [query, zoneId],
  );

  const handleQueryChange = useCallback((nextQuery: JsonServerTableQuery) => {
    setQuery({
      ...nextQuery,
      filters: { ...nextQuery.filters, zoneId },
    });
  }, [zoneId]);

  const loadAlertsPage = useCallback((
    tableQuery: JsonServerTableQuery,
    signal: AbortSignal,
  ) => {
    const statusValue = getStatusFilter(tableQuery);
    const request: ZoneAlertsQuery = {
      zoneId,
      page: tableQuery.page,
      limit: tableQuery.limit,
      sortBy: tableQuery.sortBy,
      sortOrder: tableQuery.sortOrder,
      search: tableQuery.search,
      severity: getSeverityFilter(tableQuery),
      status: statusValue || undefined,
    };
    return getZoneAlertsPage(request, signal);
  }, [zoneId]);

  const serverConfig = useMemo<DataTableServerConfig<Alert>>(
    () => ({
      loadPage: loadAlertsPage,
      query: controlledQuery,
      onQueryChange: handleQueryChange,
      refreshKey: tableRevision,
    }),
    [controlledQuery, handleQueryChange, loadAlertsPage, tableRevision],
  );

  const rowActions = useMemo<TableRowAction<Alert>[]>(() => [
    {
      id: 'acknowledge',
      label: 'Acknowledge',
      hidden: (alert) => alert.status !== 'pending',
      onClick: (alert) => {
        setActionError(null);
        setPendingAction({ alert, status: 'acknowledged' });
      },
    },
    {
      id: 'resolve',
      label: 'Resolve',
      hidden: (alert) => alert.status === 'resolved',
      onClick: (alert) => {
        setActionError(null);
        setPendingAction({ alert, status: 'resolved' });
      },
    },
  ], []);

  async function handleConfirmAction() {
    if (!pendingAction) return;
    setIsSaving(true);
    setActionError(null);
    try {
      if (pendingAction.status === 'acknowledged') {
        await acknowledgeZoneAlert(pendingAction.alert.id);
      } else {
        await resolveZoneAlert(pendingAction.alert.id);
      }
      setPendingAction(null);
      setTableRevision((revision) => revision + 1);
    } catch (error: unknown) {
      setActionError(
        error instanceof Error ? error.message : 'Unable to update this alert.',
      );
    } finally {
      setIsSaving(false);
    }
  }

  const nextStatusLabel = pendingAction?.status === 'acknowledged' ? 'acknowledge' : 'resolve';

  return (
    <section className="space-y-6">
      <PageHeader
        title="Zone Alerts & Notifications"
        subtitle={`Review and update operational alerts for zone ${zoneId}.`}
      />

      {actionError && !pendingAction ? (
        <p
          role="alert"
          className="rounded-lg border border-[var(--status-danger)] bg-[var(--status-danger-soft)] px-4 py-3 text-sm text-[var(--status-danger-text)]"
        >
          {actionError}
        </p>
      ) : null}

      <DataTable
        columns={ALERT_COLUMNS}
        filters={[ALERT_SEVERITY_FILTER, ALERT_STATUS_FILTER]}
        getRowId={(alert) => alert.id}
        searchPlaceholder="Search alert title, message, meter, or ID..."
        initialPageSize={10}
        rowActions={rowActions}
        server={serverConfig}
      />

      <ConfirmDialog
        isOpen={pendingAction !== null}
        onClose={() => {
          if (!isSaving) {
            setPendingAction(null);
            setActionError(null);
          }
        }}
        onConfirm={() => void handleConfirmAction()}
        title={`${pendingAction?.status === 'acknowledged' ? 'Acknowledge' : 'Resolve'} alert?`}
        message={pendingAction
          ? actionError
            ? `${actionError} Try again to ${nextStatusLabel} "${pendingAction.alert.title}".`
            : `Are you sure you want to ${nextStatusLabel} "${pendingAction.alert.title}"?`
          : ''}
        confirmLabel={pendingAction?.status === 'acknowledged' ? 'Acknowledge' : 'Resolve'}
        tone={pendingAction?.status === 'resolved' ? 'danger' : 'default'}
        isLoading={isSaving}
      />
    </section>
  );
}
