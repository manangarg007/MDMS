import { useTranslation } from 'react-i18next';
import { useMemo, useState } from 'react';
import {
  ConfirmDialog,
  DataTable,
  PageHeader,
  StatusBadge,
  useToast,
} from '../../../shared/components';
import type {
  DataTableFilter,
} from '../../../shared/components';
import { useAuth } from '../../auth/AuthContext';
import { useZoneDisplayName } from '../hooks/useZoneDisplayName';
import { loadZoneAlertsPage, setAlertStatus, type AlertTableRow } from '../../../services/api/alertsApi';
import { useServerTable } from '../../../shared/hooks/useServerTable';
import type {
  TableColumn,
  TableRowAction,
} from '../../../shared/types';
interface PendingAlertAction {
  alert: AlertTableRow;
  status: 'acknowledged' | 'resolved';
}

const ALERT_SEVERITY_FILTER: DataTableFilter<AlertTableRow> = {
  key: 'severity',
  accessorKey: 'severity',
  label: 'table.headers.severity',
  options: [
    { label: 'Critical', labelKey: 'common.critical', value: 'critical' },
    { label: 'Warning', labelKey: 'common.warning', value: 'warning' },
    { label: 'Info', labelKey: 'common.info', value: 'info' },
  ],
};

const ALERT_STATUS_FILTER: DataTableFilter<AlertTableRow> = {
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

const ALERT_COLUMNS: TableColumn<AlertTableRow>[] = [
  {
    key: 'title',
    accessorKey: 'title',
    header: 'columns.alert',
    sortable: true,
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
    render: (alert) => <StatusBadge status={alert.severity} />,
  },
  {
    key: 'status',
    accessorKey: 'status',
    header: 'table.headers.status',
    sortable: true,
    render: (alert) => <StatusBadge status={alert.status} />,
  },
  {
    key: 'createdAtUtc',
    accessorKey: 'createdAt',
    header: 'columns.created',
    sortable: true,
    render: (alert) => {
      const date = new Date(alert.createdAt);
      return Number.isNaN(date.getTime()) ? alert.createdAt : date.toLocaleString();
    },
  },
];

export default function ZoneAlertsPage() {
  const { t } = useTranslation();
  const { user } = useAuth();
  const { showToast } = useToast();
  const zoneName = useZoneDisplayName(user?.zoneId, user?.zoneName);
  const table = useServerTable(loadZoneAlertsPage, { sortField: 'createdAtUtc', sortOrder: 'desc' });
  const [pendingAction, setPendingAction] = useState<PendingAlertAction | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const [isSaving, setIsSaving] = useState(false);

  const rowActions = useMemo<TableRowAction<AlertTableRow>[]>(() => [
    {
      id: 'acknowledge',
      label: 'buttons.acknowledge',
      hidden: (alert) => alert.status !== 'pending' && alert.status !== 'open',
      onClick: (alert) => {
        setActionError(null);
        setPendingAction({ alert, status: 'acknowledged' });
      },
    },
    {
      id: 'resolve',
      label: 'buttons.resolve',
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
      await setAlertStatus(pendingAction.alert.id, pendingAction.status, pendingAction.alert.concurrencyToken);
      showToast({ type: 'success', message: `Alert ${pendingAction.alert.code} ${pendingAction.status}.` });
      setPendingAction(null);
      table.reload();
    } catch (error: unknown) {
      const message = error instanceof Error ? error.message : 'Unable to update this alert.';
      setActionError(message);
      showToast({ type: 'error', message });
    } finally {
      setIsSaving(false);
    }
  }

  const nextStatusLabel = pendingAction?.status === 'acknowledged' ? 'acknowledge' : 'resolve';

  return (
    <section className="space-y-6">
      <PageHeader
        title={t('pageTitles.zoneAlerts')}
        subtitle={`Review and update operational alerts for ${zoneName ?? 'your zone'}.`}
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
        searchPlaceholder={t('common.searchAlerts')}
        initialPageSize={10}
        rowActions={rowActions}
        server={table.server}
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
        confirmLabel={pendingAction?.status === 'acknowledged' ? t('buttons.acknowledge') : t('buttons.resolve')}
        tone={pendingAction?.status === 'resolved' ? 'danger' : 'default'}
        isLoading={isSaving}
      />
    </section>
  );
}
