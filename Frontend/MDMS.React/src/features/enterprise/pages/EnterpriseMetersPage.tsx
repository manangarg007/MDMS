import { downsampleChart } from '../../../shared/utils/downsampleChart';
import { useTranslation } from 'react-i18next';
import axios from 'axios';
import { useCallback, useEffect, useMemo, useState } from 'react';
import type { FormEvent } from 'react';
import { Link } from 'react-router-dom';
import {
  Bar,
  BarChart,
  CartesianGrid,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import {
  ChartCard,
  ChartWrapper,
  ConfirmDialog,
  DataTable,
  Modal,
  PageHeader,
  StatusBadge,
  TimeRangeToggle,
  useToast,
} from '../../../shared/components';
import type { DataTableFilter, DataTableServerConfig } from '../../../shared/components';
import { useFormSubmit } from '../../../shared/hooks/useFormSubmit';
import { useServerTable } from '../../../shared/hooks/useServerTable';
import type {
  TableColumn,
  TableRowAction,
  TimeRange,
} from '../../../shared/types';
import { numberRange, required } from '../../../shared/utils/validators';
import { ApiClientError } from '../../../services/http';
import type {
  CustomerDto,
  MeterDto,
  MeterStatus,
  TariffCategory,
  ZoneDto,
} from '../../../services/api/contracts';
import { getCustomers } from '../../../services/api/customersApi';
import { setMeterStatus, updateMeter } from '../../../services/api/metersApi';
import { getZones } from '../../../services/api/zonesApi';
import { getEnterpriseZoneComparison } from '../services';
import type { ZoneComparisonItem } from '../types';

type MeterActionKind = 'deactivate' | 'activate';

interface MeterFormValues {
  meterNumber: string;
  zoneId: string;
  ownerId: string;
  address: string;
  installedDate: string;
  tariffCategory: TariffCategory;
  lastReading: string;
}

type MeterFormField = keyof MeterFormValues;

interface PendingMeterAction {
  meter: MeterDto;
  kind: MeterActionKind;
}

const EMPTY_METER_FORM: MeterFormValues = {
  meterNumber: '',
  zoneId: '',
  ownerId: '',
  address: '',
  installedDate: '',
  tariffCategory: 'Residential',
  lastReading: '0',
};

const STATUS_FILTER: DataTableFilter<MeterDto> = {
  key: 'status',
  accessorKey: 'status',
  label: 'table.headers.status',
  options: [
    { label: 'Active', labelKey: 'common.active', value: 'Active' },
    { label: 'Inactive', labelKey: 'common.inactive', value: 'Deactivated' },
  ],
};

function isTariffCategory(value: string): value is TariffCategory {
  return value === 'Residential' || value === 'Commercial' || value === 'Industrial';
}

function createFormValues(meter?: MeterDto): MeterFormValues {
  if (!meter) return { ...EMPTY_METER_FORM };
  return {
    meterNumber: meter.meterNumber,
    zoneId: meter.zoneId,
    ownerId: meter.ownerId,
    address: meter.address ?? '',
    installedDate: meter.installedDate,
    tariffCategory: meter.tariffCategory,
    lastReading: String(meter.lastReading),
  };
}

const METER_COLUMNS: TableColumn<MeterDto>[] = [
  { key: 'code', accessorKey: 'code', header: 'table.headers.meterId', sortable: true },
  { key: 'meterNumber', accessorKey: 'meterNumber', header: 'table.headers.meterNumber', sortable: true },
  {
    key: 'ownerName',
    accessorKey: 'ownerName',
    header: 'table.headers.owner',
    sortable: true,
    render: (meter) => meter.ownerName || meter.ownerId,
  },
  {
    key: 'lastReading',
    accessorKey: 'lastReading',
    header: 'table.headers.lastReading',
    sortable: true,
    align: 'right',
    render: (meter) => `${meter.lastReading.toLocaleString('en-IN')} kWh`,
  },
  {
    key: 'status',
    accessorKey: 'status',
    header: 'table.headers.status',
    sortable: true,
    render: (meter) => (
      <StatusBadge status={meter.status === 'Deactivated' ? 'inactive' : 'active'} />
    ),
  },
];

const ZONE_COLUMN: TableColumn<MeterDto> = {
  key: 'zoneName',
  accessorKey: 'zoneName',
  header: 'table.headers.zone',
  sortable: true,
  render: (meter) => meter.zoneName || meter.zoneId,
};

export default function EnterpriseMetersPage() {
  const { t } = useTranslation();
  const { showToast } = useToast();
  const table = useServerTable<MeterDto>('/api/meters', {
    pageSize: 10,
    sortField: 'meterNumber',
    sortOrder: 'asc',
  });
  const [refreshKey, setRefreshKey] = useState(0);

  const [zones, setZones] = useState<ZoneDto[]>([]);
  const [customers, setCustomers] = useState<CustomerDto[]>([]);
  const [zoneConsumption, setZoneConsumption] = useState<ZoneComparisonItem[]>([]);
  const [consumptionRange, setConsumptionRange] = useState<TimeRange>('month');
  const [consumptionLoading, setConsumptionLoading] = useState(true);
  const [consumptionError, setConsumptionError] = useState<string | null>(null);

  const [selectedMeter, setSelectedMeter] = useState<MeterDto | null>(null);
  const [editingMeter, setEditingMeter] = useState<MeterDto | null>(null);
  const [formValues, setFormValues] = useState<MeterFormValues>(() => createFormValues());
  const [fieldErrors, setFieldErrors] = useState<Partial<Record<MeterFormField, string>>>({});
  const [pendingAction, setPendingAction] = useState<PendingMeterAction | null>(null);
  const [isActionLoading, setIsActionLoading] = useState(false);

  const { setQuery: setTableQuery } = table;
  useEffect(() => {
    if (refreshKey > 0) {
      setTableQuery({});
    }
  }, [refreshKey, setTableQuery]);

  useEffect(() => {
    const controller = new AbortController();
    let cancelled = false;

    async function loadZones() {
      try {
        const result = await getZones(
          { page: 1, pageSize: 100, sortBy: 'name', sortDirection: 'asc' },
          controller.signal,
        );
        if (!cancelled) {
          setZones([...result.items]);
        }
      } catch (err: unknown) {
        if (cancelled || axios.isCancel(err) || controller.signal.aborted) {
          return;
        }
      }
    }

    void loadZones();

    return () => {
      cancelled = true;
      controller.abort();
    };
  }, []);

  useEffect(() => {
    if (!editingMeter || !formValues.zoneId) {
      return undefined;
    }

    const controller = new AbortController();
    let cancelled = false;

    async function loadCustomersForZone() {
      try {
        const result = await getCustomers(
          { zoneId: formValues.zoneId, page: 1, pageSize: 100, sortBy: 'name', sortDirection: 'asc' },
          controller.signal,
        );
        if (!cancelled) {
          setCustomers([...result.items]);
        }
      } catch (err: unknown) {
        if (cancelled || axios.isCancel(err) || controller.signal.aborted) {
          return;
        }
      }
    }

    void loadCustomersForZone();

    return () => {
      cancelled = true;
      controller.abort();
    };
  }, [editingMeter, formValues.zoneId]);

  useEffect(() => {
    const controller = new AbortController();
    let cancelled = false;

    async function loadZoneConsumption() {
      setConsumptionLoading(true);
      setConsumptionError(null);
      try {
        const result = await getEnterpriseZoneComparison(consumptionRange, controller.signal);
        if (!cancelled) setZoneConsumption(result);
      } catch (err: unknown) {
        if (cancelled || axios.isCancel(err) || controller.signal.aborted) return;
        setConsumptionError(err instanceof Error ? err.message : 'Unable to load zone consumption.');
      } finally {
        if (!cancelled) setConsumptionLoading(false);
      }
    }

    void loadZoneConsumption();
    return () => {
      cancelled = true;
      controller.abort();
    };
  }, [consumptionRange]);

  const zoneFilter = useMemo<DataTableFilter<MeterDto>>(
    () => ({
      key: 'zoneId',
      accessorKey: 'zoneId',
      label: 'table.headers.zone',
      placeholder: 'common.allZones',
      options: zones.map((zone) => ({
        label: `${zone.name} (${zone.code})`,
        value: zone.id,
      })),
    }),
    [zones],
  );

  const openDetailsModal = useCallback((meter: MeterDto) => {
    setSelectedMeter(meter);
  }, []);

  const closeDetailsModal = useCallback(() => {
    setSelectedMeter(null);
  }, []);

  const openEditModal = useCallback((meter: MeterDto) => {
    setEditingMeter(meter);
    setFormValues(createFormValues(meter));
    setFieldErrors({});
  }, []);

  const closeEditModal = useCallback(() => {
    setEditingMeter(null);
    setFieldErrors({});
  }, []);

  const { submit: submitEditMeter, isSaving } = useFormSubmit(
    async () => {
      if (!editingMeter) return;

      const readingNum = Number(formValues.lastReading);

      try {
        await updateMeter(editingMeter.id, {
          meterNumber: formValues.meterNumber.trim(),
          ownerId: formValues.ownerId,
          zoneId: formValues.zoneId,
          address: formValues.address.trim(),
          installedDate: formValues.installedDate,
          tariffCategory: formValues.tariffCategory,
          lastReading: readingNum,
          concurrencyToken: editingMeter.concurrencyToken,
        });

        setEditingMeter(null);
        setRefreshKey((current) => current + 1);
      } catch (err: unknown) {
        if (err instanceof ApiClientError && err.fieldErrors) {
          setFieldErrors(err.fieldErrors as Partial<Record<MeterFormField, string>>);
        }
        throw err;
      }
    },
    {
      successMessage: 'messages.meterUpdated',
      errorMessage: 'Unable to update meter.',
    },
  );

  function handleEditSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!editingMeter) return;

    const errors: Partial<Record<MeterFormField, string>> = {};
    const meterNumberErr = required(formValues.meterNumber, 'Meter number');
    if (meterNumberErr) errors.meterNumber = meterNumberErr;

    const zoneErr = required(formValues.zoneId, 'Zone');
    if (zoneErr) errors.zoneId = zoneErr;

    const ownerErr = required(formValues.ownerId, 'Owner');
    if (ownerErr) errors.ownerId = ownerErr;

    const addressErr = required(formValues.address, 'Address');
    if (addressErr) errors.address = addressErr;

    const installedErr = required(formValues.installedDate, 'Installed date');
    if (installedErr) errors.installedDate = installedErr;

    const readingNum = Number(formValues.lastReading);
    const readingErr = numberRange(readingNum, 0, Number.MAX_SAFE_INTEGER, 'Last reading');
    if (readingErr) errors.lastReading = readingErr;

    if (Object.keys(errors).length > 0) {
      setFieldErrors(errors);
      return;
    }

    setFieldErrors({});
    void submitEditMeter();
  }

  async function handleConfirmAction() {
    if (!pendingAction) return;
    setIsActionLoading(true);

    const { meter, kind } = pendingAction;

    try {
      const nextStatus: MeterStatus = kind === 'activate' ? 'Active' : 'Deactivated';
      await setMeterStatus(meter.id, { status: nextStatus, concurrencyToken: meter.concurrencyToken });
      showToast({
        type: 'success',
        message: `Meter "${meter.meterNumber}" ${kind === 'activate' ? 'activated' : 'deactivated'}.`,
      });
      setPendingAction(null);
      setRefreshKey((current) => current + 1);
    } catch (err: unknown) {
      const message = err instanceof Error ? err.message : 'Unable to update meter status.';
      showToast({ type: 'error', message });
    } finally {
      setIsActionLoading(false);
    }
  }

  const rowActions = useMemo<TableRowAction<MeterDto>[]>(
    () => [
      {
        id: 'details',
        label: 'buttons.viewDetails',
        onClick: openDetailsModal,
      },
      {
        id: 'edit',
        label: 'buttons.edit',
        onClick: openEditModal,
      },
      {
        id: 'deactivate',
        label: 'buttons.deactivate',
        tone: 'danger',
        hidden: (meter) => meter.status === 'Deactivated',
        onClick: (meter) => setPendingAction({ meter, kind: 'deactivate' }),
      },
      {
        id: 'activate',
        label: 'buttons.activate',
        hidden: (meter) => meter.status !== 'Deactivated',
        onClick: (meter) => setPendingAction({ meter, kind: 'activate' }),
      },
    ],
    [openDetailsModal, openEditModal],
  );

  const serverConfig = useMemo<DataTableServerConfig<MeterDto>>(
    () => ({
      query: {
        page: table.page,
        limit: table.pageSize,
        sortBy: table.sortField,
        sortOrder: table.sortOrder,
        search: table.search,
        filters: table.filters,
      },
      onQueryChange: (next) => {
        table.setQuery({
          page: next.page ?? 1,
          pageSize: next.limit ?? 10,
          sortField: next.sortBy,
          sortOrder: next.sortOrder ?? 'asc',
          search: next.search ?? '',
          filters: next.filters ?? {},
        });
      },
      refreshKey,
      result: {
        data: table.data,
        total: table.total,
        loading: table.loading,
        error: table.error,
      },
    }),
    [refreshKey, table],
  );

  const confirmTitle =
    pendingAction?.kind === 'activate' ? 'Activate meter' : 'Deactivate meter';

  const confirmMessage = pendingAction
    ? pendingAction.kind === 'activate'
      ? `Activate meter "${pendingAction.meter.meterNumber}" (${pendingAction.meter.code})?`
      : `Deactivate meter "${pendingAction.meter.meterNumber}" (${pendingAction.meter.code})? It will no longer count as an active meter.`
    : '';

  return (
    <section className="space-y-6">
      <PageHeader
        title={t('navigation.meterManagement')}
        subtitle="Cross-zone smart meter directory and consumption overview."
        actions={
          <Link
            to="/enterprise/zones"
            className="inline-flex items-center rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] px-3.5 py-2 text-sm font-medium text-[var(--text-primary)] transition hover:bg-[var(--bg-card-hover)]"
          >
            {t('actions.manageZones')}
          </Link>
        }
      />

      <ChartCard
        title={t('pageTitles.consumptionByZone')}
        description="Compare energy consumption across all zones for the selected period."
        actions={
          <TimeRangeToggle
            value={consumptionRange}
            onChange={setConsumptionRange}
            ariaLabel="Select consumption comparison period"
          />
        }
      >
        {consumptionLoading ? (
          <p className="py-12 text-center text-sm text-[var(--text-secondary)]" role="status">
            Loading zone consumption…
          </p>
        ) : consumptionError ? (
          <p className="py-12 text-center text-sm text-[var(--status-danger-text)]" role="alert">
            {consumptionError}
          </p>
        ) : zoneConsumption.length === 0 ? (
          <p className="py-12 text-center text-sm text-[var(--text-secondary)]">
            No zone consumption data is available for this period.
          </p>
        ) : (
          <ChartWrapper height={280}>
            {(theme) => (
              <BarChart data={downsampleChart(zoneConsumption, (zone) => zone.consumptionKwh)} margin={{ top: 8, right: 12, left: 8, bottom: 4 }}>
                <CartesianGrid strokeDasharray="3 3" stroke={theme.gridColor} vertical={false} />
                <XAxis dataKey="zoneName" tick={{ fill: theme.axisColor, fontSize: 11 }} axisLine={false} tickLine={false} />
                <YAxis tick={{ fill: theme.axisColor, fontSize: 11 }} axisLine={false} tickLine={false} width={52} />
                <Tooltip
                  contentStyle={theme.tooltipContentStyle}
                  labelStyle={theme.tooltipLabelStyle}
                  itemStyle={theme.tooltipItemStyle}
                  formatter={(value) => [`${Number(value).toLocaleString('en-IN')} kWh`, 'Consumption']}
                />
                <Bar dataKey="consumptionKwh" name="Total consumption" fill="var(--accent)" radius={[5, 5, 0, 0]} />
              </BarChart>
            )}
          </ChartWrapper>
        )}
      </ChartCard>

      <DataTable<MeterDto>
        columns={METER_COLUMNS}
        zoneColumn={ZONE_COLUMN}
        zoneFilter={zoneFilter}
        filters={[STATUS_FILTER]}
        searchPlaceholder={t('common.searchEnterpriseMeters')}
        getRowId={(meter) => meter.id}
        rowActions={rowActions}
        server={serverConfig}
        emptyTitle="No meters found"
        emptyDescription="Try adjusting your zone, status, or search query."
      />

      <Modal
        isOpen={selectedMeter !== null}
        onClose={closeDetailsModal}
        title={selectedMeter ? `Meter ${selectedMeter.meterNumber}` : 'Meter Details'}
        description={selectedMeter ? `Meter ID ${selectedMeter.code}` : undefined}
        size="md"
        footer={
          <button
            type="button"
            onClick={closeDetailsModal}
            className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-4 py-2 text-sm font-medium text-[var(--text-primary)] hover:bg-[var(--bg-subtle)]"
          >
            {t('buttons.close')}
          </button>
        }
      >
        {selectedMeter ? (
          <div className="space-y-5">
            <dl className="grid grid-cols-2 gap-3 rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] p-4 text-sm">
              <div>
                <dt className="text-xs text-[var(--text-muted)]">{t('table.headers.owner')}</dt>
                <dd className="font-medium text-[var(--text-primary)]">
                  {selectedMeter.ownerName || selectedMeter.ownerId}
                </dd>
              </div>
              <div>
                <dt className="text-xs text-[var(--text-muted)]">{t('table.headers.status')}</dt>
                <dd className="mt-0.5">
                  <StatusBadge
                    status={selectedMeter.status === 'Deactivated' ? 'inactive' : 'active'}
                    size="sm"
                  />
                </dd>
              </div>
              <div>
                <dt className="text-xs text-[var(--text-muted)]">{t('columns.tariffCategory')}</dt>
                <dd className="font-medium text-[var(--text-primary)]">
                  {selectedMeter.tariffCategory}
                </dd>
              </div>
              <div>
                <dt className="text-xs text-[var(--text-muted)]">{t('table.headers.lastReading')}</dt>
                <dd className="font-medium text-[var(--text-primary)]">
                  {selectedMeter.lastReading.toLocaleString('en-IN')} kWh
                </dd>
              </div>
              <div className="col-span-2">
                <dt className="text-xs text-[var(--text-muted)]">{t('table.headers.address')}</dt>
                <dd className="text-[var(--text-primary)]">
                  {selectedMeter.address || 'Not specified'}
                </dd>
              </div>
            </dl>
          </div>
        ) : null}
      </Modal>

      <Modal
        isOpen={editingMeter !== null}
        onClose={() => {
          if (!isSaving) closeEditModal();
        }}
        title={t('actions.editMeter')}
        description={
          editingMeter
            ? `Update meter ${editingMeter.meterNumber} (${editingMeter.code}).`
            : undefined
        }
        size="lg"
        footer={
          <>
            <button
              type="button"
              onClick={closeEditModal}
              disabled={isSaving}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-4 py-2 text-sm font-medium text-[var(--text-primary)] hover:bg-[var(--bg-subtle)] disabled:opacity-50"
            >
              {t('buttons.cancel')}
            </button>
            <button
              type="submit"
              form="enterprise-meter-edit-form"
              disabled={isSaving}
              className="rounded-lg bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-white hover:bg-[var(--accent-hover)] disabled:cursor-not-allowed disabled:opacity-50"
            >
              {isSaving ? t('buttons.saving') : t('actions.saveChanges')}
            </button>
          </>
        }
      >
        <form
          id="enterprise-meter-edit-form"
          onSubmit={handleEditSubmit}
          noValidate
          className="grid gap-4 sm:grid-cols-2"
        >
          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            {t('table.headers.meterNumber')}
            <input
              required
              value={formValues.meterNumber}
              onChange={(event) =>
                setFormValues((current) => ({ ...current, meterNumber: event.target.value }))
              }
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            />
            {fieldErrors.meterNumber ? (
              <span className="text-xs text-[var(--status-danger)]">{fieldErrors.meterNumber}</span>
            ) : null}
          </label>

          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            {t('table.headers.zone')}
            <select
              value={formValues.zoneId}
              onChange={(event) =>
                setFormValues((current) => ({ ...current, zoneId: event.target.value, ownerId: '' }))
              }
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            >
              <option value="">{t('common.selectZone')}</option>
              {zones.map((zone) => (
                <option key={zone.id} value={zone.id}>
                  {zone.name} ({zone.code})
                </option>
              ))}
            </select>
            {fieldErrors.zoneId ? (
              <span className="text-xs text-[var(--status-danger)]">{fieldErrors.zoneId}</span>
            ) : null}
          </label>

          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            {t('table.headers.owner')}
            <select
              value={formValues.ownerId}
              onChange={(event) =>
                setFormValues((current) => ({ ...current, ownerId: event.target.value }))
              }
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            >
              <option value="">{t('common.selectCustomer')}</option>
              {editingMeter && !customers.some((c) => c.id === editingMeter.ownerId) ? (
                <option value={editingMeter.ownerId}>
                  {editingMeter.ownerName || editingMeter.ownerId}
                </option>
              ) : null}
              {(formValues.zoneId ? customers : []).map((customer) => (
                <option key={customer.id} value={customer.id}>
                  {customer.name} ({customer.email})
                </option>
              ))}
            </select>
            {fieldErrors.ownerId ? (
              <span className="text-xs text-[var(--status-danger)]">{fieldErrors.ownerId}</span>
            ) : null}
          </label>

          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            {t('columns.tariffCategory')}
            <select
              value={formValues.tariffCategory}
              onChange={(event) => {
                const next = event.target.value;
                if (isTariffCategory(next)) {
                  setFormValues((current) => ({ ...current, tariffCategory: next }));
                }
              }}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            >
              <option value="Residential">{t('forms.residential')}</option>
              <option value="Commercial">{t('forms.commercial')}</option>
              <option value="Industrial">{t('forms.industrial')}</option>
            </select>
            {fieldErrors.tariffCategory ? (
              <span className="text-xs text-[var(--status-danger)]">{fieldErrors.tariffCategory}</span>
            ) : null}
          </label>

          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            {t('forms.installedDate')}
            <input
              type="date"
              required
              value={formValues.installedDate}
              onChange={(event) =>
                setFormValues((current) => ({ ...current, installedDate: event.target.value }))
              }
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            />
            {fieldErrors.installedDate ? (
              <span className="text-xs text-[var(--status-danger)]">{fieldErrors.installedDate}</span>
            ) : null}
          </label>

          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
            {t('columns.lastReadingKwh')}
            <input
              type="number"
              min="0"
              step="any"
              required
              value={formValues.lastReading}
              onChange={(event) =>
                setFormValues((current) => ({ ...current, lastReading: event.target.value }))
              }
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            />
            {fieldErrors.lastReading ? (
              <span className="text-xs text-[var(--status-danger)]">{fieldErrors.lastReading}</span>
            ) : null}
          </label>

          <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)] sm:col-span-2">
            {t('table.headers.address')}
            <input
              required
              value={formValues.address}
              onChange={(event) =>
                setFormValues((current) => ({ ...current, address: event.target.value }))
              }
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
            />
            {fieldErrors.address ? (
              <span className="text-xs text-[var(--status-danger)]">{fieldErrors.address}</span>
            ) : null}
          </label>
        </form>
      </Modal>

      <ConfirmDialog
        isOpen={pendingAction !== null}
        onClose={() => {
          if (!isActionLoading) setPendingAction(null);
        }}
        onConfirm={() => void handleConfirmAction()}
        title={confirmTitle}
        message={confirmMessage}
        confirmLabel={pendingAction?.kind === 'activate' ? t('buttons.activate') : t('buttons.deactivate')}
        tone={pendingAction?.kind === 'deactivate' ? 'danger' : 'default'}
        isLoading={isActionLoading}
      />
    </section>
  );
}
