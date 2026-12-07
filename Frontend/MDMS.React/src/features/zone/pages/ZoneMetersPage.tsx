import { useTranslation } from 'react-i18next';
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import type { FormEvent } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import {
  ConfirmDialog,
  DataTable,
  Modal,
  PageHeader,
  StatusBadge,
} from '../../../shared/components';
import type {
  DataTableFilter,
  DataTableServerConfig,
} from '../../../shared/components';
import type {
  Meter,
  MeterStatus,
  TableColumn,
  TableRowAction,
  TariffCategory,
  User,
} from '../../../shared/types';
import { useServerTable } from '../../../shared/hooks/useServerTable';
import { useFormSubmit } from '../../../shared/hooks/useFormSubmit';
import { CsvImportDialog } from '../../../shared/components/CsvImportDialog';
import { useToast } from '../../../shared/components/toast/useToast';
import { numberRange, required } from '../../../shared/utils/validators';
import { formatNumber } from '../../../shared/utils/localeFormatting';
import { downloadCsv, toCsv, type CsvColumn } from '../../../shared/utils/csv';
import type { MeterDto } from '../../../services/api/contracts';
import { bulkDeactivateMeters, exportMeters, importMeterCsv, validateMeterImport } from '../../../services/api/metersApi';
import { ApiClientError } from '../../../services/http';
import { useAuth } from '../../auth/AuthContext';
import { useZoneDisplayName } from '../hooks/useZoneDisplayName';
import {
  meterService,
} from '../services';
import type { MeterInput } from '../services/meterService';

type MeterActionKind = 'deactivate' | 'activate';

interface MeterFormValues {
  meterNumber: string;
  ownerId: string;
  address: string;
  installedDate: string;
  tariffCategory: TariffCategory;
  lastReading: string;
}

type MeterFormField = keyof MeterFormValues;

interface PendingMeterAction {
  meter: Meter;
  kind: MeterActionKind;
}

const EMPTY_METER_FORM: MeterFormValues = {
  meterNumber: '',
  ownerId: '',
  address: '',
  installedDate: '',
  tariffCategory: 'residential',
  lastReading: '0',
};

const STATUS_FILTER: DataTableFilter<Meter> = {
  key: 'status',
  accessorKey: 'status',
  label: 'table.headers.status',
  options: [
    { label: 'Active', labelKey: 'common.active', value: 'active' },
    { label: 'Inactive', labelKey: 'common.inactive', value: 'deactivated' },
  ],
};

const METER_COLUMNS: TableColumn<Meter>[] = [
  {
    key: 'code',
    accessorKey: 'meterCode',
    header: 'table.headers.meterId',
    sortable: true,
    render: (meter) => {
      const code = meter.meterCode ?? (meter as Meter & { code?: string }).code;
      return code
        ?? (/^M\d+$/.test(meter.id) ? meter.id : /^M\d+$/.test(meter.meterNumber) ? meter.meterNumber : meter.id);
    },
  },
  { key: 'meterNumber', accessorKey: 'meterNumber', header: 'table.headers.meterNumber', sortable: true },
  { key: 'ownerName', accessorKey: 'ownerName', header: 'table.headers.owner', sortable: true },
  {
    key: 'lastReading',
    accessorKey: 'lastReading',
    header: 'table.headers.lastReading',
    sortable: true,
    align: 'right',
    render: (meter) => `${formatNumber(meter.lastReading)} kWh`,
  },
  {
    key: 'status',
    accessorKey: 'status',
    header: 'table.headers.status',
    sortable: true,
    render: (meter) => (
      <StatusBadge
        status={meter.status === 'deactivated' ? 'inactive' : meter.status}
      />
    ),
  },
];

const METER_IMPORT_COLUMNS = [
  'meterNumber', 'ownerId', 'address', 'installedDate', 'tariffCategory', 'lastReading', 'status',
] as const;

const CSV_COLUMNS: readonly CsvColumn<MeterDto>[] = [
  { header: 'Meter ID', value: (meter) => meter.code },
  { header: 'Meter number', value: (meter) => meter.meterNumber },
  { header: 'Owner', value: (meter) => meter.ownerName },
  { header: 'Last reading (kWh)', value: (meter) => meter.lastReading },
  { header: 'Status', value: (meter) => meter.status === 'Deactivated' ? 'Inactive' : meter.status },
];

