import { useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  ConfirmDialog,
  DataTable,
  PageHeader,
  StatusBadge,
  useToast,
} from '../../../shared/components';
import type { DataTableFilter } from '../../../shared/components';
import { loadEnterpriseAlertsPage, setAlertStatus, type AlertTableRow } from '../../../services/api/alertsApi';
import { getZones } from '../../../services/api/zonesApi';
import type { ZoneDto } from '../../../services/api/contracts';
import { useServerTable } from '../../../shared/hooks/useServerTable';
import type { TableColumn, TableRowAction } from '../../../shared/types';

type AlertActionKind = 'acknowledge' | 'resolve';

interface PendingAlertAction {
  alert: AlertTableRow;
  kind: AlertActionKind;
}

const SEVERITY_FILTER: DataTableFilter<AlertTableRow> = {
  key: 'severity',
  accessorKey: 'severity',
  label: 'Severity',
  options: [
    { label: 'Critical', value: 'critical' },
    { label: 'Warning', value: 'warning' },
    { label: 'Info', value: 'info' },
  ],
};

const STATUS_FILTER: DataTableFilter<AlertTableRow> = {
  key: 'status',
  accessorKey: 'status',
  label: 'Status',
  options: [
    { label: 'Pending', value: 'pending' },
    { label: 'Acknowledged', value: 'acknowledged' },
    { label: 'Resolved', value: 'resolved' },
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

const ALERT_COLUMNS: TableColumn<AlertTableRow>[] = [
  { key: 'code', accessorKey: 'code', header: 'Alert ID', sortable: true },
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
    key: 'createdAtUtc',
    accessorKey: 'createdAt',
    header: 'Created',
    sortable: true,
    render: (alert) => formatDateTime(alert.createdAt),
  },
];

const ZONE_COLUMN: TableColumn<AlertTableRow> = {
  key: 'zoneName',
  accessorKey: 'zoneName',
  header: 'Zone',
  sortable: true,
  render: (alert) => alert.zoneName ?? alert.zoneId,
};

export default function EnterpriseAlertsPage() {
  const { showToast } = useToast();

  const [zones, setZones] = useState<ZoneDto[]>([]);
  const table = useServerTable(loadEnterpriseAlertsPage, { sortField: 'createdAtUtc', sortOrder: 'desc' });

  const [pendingAction, setPendingAction] = useState<PendingAlertAction | null>(null);
  const [isUpdating, setIsUpdating] = useState(false);

  useEffect(() => {
    const controller = new AbortController();
    async function loadZones() {
      try {
        const items: ZoneDto[] = [];
        let page = 1;
        while (true) {
          const result = await getZones({ page, pageSize: 100, sortBy: 'name' }, controller.signal);
          items.push(...result.items);
          if (page >= result.totalPages || result.items.length === 0) break;
          page += 1;
        }
        if (!controller.signal.aborted) setZones(items);
      } catch (error: unknown) {
        if (controller.signal.aborted) return;
        showToast({ type: 'error', message: error instanceof Error ? error.message : 'Unable to load zones.' });
      }
    }

    void loadZones();
    return () => controller.abort();
  }, [showToast]);

  const zoneFilter = useMemo<DataTableFilter<AlertTableRow>>(
    () => ({
      key: 'zoneId',
      accessorKey: 'zoneId',
      label: 'Zone',
      placeholder: 'All zones',
      options: zones.map((zone) => ({
        label: `${zone.name} (${zone.id})`,
        value: zone.id,
      })),
    }),
    [zones],
  );

  const rowActions = useMemo<TableRowAction<AlertTableRow>[]>(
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
        await setAlertStatus(alert.id, 'acknowledged');
        showToast({ type: 'success', message: `Alert ${alert.id} acknowledged.` });
      } else {
        await setAlertStatus(alert.id, 'resolved');
        showToast({ type: 'success', message: `Alert ${alert.id} resolved.` });
      }
      setPendingAction(null);
      table.reload();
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

      <DataTable<AlertTableRow>
        columns={ALERT_COLUMNS}
        zoneColumn={ZONE_COLUMN}
        zoneFilter={zoneFilter}
        filters={[SEVERITY_FILTER, STATUS_FILTER]}
        searchPlaceholder="Search by alert code, title, message, zone, or meter"
        getRowId={(alert) => alert.id}
        rowActions={rowActions}
        server={table.server}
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
