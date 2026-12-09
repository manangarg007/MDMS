import { useTranslation } from 'react-i18next';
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
  label: 'table.headers.severity',
  options: [
    { label: 'Critical', labelKey: 'common.critical', value: 'critical' },
    { label: 'Warning', labelKey: 'common.warning', value: 'warning' },
    { label: 'Info', labelKey: 'common.info', value: 'info' },
  ],
};

const STATUS_FILTER: DataTableFilter<AlertTableRow> = {
  key: 'status',
  accessorKey: 'status',
  label: 'table.headers.status',
  options: [
    { label: 'Open', labelKey: 'common.open', value: 'open' },
    { label: 'Pending', labelKey: 'common.pending', value: 'pending' },
    { label: 'Acknowledged', labelKey: 'common.acknowledged', value: 'acknowledged' },
    { label: 'Resolved', labelKey: 'common.resolved', value: 'resolved' },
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
  { key: 'code', accessorKey: 'code', header: 'columns.alertId', sortable: true },
  {
    key: 'title',
    accessorKey: 'title',
    header: 'columns.alert',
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
    header: 'columns.meter',
    render: (alert) => alert.meterNumber ?? alert.meterId ?? '—',
  },
  { key: 'consumptionValue', header: 'columns.consumptionKwh', accessorKey: 'consumptionValue' },
  { key: 'thresholdValue', header: 'columns.thresholdKwh', accessorKey: 'thresholdValue' },
  {
    key: 'severity',
    accessorKey: 'severity',
    header: 'table.headers.severity',
    sortable: true,
    render: (alert) => <StatusBadge status={alert.severity} size="sm" />,
  },
  {
    key: 'status',
    accessorKey: 'status',
    header: 'table.headers.status',
    sortable: true,
    render: (alert) => <StatusBadge status={alert.status} size="sm" />,
  },
  {
    key: 'createdAtUtc',
    accessorKey: 'createdAt',
    header: 'columns.created',
    sortable: true,
    render: (alert) => formatDateTime(alert.createdAt),
  },
];

const ZONE_COLUMN: TableColumn<AlertTableRow> = {
  key: 'zoneName',
  accessorKey: 'zoneName',
  header: 'table.headers.zone',
  sortable: true,
  render: (alert) => alert.zoneName ?? alert.zoneId,
};

export default function EnterpriseAlertsPage() {
  const { t } = useTranslation();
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
      label: 'table.headers.zone',
      placeholder: 'common.allZones',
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
        label: 'buttons.acknowledge',
        hidden: (alert) => alert.status !== 'pending' && alert.status !== 'open',
        onClick: (alert) => setPendingAction({ alert, kind: 'acknowledge' }),
      },
      {
        id: 'resolve',
        label: 'buttons.resolve',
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
        await setAlertStatus(alert.id, 'acknowledged', 'Acknowledged by enterprise administrator.', alert.concurrencyToken);
        showToast({ type: 'success', message: `Alert ${alert.id} acknowledged.` });
      } else {
        await setAlertStatus(alert.id, 'resolved', 'Resolved by enterprise administrator.', alert.concurrencyToken);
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
        title={t('pageTitles.enterpriseAlerts')}
        subtitle="Cross-zone operational alerts, severity triage, and resolution workflow."
        actions={
          <Link
            to="/enterprise/dashboard"
            className="inline-flex items-center rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] px-3.5 py-2 text-sm font-medium text-[var(--text-primary)] transition hover:bg-[var(--bg-card-hover)]"
          >
            {t('actions.backToDashboard')}
          </Link>
        }
      />

      <DataTable<AlertTableRow>
        columns={ALERT_COLUMNS}
        zoneColumn={ZONE_COLUMN}
        zoneFilter={zoneFilter}
        filters={[SEVERITY_FILTER, STATUS_FILTER]}
        searchPlaceholder={t('common.searchEnterpriseAlerts')}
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
        confirmLabel={pendingAction?.kind === 'acknowledge' ? t('buttons.acknowledge') : t('buttons.resolve')}
        isLoading={isUpdating}
      />
    </section>
  );
}