function isTariffCategory(value: string): value is TariffCategory {
  return value === 'residential' || value === 'commercial' || value === 'industrial';
}

function createFormValues(meter?: Meter): MeterFormValues {
  if (!meter) return { ...EMPTY_METER_FORM };
  return {
    meterNumber: meter.meterNumber,
    ownerId: meter.ownerId,
    address: meter.address ?? '',
    installedDate: meter.installedDate,
    tariffCategory: meter.tariffCategory,
    lastReading: String(meter.lastReading),
  };
}

export default function ZoneMetersPage() {
  const { t } = useTranslation();
  const [searchParams, setSearchParams] = useSearchParams();
  const navigate = useNavigate();
  const { user: sessionUser } = useAuth();
  const zoneName = useZoneDisplayName(sessionUser?.zoneId, sessionUser?.zoneName);
  const sessionReady = sessionUser?.role === 'zone' && Boolean(sessionUser.zoneId);
  const zoneId = sessionUser?.role === 'zone' && sessionUser.zoneId
    ? sessionUser.zoneId
    : '__zone_session_missing__';
  const table = useServerTable<Meter>('/meters', {
    pageSize: 10,
    sortField: 'meterNumber',
    sortOrder: 'asc',
    scope: { zoneId },
  });
  const [isImportOpen, setIsImportOpen] = useState(false);
  const [isExporting, setIsExporting] = useState(false);
  const [selection, setSelection] = useState<{ pageKey: string; ids: string[] } | null>(null);
  const [pendingBulkIds, setPendingBulkIds] = useState<string[] | null>(null);
  const [isBulkSaving, setIsBulkSaving] = useState(false);
  const [tableRevision, setTableRevision] = useState(0);
  const [isFormOpen, setIsFormOpen] = useState(false);
  const [editingMeter, setEditingMeter] = useState<Meter | null>(null);
  const [formValues, setFormValues] = useState<MeterFormValues>(() => createFormValues());
  const [fieldErrors, setFieldErrors] = useState<Partial<Record<MeterFormField, string>>>({});
  const [statusOverrides, setStatusOverrides] = useState<Record<string, MeterStatus>>({});
  const [customerState, setCustomerState] = useState<{
    zoneId: string;
    customers: Pick<User, 'id' | 'name'>[];
    error: string | null;
  }>({ zoneId: '', customers: [], error: null });
  const customers = customerState.zoneId === zoneId ? customerState.customers : [];
  const customerError = customerState.zoneId === zoneId ? customerState.error : null;
  const autoOpenAdd = sessionReady && searchParams.get('action') === 'add';
  const [pendingAction, setPendingAction] = useState<PendingMeterAction | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);
  const [isActionLoading, setIsActionLoading] = useState(false);
  const { showToast } = useToast();
  const selectedStatus = typeof table.filters.status === 'string' ? table.filters.status : '';
  const displayedMeters = useMemo(
    () => table.data
      .map((meter) => {
        const normalizedStatus = (statusOverrides[meter.id] ?? meter.status).toLowerCase() as MeterStatus;
        return { ...meter, status: normalizedStatus };
      })
      .filter((meter) => !selectedStatus || meter.status === selectedStatus),
    [selectedStatus, statusOverrides, table.data],
  );
  const removedByStatusChange = useMemo(
    () => table.data.filter((meter) => {
      const overriddenStatus = statusOverrides[meter.id];
      return Boolean(
        selectedStatus
        && overriddenStatus
        && meter.status === selectedStatus
        && overriddenStatus !== selectedStatus,
      );
    }).length,
    [selectedStatus, statusOverrides, table.data],
  );
  const serverConfig = useMemo<DataTableServerConfig<Meter>>(() => ({
    query: {
      page: table.page,
      limit: table.pageSize,
      sortBy: table.sortField,
      sortOrder: table.sortOrder,
      search: table.search,
      filters: table.filters,
    },
    onQueryChange: (query) => {
      setSelection(null);
      table.setQuery({
        page: query.page,
        pageSize: query.limit,
        sortField: query.sortBy,
        sortOrder: query.sortOrder,
        search: query.search,
        filters: query.filters,
      });
    },
    result: {
      data: displayedMeters,
      total: Math.max(0, table.total - removedByStatusChange),
      loading: sessionReady && table.loading,
      error: sessionReady ? table.error : 'A zone-admin session is required to manage meters.',
    },
  }), [displayedMeters, removedByStatusChange, sessionReady, table]);

  const pageKey = JSON.stringify([zoneId, serverConfig.query]);
  const selectedIds = !table.loading && !table.error && selection?.pageKey === pageKey
    ? selection.ids.filter((id) => displayedMeters.some((meter) => meter.id === id))
    : [];

  useEffect(() => {
    if (!sessionReady) return undefined;
    const controller = new AbortController();
    meterService.getCustomers(zoneId, controller.signal)
      .then((items) => setCustomerState({
        zoneId,
        customers: items.map(({ id, name }) => ({ id, name })),
        error: null,
      }))
      .catch((error: unknown) => {
        if (!controller.signal.aborted) {
          setCustomerState({
            zoneId,
            customers: [],
            error: error instanceof Error ? error.message : 'Unable to load zone customers.',
          });
        }
      });
    return () => controller.abort();
  }, [sessionReady, zoneId]);

  const processedRevision = useRef(0);
  const tableFilters = table.filters;
  const setTableFilters = table.setFilters;
  useEffect(() => {
    if (tableRevision <= processedRevision.current) return;
    processedRevision.current = tableRevision;
    setTableFilters({ ...tableFilters });
  }, [setTableFilters, tableFilters, tableRevision]);

  const persistMeter = useCallback(async (input: MeterInput) => {
    if (!sessionReady || !sessionUser?.id) throw new Error('Your zone-admin session is not ready.');
    try {
      if (editingMeter) {
        await meterService.update(zoneId, sessionUser.id, editingMeter.id, { ...input, concurrencyToken: editingMeter.concurrencyToken });
      } else {
        await meterService.create(zoneId, sessionUser.id, input);
      }
    } catch (error: unknown) {
      if (error instanceof ApiClientError && error.fieldErrors) {
        const serverFieldErrors: Partial<Record<MeterFormField, string>> = {};
        for (const field of ['meterNumber', 'ownerId', 'address', 'installedDate', 'tariffCategory', 'lastReading'] as const) {
          const message = error.fieldErrors[field];
          if (message) serverFieldErrors[field] = message;
        }
        if (Object.keys(serverFieldErrors).length > 0) {
          setFieldErrors(serverFieldErrors);
        }
      }
      throw error;
    }
  }, [editingMeter, sessionReady, sessionUser, zoneId]);
  const { isSaving, submit } = useFormSubmit(persistMeter, {
    successMessage: editingMeter ? 'Meter updated successfully.' : 'Meter created successfully.',
  });

  const openAddMeter = useCallback(() => {
    if (!sessionReady) return;
    setEditingMeter(null);
    setFormValues(createFormValues());
    setFieldErrors({});
    setIsFormOpen(true);
  }, [sessionReady]);

  const openEditMeter = useCallback((meter: Meter) => {
    setEditingMeter(meter);
    setFormValues(createFormValues(meter));
    setFieldErrors({});
    setIsFormOpen(true);
  }, []);

  const closeForm = useCallback(() => {
    if (isSaving) return;
    setIsFormOpen(false);
    setEditingMeter(null);
    setFieldErrors({});
    if (searchParams.has('action')) {
      const nextSearchParams = new URLSearchParams(searchParams);
      nextSearchParams.delete('action');
      setSearchParams(nextSearchParams, { replace: true });
    }
  }, [isSaving, searchParams, setSearchParams]);

  const rowActions = useMemo<TableRowAction<Meter>[]>(() => [
    {
      id: 'view-details',
      label: 'buttons.viewDetails',
      onClick: (meter) => navigate(`/zone/meters/${encodeURIComponent(meter.id)}?zoneId=${encodeURIComponent(zoneId)}`),
    },
    {
      id: 'edit',
      label: 'actions.editMeter',
      onClick: openEditMeter,
    },
    {
      id: 'deactivate',
      label: 'actions.deactivateMeter',
      hidden: (meter) => meter.status === 'deactivated',
      onClick: (meter) => {
        setActionError(null);
        setPendingAction({ meter, kind: 'deactivate' });
      },
    },
    {
      id: 'activate',
      label: 'actions.activateMeter',
      hidden: (meter) => meter.status !== 'deactivated',
      onClick: (meter) => {
        setActionError(null);
        setPendingAction({ meter, kind: 'activate' });
      },
    },
  ], [navigate, openEditMeter, zoneId]);

  async function handleSaveMeter(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const nextErrors: Partial<Record<MeterFormField, string>> = {
      meterNumber: required(formValues.meterNumber, 'Meter number'),
      ownerId: required(formValues.ownerId, 'Customer'),
      installedDate: required(formValues.installedDate, 'Installed date'),
      lastReading: required(formValues.lastReading, 'Last reading')
        ?? numberRange(formValues.lastReading, 0, Number.MAX_SAFE_INTEGER, 'Last reading'),
    };
    setFieldErrors(nextErrors);
    if (Object.values(nextErrors).some(Boolean)) return;

    const input: MeterInput = {
      meterNumber: formValues.meterNumber.trim(),
      ownerId: formValues.ownerId,
      address: formValues.address.trim() || undefined,
      installedDate: formValues.installedDate,
      tariffCategory: formValues.tariffCategory,
      lastReading: Number(formValues.lastReading),
    };
    if (await submit(input)) {
      setIsFormOpen(false);
      setEditingMeter(null);
      setTableRevision((revision) => revision + 1);
    }
  }

  async function handleConfirmAction() {
    if (!pendingAction) return;
    setIsActionLoading(true);
    setActionError(null);
    try {
      if (!sessionUser?.id || !sessionReady) throw new Error('Your zone-admin session is not ready.');
      const nextStatus: MeterStatus = pendingAction.kind === 'activate'
        ? 'active'
        : 'deactivated';
      const updatedMeter = await meterService.setStatus(
        zoneId,
        sessionUser.id,
        pendingAction.meter.id,
        nextStatus,
        pendingAction.meter.concurrencyToken,
      );
      setStatusOverrides((current) => ({ ...current, [updatedMeter.id]: updatedMeter.status }));
      setPendingAction(null);
      showToast({
        type: 'success',
        message: `Meter ${updatedMeter.status === 'active' ? 'activated' : 'deactivated'} successfully.`,
      });
    } catch (error: unknown) {
      const message = error instanceof Error ? error.message : 'Unable to update the meter.';
      setActionError(message);
      showToast({ type: 'error', message });
    } finally {
      setIsActionLoading(false);
    }
  }

  async function handleBulkDeactivate() {
    if (!pendingBulkIds?.length || !sessionReady || isBulkSaving) return;
    setIsBulkSaving(true);
    try {
      const result = await bulkDeactivateMeters(pendingBulkIds);
      setStatusOverrides((current) => {
        const overrides = { ...current };
        for (const id of pendingBulkIds) overrides[id] = 'deactivated';
        return overrides;
      });
      setSelection(null);
      setPendingBulkIds(null);
      setTableRevision((revision) => revision + 1);
      showToast({
        type: 'success',
        message: t('toast.bulkDeactivateSummary', { deactivated: result.deactivatedCount, skipped: result.skippedCount }),
      });
    } catch (error: unknown) {
      showToast({
        type: 'error',
        message: error instanceof Error ? error.message : 'Unable to deactivate the selected meters.',
      });
    } finally {
      setIsBulkSaving(false);
    }
  }

  async function handleExport() {
    if (!sessionReady || isExporting) return;
    setIsExporting(true);
    try {
      const meters = await exportMeters(serverConfig.query, zoneId);
      const now = new Date();
      const year = now.getFullYear();
      const month = String(now.getMonth() + 1).padStart(2, '0');
      const day = String(now.getDate()).padStart(2, '0');
      downloadCsv(`meters-${year}-${month}-${day}.csv`, toCsv(meters, CSV_COLUMNS));
      showToast({ type: 'success', message: `Exported ${meters.length} meter records.` });
    } catch (error: unknown) {
      showToast({
        type: 'error',
        message: error instanceof Error ? error.message : 'Unable to export meters.',
      });
    } finally {
      setIsExporting(false);
    }
  }

  const pendingActionTitle = pendingAction?.kind === 'deactivate'
    ? 'Deactivate meter?'
    : 'Activate meter?';
  const pendingActionMessage = pendingAction?.kind === 'deactivate'
    ? `Deactivate ${pendingAction.meter.meterNumber}? It will no longer be treated as active.`
    : `Activate ${pendingAction?.meter.meterNumber ?? 'this meter'}?`;

  return (
    <section className="space-y-6">
      <PageHeader
        title={t('pageTitles.zoneMeterManagement')}
        subtitle={`Manage meters assigned to ${zoneName ?? 'your zone'}.`}
        actions={(
          <div className="flex flex-wrap items-center gap-2">
            <button
              type="button"
              onClick={() => setIsImportOpen(true)}
              disabled={!sessionReady}
              className="rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] px-4 py-2 text-sm font-semibold text-[var(--text-primary)] hover:bg-[var(--bg-card-hover)] disabled:opacity-50"
            >
              {t('buttons.importCsv')}
            </button>
            <details className="relative z-10">
              <summary className="cursor-pointer rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] px-4 py-2 text-sm font-semibold text-[var(--text-primary)]">
                {t('actions.bulkOperations')}
              </summary>
              <div className="absolute right-0 mt-1 min-w-full rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-card)] p-1 shadow-lg">
                <button
                  type="button"
                  disabled={!sessionReady || selectedIds.length === 0 || isBulkSaving}
                  onClick={(event) => {
                    event.currentTarget.closest('details')?.removeAttribute('open');
                    setPendingBulkIds([...selectedIds]);
                  }}
                  className="w-full rounded-md px-3 py-2 text-left text-sm text-[var(--status-danger-text)] hover:bg-[var(--bg-subtle)] disabled:cursor-not-allowed disabled:opacity-50"
                >
                  {t('buttons.deactivate')}
                </button>
              </div>
            </details>
            <button
              type="button"
              onClick={() => void handleExport()}
              disabled={!sessionReady || isExporting}
              className="rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] px-4 py-2 text-sm font-semibold text-[var(--text-primary)] hover:bg-[var(--bg-card-hover)] disabled:opacity-50"
            >
              {isExporting ? t('actions.exporting') : t('buttons.exportCsv')}
            </button>
            <button
              type="button"
              onClick={openAddMeter}
              disabled={!sessionReady}
              className="inline-flex items-center gap-2 rounded-lg bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-white transition hover:bg-[var(--accent-hover)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--focus-ring)]"
            >
              <span aria-hidden="true">+</span>
              {t('actions.addMeter')}
            </button>
          </div>
        )}
      />

      {!sessionReady ? (
        <p role="alert" className="rounded-lg border border-[var(--status-danger)] bg-[var(--status-danger-soft)] px-4 py-3 text-sm text-[var(--status-danger-text)]">
          A zone-admin session is required to manage meters.
        </p>
      ) : null}

      {actionError ? (
        <p role="alert" className="rounded-lg border border-[var(--status-danger)] bg-[var(--status-danger-soft)] px-4 py-3 text-sm text-[var(--status-danger-text)]">
          {actionError}
        </p>
      ) : null}

      <DataTable
        columns={METER_COLUMNS}
        filters={[STATUS_FILTER]}
        getRowId={(meter) => meter.id}
        selection={sessionReady ? {
          selectedIds,
          onChange: (ids) => setSelection({ pageKey, ids }),
        } : undefined}
        searchPlaceholder={t('common.searchMeters')}
        initialPageSize={10}
        rowActions={rowActions}
        server={serverConfig}
      />

      {isImportOpen && (
        <CsvImportDialog
          title={t('csv.importMeters')}
          templateFilename="meters-template.csv"
          description="Preview and validate meter rows. Use a customer ID from your zone and an installation date in YYYY-MM-DD format."
          columns={METER_IMPORT_COLUMNS}
          validate={validateMeterImport}
          importRows={importMeterCsv}
          onRefresh={() => setTableRevision((revision) => revision + 1)}
          onClose={() => setIsImportOpen(false)}
        />
      )}

      <Modal
        isOpen={isFormOpen || autoOpenAdd}
        onClose={closeForm}
        title={editingMeter ? t('actions.editMeter') : t('actions.addMeter')}
        description={`Meter will be assigned to ${zoneName ?? 'your zone'}.`}
        size="lg"
        footer={(
          <>
            <button
              type="button"
              onClick={closeForm}
              disabled={isSaving}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-4 py-2 text-sm font-medium text-[var(--text-primary)] hover:bg-[var(--bg-subtle)] disabled:opacity-50"
            >
              {t('buttons.cancel')}
            </button>
            <button
              type="submit"
              form="zone-meter-form"
              disabled={isSaving}
              className="rounded-lg bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-white hover:bg-[var(--accent-hover)] disabled:cursor-not-allowed disabled:opacity-50"
            >
              {isSaving ? t('buttons.saving') : editingMeter ? 'Save changes' : 'Add meter'}
            </button>
          </>
        )}
      >
        <form id="zone-meter-form" onSubmit={(event) => void handleSaveMeter(event)} className="grid gap-4 sm:grid-cols-2">
          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            {t('table.headers.meterNumber')}
            <input
              required
              value={formValues.meterNumber}
              onChange={(event) => setFormValues((current) => ({ ...current, meterNumber: event.target.value }))}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            />
            {fieldErrors.meterNumber ? <span role="alert" className="text-xs text-[var(--status-danger-text)]">{fieldErrors.meterNumber}</span> : null}
          </label>
          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            {t('table.headers.customer')}
            <select
              required
              value={formValues.ownerId}
              onChange={(event) => setFormValues((current) => ({ ...current, ownerId: event.target.value }))}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            >
              <option value="">{t('common.selectCustomer')}</option>
              {customers.map((customer) => (
                <option key={customer.id} value={customer.id}>{customer.name} ({customer.id})</option>
              ))}
            </select>
            {customerError ? <span role="alert" className="text-xs text-[var(--status-danger-text)]">{customerError}</span> : null}
            {fieldErrors.ownerId ? <span role="alert" className="text-xs text-[var(--status-danger-text)]">{fieldErrors.ownerId}</span> : null}
          </label>
          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            {t('table.headers.address')}
            <input
              value={formValues.address}
              onChange={(event) => setFormValues((current) => ({ ...current, address: event.target.value }))}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            />
          </label>
          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            {t('forms.installedDate')}
            <input
              required
              type="date"
              value={formValues.installedDate}
              onChange={(event) => setFormValues((current) => ({ ...current, installedDate: event.target.value }))}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            />
            {fieldErrors.installedDate ? <span role="alert" className="text-xs text-[var(--status-danger-text)]">{fieldErrors.installedDate}</span> : null}
          </label>
          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            {t('columns.tariffCategory')}
            <select
              value={formValues.tariffCategory}
              onChange={(event) => {
                const tariffCategory = event.target.value;
                if (isTariffCategory(tariffCategory)) {
                  setFormValues((current) => ({ ...current, tariffCategory }));
                }
              }}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            >
              <option value="residential">{t('forms.residential')}</option>
              <option value="commercial">{t('forms.commercial')}</option>
              <option value="industrial">{t('forms.industrial')}</option>
            </select>
          </label>
          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            {t('columns.lastReadingKwh')}
            <input
              type="number"
              min="0"
              step="any"
              value={formValues.lastReading}
              onChange={(event) => setFormValues((current) => ({ ...current, lastReading: event.target.value }))}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            />
            {fieldErrors.lastReading ? <span role="alert" className="text-xs text-[var(--status-danger-text)]">{fieldErrors.lastReading}</span> : null}
          </label>
        </form>
      </Modal>

      <ConfirmDialog
        isOpen={pendingBulkIds !== null}
        onClose={() => setPendingBulkIds(null)}
        onConfirm={() => void handleBulkDeactivate()}
        title={t('actions.deactivateSelectedMeters')}
        message={pendingBulkIds?.length === 1
          ? 'Deactivate the 1 selected meter? It will be skipped if it is already inactive.'
          : `Deactivate ${pendingBulkIds?.length ?? 0} selected meters? Already inactive meters will be skipped.`}
        confirmLabel={t('buttons.deactivate')}
        tone="danger"
        isLoading={isBulkSaving}
      />

      <ConfirmDialog
        isOpen={pendingAction !== null}
        onClose={() => setPendingAction(null)}
        onConfirm={() => void handleConfirmAction()}
        title={pendingActionTitle}
        message={pendingActionMessage}
        confirmLabel={pendingAction?.kind === 'deactivate' ? t('buttons.deactivate') : t('buttons.activate')}
        tone={pendingAction?.kind === 'activate' ? 'default' : 'danger'}
        isLoading={isActionLoading}
      />
    </section>
  );
}
