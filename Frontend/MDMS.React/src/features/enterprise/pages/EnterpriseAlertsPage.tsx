import axios from 'axios';
import { useCallback, useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  ConfirmDialog,
  DataTable,
  PageHeader,
  StatusBadge,
  useToast,
} from '../../../shared/components';
import type { DataTableFilter, DataTableServerConfig } from '../../../shared/components';
import type { JsonServerTableQuery } from '../../../services/tableQuery';
import type {
  Alert,
  AlertSeverity,
  AlertStatus,
  TableColumn,
  TableRowAction,
  Zone,
} from '../../../shared/types';
import {
  acknowledgeEnterpriseAlert,
  getEnterpriseAlertsPage,
  getEnterpriseZonesPage,
  resolveEnterpriseAlert,
} from '../services';

type AlertStatusFilter = AlertStatus | 'open';
type AlertActionKind = 'acknowledge' | 'resolve';

interface PendingAlertAction {
  alert: Alert;
  kind: AlertActionKind;
}

const SEVERITY_FILTER: DataTableFilter<Alert> = {
  key: 'severity',
  accessorKey: 'severity',
  label: 'Severity',
  options: [
    { label: 'Critical', value: 'critical' },
    { label: 'Warning', value: 'warning' },
    { label: 'Info', value: 'info' },
  ],
};

const STATUS_FILTER: DataTableFilter<Alert> = {
  key: 'status',
  accessorKey: 'status',
  label: 'Status',
  options: [
    { label: 'Open (Pending & Ack)', value: 'open' },
    { label: 'Pending', value: 'pending' },
    { label: 'Acknowledged', value: 'acknowledged' },
    { label: 'Resolved', value: 'resolved' },
  ],
};

function isAlertSeverity(value: string): value is AlertSeverity {
  return value === 'critical' || value === 'warning' || value === 'info';
}

