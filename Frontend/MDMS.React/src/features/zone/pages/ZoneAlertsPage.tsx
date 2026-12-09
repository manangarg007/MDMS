import { useTranslation } from 'react-i18next';
import { useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import {
  DataTable,
  Modal,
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
    key: 'ruleType',
    accessorKey: 'ruleType',
    header: 'columns.alertType',
    sortable: true,
    render: (alert) => alert.ruleType ?? alert.title,
  },
  {
    key: 'meterNumber',
    accessorKey: 'meterNumber',
    header: 'columns.meter',
    render: (alert) => alert.meterNumber ?? alert.meterId ?? '—',
  },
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
    header: 'columns.time',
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
  const navigate = useNavigate();
  const zoneName = useZoneDisplayName(user?.zoneId, user?.zoneName);
  const table = useServerTable(loadZoneAlertsPage, { sortField: 'createdAtUtc', sortOrder: 'desc' });
  const [pendingAction, setPendingAction] = useState<PendingAlertAction | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const [isSaving, setIsSaving] = useState(false);
  const [note, setNote] = useState('');
  const [activeTab, setActiveTab] = useState<'all' | 'critical' | 'warning' | 'resolved'>('all');

  const rowActions = useMemo<TableRowAction<AlertTableRow>[]>(() => [
    {
      id: 'acknowledge',
      label: 'buttons.acknowledge',
      hidden: (alert) => alert.status !== 'pending' && alert.status !== 'open',
      onClick: (alert) => {
        setActionError(null);
        setNote('');
        setPendingAction({ alert, status: 'acknowledged' });
      },
    },
    {
      id: 'resolve',
      label: 'buttons.resolve',
      hidden: (alert) => alert.status === 'resolved',
      onClick: (alert) => {
        setActionError(null);
        setNote('');
        setPendingAction({ alert, status: 'resolved' });
      },
    },
  ], []);

  async function handleConfirmAction() {
    if (!pendingAction) return;
    setIsSaving(true);
    setActionError(null);
    try {
      const trimmedNote = note.trim();
      if (!trimmedNote) {
        setActionError('A note is required.');
        return;
      }
      await setAlertStatus(pendingAction.alert.id, pendingAction.status, trimmedNote, pendingAction.alert.concurrencyToken);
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
        onRowClick={(alert) => {
          if (alert.meterId) navigate(`/zone/meters/${encodeURIComponent(alert.meterId)}`);
        }}
        filterSlot={(
          <div className="flex flex-wrap gap-2" role="tablist" aria-label="Alert status tabs">
            {(['all', 'critical', 'warning', 'resolved'] as const).map((tab) => (
              <button
                key={tab}
                type="button"
                role="tab"
                aria-selected={activeTab === tab}
                onClick={() => {
                  setActiveTab(tab);
                  if (tab === 'all') {
                    table.setFilters({});
                  } else if (tab === 'resolved') {
                    table.setFilters({ status: 'resolved' });
                  } else {
                    table.setFilters({ severity: tab, status: undefined });
                  }
                }}
                className={`rounded-full px-3 py-1.5 text-xs font-semibold transition focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--focus-ring)] ${activeTab === tab ? 'bg-[var(--accent)] text-white' : 'border border-[var(--border-subtle)] text-[var(--text-secondary)] hover:bg-[var(--bg-subtle)]'}`}
              >
                {tab[0].toUpperCase() + tab.slice(1)}
              </button>
            ))}
          </div>
        )}
        server={table.server}
      />

      <Modal
        isOpen={pendingAction !== null}
        onClose={() => {
          if (!isSaving) {
            setPendingAction(null);
            setActionError(null);
          }
        }}
        title={`${pendingAction?.status === 'acknowledged' ? 'Acknowledge' : 'Resolve'} alert?`}
        description={pendingAction ? `Add a note before you ${nextStatusLabel} this alert.` : undefined}
        footer={(
          <>
            <button type="button" disabled={isSaving} onClick={() => setPendingAction(null)} className="rounded-lg border border-[var(--border-default)] px-4 py-2 text-sm font-semibold">{t('buttons.cancel')}</button>
            <button type="button" disabled={isSaving || !note.trim()} onClick={() => void handleConfirmAction()} className="rounded-lg bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-white disabled:opacity-50">
              {isSaving ? t('common.working') : (pendingAction?.status === 'acknowledged' ? t('buttons.acknowledge') : t('buttons.resolve'))}
            </button>
          </>
        )}
      >
        <div className="space-y-3">
          <p className="text-sm text-[var(--text-secondary)]">{pendingAction ? `Update “${pendingAction.alert.title}” for ${pendingAction.alert.meterNumber ?? 'this meter'}.` : ''}</p>
          <label htmlFor="alert-transition-note" className="block text-sm font-semibold text-[var(--text-primary)]">Note <span aria-hidden="true">*</span></label>
          <textarea id="alert-transition-note" value={note} onChange={(event) => setNote(event.target.value)} maxLength={2000} required rows={4} autoFocus className="w-full rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] p-3 text-sm text-[var(--text-primary)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--focus-ring)]" />
          {actionError ? <p role="alert" className="text-sm text-[var(--status-danger-text)]">{actionError}</p> : null}
        </div>
      </Modal>
    </section>
  );
}