function isAlertStatusFilter(value: string): value is AlertStatusFilter {
  return (
    value === 'open' ||
    value === 'pending' ||
    value === 'acknowledged' ||
    value === 'resolved'
  );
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

const ALERT_COLUMNS: TableColumn<Alert>[] = [
  {
    key: 'id',
    accessorKey: 'id',
    header: 'Alert ID',
    sortable: true,
    render: (alert) => alert.code ?? alert.id,
  },
  {
    key: 'title',
    accessorKey: 'title',
    header: 'Alert',
    sortable: true,
    render: (alert) => (
      <div className="max-w-md">
        <p className="font-medium text-[var(--text-primary)]">{alert.title}</p>
        <p className="truncate text-xs text-[var(--text-secondary)]">{alert.message}</p>
      </div>
    ),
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
    render: (alert) => <StatusBadge status={alert.severity} size="sm" />,
  },
  {
    key: 'status',
    accessorKey: 'status',
    header: 'Status',
    sortable: true,
    render: (alert) => <StatusBadge status={alert.status} size="sm" />,
  },
  {
    key: 'createdAt',
    accessorKey: 'createdAt',
    header: 'Created',
    sortable: true,
    render: (alert) => formatDateTime(alert.createdAt),
  },
];

const ZONE_COLUMN: TableColumn<Alert> = {
  key: 'zoneName',
  accessorKey: 'zoneName',
  header: 'Zone',
  sortable: true,
  render: (alert) => alert.zoneName ?? alert.zoneId,
};

export default function EnterpriseAlertsPage() {
  const { showToast } = useToast();

  const [zones, setZones] = useState<Zone[]>([]);
  const [query, setQuery] = useState<JsonServerTableQuery>({
    page: 1,
    limit: 10,
    sortBy: 'createdAt',
    sortOrder: 'desc',
  });
  const [refreshKey, setRefreshKey] = useState(0);

  const [pendingAction, setPendingAction] = useState<PendingAlertAction | null>(null);
  const [isUpdating, setIsUpdating] = useState(false);

  useEffect(() => {
    const controller = new AbortController();
    let cancelled = false;

    async function loadZones() {
      try {
        const result = await getEnterpriseZonesPage(
          { page: 1, limit: 100, sortBy: 'name', sortOrder: 'asc' },
          controller.signal,
        );
        if (!cancelled) {
          setZones(result.data);
        }
      } catch (err: unknown) {
        if (cancelled || axios.isCancel(err) || controller.signal.aborted) return;
      }
    }

    void loadZones();

    return () => {
      cancelled = true;
      controller.abort();
    };
  }, []);

  const zoneFilter = useMemo<DataTableFilter<Alert>>(
    () => ({
      key: 'zoneId',
      accessorKey: 'zoneId',
      label: 'Zone',
      placeholder: 'All zones',
      options: zones.map((zone) => ({
        label: zone.name,
        value: zone.id,
      })),
    }),
    [zones],
  );

  const loadAlerts = useCallback(
    (tableQuery: JsonServerTableQuery, signal: AbortSignal) => {
      const rawSeverity = getStringFilter(tableQuery, 'severity');
      const rawStatus = getStringFilter(tableQuery, 'status');

      return getEnterpriseAlertsPage(
        {
          page: tableQuery.page,
          limit: tableQuery.limit,
          sortBy: tableQuery.sortBy,
          sortOrder: tableQuery.sortOrder,
          search: tableQuery.search,
          zoneId: getStringFilter(tableQuery, 'zoneId'),
          severity: rawSeverity && isAlertSeverity(rawSeverity) ? rawSeverity : undefined,
          status: rawStatus && isAlertStatusFilter(rawStatus) ? rawStatus : undefined,
        },
        signal,
      );
    },
    [],
  );

  const serverConfig = useMemo<DataTableServerConfig<Alert>>(
    () => ({
      loadPage: loadAlerts,
      query,
      onQueryChange: setQuery,
      refreshKey,
    }),
    [loadAlerts, query, refreshKey],
  );

  const rowActions = useMemo<TableRowAction<Alert>[]>(
    () => [
      {
        id: 'acknowledge',
        label: 'Acknowledge',
        hidden: (alert) => alert.status !== 'pending',
        onClick: (alert) => setPendingAction({ alert, kind: 'acknowledge' }),
      },
      {
        id: 'resolve',
        label: 'Resolve',
        hidden: (alert) => alert.status === 'resolved',
        onClick: (alert) => setPendingAction({ alert, kind: 'resolve' }),
      },
    ],
    [],
  );

  async function handleConfirmAction() {
    if (!pendingAction) return;
    setIsUpdating(true);

    const { alert, kind } = pendingAction;

    try {
      if (kind === 'acknowledge') {
        await acknowledgeEnterpriseAlert(alert.id);
        showToast({ type: 'success', message: `Alert ${alert.id} acknowledged.` });
      } else {
        await resolveEnterpriseAlert(alert.id);
        showToast({ type: 'success', message: `Alert ${alert.id} resolved.` });
      }
      setPendingAction(null);
      setRefreshKey((current) => current + 1);
    } catch (err: unknown) {
      const message =
        err instanceof Error ? err.message : 'Unable to update alert status.';
      showToast({ type: 'error', message });
    } finally {
      setIsUpdating(false);
    }
  }

  return (
    <section className="space-y-6">
      <PageHeader
        title="Enterprise Alerts"
        subtitle="Cross-zone operational alerts, severity triage, and resolution workflow."
        actions={
          <Link
            to="/enterprise/dashboard"
            className="inline-flex items-center rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] px-3.5 py-2 text-sm font-medium text-[var(--text-primary)] transition hover:bg-[var(--bg-card-hover)]"
          >
            Back to Dashboard
          </Link>
        }
      />

      <DataTable<Alert>
        columns={ALERT_COLUMNS}
        zoneColumn={ZONE_COLUMN}
        zoneFilter={zoneFilter}
        filters={[SEVERITY_FILTER, STATUS_FILTER]}
        searchPlaceholder="Search alerts by ID, title, message, zone, or meter..."
        getRowId={(alert) => alert.id}
        rowActions={rowActions}
        server={serverConfig}
        emptyTitle="No alerts found"
        emptyDescription="Try adjusting your zone, severity, status filter, or search query."
      />

      <ConfirmDialog
        isOpen={pendingAction !== null}
        onClose={() => {
          if (!isUpdating) setPendingAction(null);
        }}
        onConfirm={() => void handleConfirmAction()}
        title={pendingAction?.kind === 'acknowledge' ? 'Acknowledge alert' : 'Resolve alert'}
        message={
          pendingAction
            ? pendingAction.kind === 'acknowledge'
              ? `Acknowledge "${pendingAction.alert.title}" (${pendingAction.alert.id})?`
              : `Mark "${pendingAction.alert.title}" (${pendingAction.alert.id}) as resolved?`
            : ''
        }
        confirmLabel={pendingAction?.kind === 'acknowledge' ? 'Acknowledge' : 'Resolve'}
        isLoading={isUpdating}
      />
    </section>
  );
}
