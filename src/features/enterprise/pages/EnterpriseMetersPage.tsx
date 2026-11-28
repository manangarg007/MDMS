import axios from 'axios';
import { useCallback, useEffect, useMemo, useState } from 'react';
import type { FormEvent } from 'react';
import { Link } from 'react-router-dom';
import {
  ConfirmDialog,
  DataTable,
  Modal,
  PageHeader,
  StatusBadge,
  useToast,
} from '../../../shared/components';
import type { DataTableFilter, DataTableServerConfig } from '../../../shared/components';
import type { JsonServerTableQuery } from '../../../services/tableQuery';
import type {
  Meter,
  MeterStatus,
  TableColumn,
  TableRowAction,
  TariffCategory,
  Zone,
} from '../../../shared/types';
import {
  assignMeterToZone,
  getEnterpriseMetersPage,
  getEnterpriseZonesPage,
  updateEnterpriseMeterStatus,
} from '../services';

type MeterStatusFilter = 'active' | 'inactive' | 'tampered' | 'maintenance';
type MeterStatusActionKind = 'activate' | 'maintenance' | 'deactivate';

interface PendingStatusAction {
  meter: Meter;
  kind: MeterStatusActionKind;
  nextStatus: MeterStatus;
}

const STATUS_FILTER: DataTableFilter<Meter> = {
  key: 'status',
  accessorKey: 'status',
  label: 'Status',
  options: [
    { label: 'Active', value: 'active' },
    { label: 'Inactive', value: 'inactive' },
    { label: 'Tampered', value: 'tampered' },
    { label: 'Maintenance', value: 'maintenance' },
  ],
};

const TARIFF_FILTER: DataTableFilter<Meter> = {
  key: 'tariffCategory',
  accessorKey: 'tariffCategory',
  label: 'Tariff',
  options: [
    { label: 'Residential', value: 'residential' },
    { label: 'Commercial', value: 'commercial' },
    { label: 'Industrial', value: 'industrial' },
  ],
};

function isMeterStatusFilter(value: string): value is MeterStatusFilter {
  return (
    value === 'active' ||
    value === 'inactive' ||
    value === 'tampered' ||
    value === 'maintenance'
  );
}

function isTariffCategory(value: string): value is TariffCategory {
  return value === 'residential' || value === 'commercial' || value === 'industrial';
}

function getStringFilter(query: JsonServerTableQuery, key: string): string | undefined {
  const value = query.filters?.[key];
  return typeof value === 'string' && value.trim().length > 0 ? value.trim() : undefined;
}

const METER_COLUMNS: TableColumn<Meter>[] = [
  { key: 'id', accessorKey: 'id', header: 'Meter ID', sortable: true },
  { key: 'meterNumber', accessorKey: 'meterNumber', header: 'Meter Number', sortable: true },
  {
    key: 'ownerName',
    accessorKey: 'ownerName',
    header: 'Owner',
    sortable: true,
    render: (meter) => meter.ownerName ?? meter.ownerId,
  },
  {
    key: 'tariffCategory',
    accessorKey: 'tariffCategory',
    header: 'Tariff',
    sortable: true,
    render: (meter) => (
      <span className="capitalize">{meter.tariffCategory}</span>
    ),
  },
  {
    key: 'lastReading',
    accessorKey: 'lastReading',
    header: 'Last Reading',
    sortable: true,
    align: 'right',
    render: (meter) => `${meter.lastReading.toLocaleString('en-IN')} kWh`,
  },
  { key: 'installedDate', accessorKey: 'installedDate', header: 'Installed', sortable: true },
  {
    key: 'status',
    accessorKey: 'status',
    header: 'Status',
    sortable: true,
    render: (meter) => (
      <StatusBadge status={meter.status === 'deactivated' ? 'inactive' : meter.status} />
    ),
  },
];

const ZONE_COLUMN: TableColumn<Meter> = {
  key: 'zoneName',
  accessorKey: 'zoneName',
  header: 'Zone',
  sortable: true,
  render: (meter) => meter.zoneName ?? meter.zoneId,
};

export default function EnterpriseMetersPage() {
  const { showToast } = useToast();

  const [zones, setZones] = useState<Zone[]>([]);
  const [query, setQuery] = useState<JsonServerTableQuery>({
    page: 1,
    limit: 10,
    sortBy: 'id',
    sortOrder: 'asc',
  });
  const [refreshKey, setRefreshKey] = useState(0);

  const [selectedMeter, setSelectedMeter] = useState<Meter | null>(null);
  const [targetZoneId, setTargetZoneId] = useState('');
  const [isReassigning, setIsReassigning] = useState(false);

  const [pendingAction, setPendingAction] = useState<PendingStatusAction | null>(null);
  const [isUpdatingStatus, setIsUpdatingStatus] = useState(false);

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

  const zoneFilter = useMemo<DataTableFilter<Meter>>(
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

  const loadMeters = useCallback(
    (tableQuery: JsonServerTableQuery, signal: AbortSignal) => {
      const rawStatus = getStringFilter(tableQuery, 'status');
      const rawTariff = getStringFilter(tableQuery, 'tariffCategory');

      return getEnterpriseMetersPage(
        {
          page: tableQuery.page,
          limit: tableQuery.limit,
          sortBy: tableQuery.sortBy,
          sortOrder: tableQuery.sortOrder,
          search: tableQuery.search,
          zoneId: getStringFilter(tableQuery, 'zoneId'),
          status: rawStatus && isMeterStatusFilter(rawStatus) ? rawStatus : undefined,
          tariffCategory:
            rawTariff && isTariffCategory(rawTariff) ? rawTariff : undefined,
        },
        signal,
      );
    },
    [],
  );

  const serverConfig = useMemo<DataTableServerConfig<Meter>>(
    () => ({
      loadPage: loadMeters,
      query,
      onQueryChange: setQuery,
      refreshKey,
    }),
    [loadMeters, query, refreshKey],
  );

  const openDetailsModal = useCallback((meter: Meter) => {
    setSelectedMeter(meter);
    setTargetZoneId(meter.zoneId);
  }, []);

  const closeDetailsModal = useCallback(() => {
    if (!isReassigning) {
      setSelectedMeter(null);
    }
  }, [isReassigning]);

  const rowActions = useMemo<TableRowAction<Meter>[]>(
    () => [
      {
        id: 'details',
        label: 'Details & Reassign',
        onClick: openDetailsModal,
      },
      {
        id: 'activate',
        label: 'Activate',
        hidden: (meter) => meter.status === 'active',
        onClick: (meter) =>
          setPendingAction({ meter, kind: 'activate', nextStatus: 'active' }),
      },
      {
        id: 'maintenance',
        label: 'Set Maintenance',
        hidden: (meter) => meter.status === 'maintenance',
        onClick: (meter) =>
          setPendingAction({ meter, kind: 'maintenance', nextStatus: 'maintenance' }),
      },
      {
        id: 'deactivate',
        label: 'Deactivate',
        variant: 'danger',
        hidden: (meter) => meter.status === 'deactivated',
        onClick: (meter) =>
          setPendingAction({ meter, kind: 'deactivate', nextStatus: 'deactivated' }),
      },
    ],
    [openDetailsModal],
  );

  async function handleReassignZone(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!selectedMeter || !targetZoneId) return;

    setIsReassigning(true);
    const matchedZone = zones.find((zone) => zone.id === targetZoneId);

    try {
      await assignMeterToZone(selectedMeter.id, targetZoneId, matchedZone?.name);
      showToast({
        type: 'success',
        message: `Meter ${selectedMeter.meterNumber} assigned to ${matchedZone?.name ?? targetZoneId}.`,
      });
      setSelectedMeter(null);
      setRefreshKey((current) => current + 1);
    } catch (err: unknown) {
      const message =
        err instanceof Error ? err.message : 'Unable to reassign meter zone.';
      showToast({ type: 'error', message });
    } finally {
      setIsReassigning(false);
    }
  }

  async function handleConfirmStatusChange() {
    if (!pendingAction) return;
    setIsUpdatingStatus(true);

    const { meter, nextStatus } = pendingAction;

    try {
      await updateEnterpriseMeterStatus(meter.id, nextStatus);
      showToast({
        type: 'success',
        message: `Meter ${meter.meterNumber} status updated to ${nextStatus === 'deactivated' ? 'inactive' : nextStatus}.`,
      });
      setPendingAction(null);
      setRefreshKey((current) => current + 1);
    } catch (err: unknown) {
      const message =
        err instanceof Error ? err.message : 'Unable to update meter status.';
      showToast({ type: 'error', message });
    } finally {
      setIsUpdatingStatus(false);
    }
  }

  const confirmTitle =
    pendingAction?.kind === 'activate'
      ? 'Activate meter'
      : pendingAction?.kind === 'maintenance'
        ? 'Move meter to maintenance'
        : 'Deactivate meter';

  const confirmMessage = pendingAction
    ? `Change status of meter ${pendingAction.meter.meterNumber} (${pendingAction.meter.id}) to "${pendingAction.nextStatus === 'deactivated' ? 'inactive' : pendingAction.nextStatus}"?`
    : '';

  return (
    <section className="space-y-6">
      <PageHeader
        title="Meter Management"
        subtitle="Cross-zone smart meter directory, zone reassignment, and lifecycle status control."
        actions={
          <Link
            to="/enterprise/zones"
            className="inline-flex items-center rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] px-3.5 py-2 text-sm font-medium text-[var(--text-primary)] transition hover:bg-[var(--bg-card-hover)]"
          >
            Manage Zones
          </Link>
        }
      />

      <DataTable<Meter>
        columns={METER_COLUMNS}
        zoneColumn={ZONE_COLUMN}
        zoneFilter={zoneFilter}
        filters={[STATUS_FILTER, TARIFF_FILTER]}
        searchPlaceholder="Search meters by ID, meter number, owner, zone, or address..."
        getRowId={(meter) => meter.id}
        rowActions={rowActions}
        server={serverConfig}
        emptyTitle="No meters found"
        emptyDescription="Try adjusting your zone, status, tariff filter, or search query."
      />

      <Modal
        isOpen={selectedMeter !== null}
        onClose={closeDetailsModal}
        title={selectedMeter ? `Meter ${selectedMeter.meterNumber}` : 'Meter Details'}
        description={selectedMeter ? `Meter ID ${selectedMeter.id}` : undefined}
        size="md"
        footer={
          <>
            <button
              type="button"
              onClick={closeDetailsModal}
              disabled={isReassigning}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-4 py-2 text-sm font-medium text-[var(--text-primary)] hover:bg-[var(--bg-subtle)] disabled:opacity-50"
            >
              Close
            </button>
            <button
              type="submit"
              form="enterprise-meter-reassign-form"
              disabled={
                isReassigning ||
                !selectedMeter ||
                !targetZoneId ||
                targetZoneId === selectedMeter.zoneId
              }
              className="rounded-lg bg-[var(--accent)] px-4 py-2 text-sm font-semibold text-white hover:bg-[var(--accent-hover)] disabled:cursor-not-allowed disabled:opacity-50"
            >
              {isReassigning ? 'Updating…' : 'Save Zone Assignment'}
            </button>
          </>
        }
      >
        {selectedMeter ? (
          <div className="space-y-5">
            <dl className="grid grid-cols-2 gap-3 rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] p-4 text-sm">
              <div>
                <dt className="text-xs text-[var(--text-muted)]">Owner</dt>
                <dd className="font-medium text-[var(--text-primary)]">
                  {selectedMeter.ownerName ?? selectedMeter.ownerId}
                </dd>
              </div>
              <div>
                <dt className="text-xs text-[var(--text-muted)]">Status</dt>
                <dd className="mt-0.5">
                  <StatusBadge
                    status={
                      selectedMeter.status === 'deactivated'
                        ? 'inactive'
                        : selectedMeter.status
                    }
                    size="sm"
                  />
                </dd>
              </div>
              <div>
                <dt className="text-xs text-[var(--text-muted)]">Tariff Category</dt>
                <dd className="font-medium capitalize text-[var(--text-primary)]">
                  {selectedMeter.tariffCategory}
                </dd>
              </div>
              <div>
                <dt className="text-xs text-[var(--text-muted)]">Last Reading</dt>
                <dd className="font-medium text-[var(--text-primary)]">
                  {selectedMeter.lastReading.toLocaleString('en-IN')} kWh
                </dd>
              </div>
              <div className="col-span-2">
                <dt className="text-xs text-[var(--text-muted)]">Address</dt>
                <dd className="text-[var(--text-primary)]">
                  {selectedMeter.address ?? 'Not specified'}
                </dd>
              </div>
            </dl>

            <form
              id="enterprise-meter-reassign-form"
              onSubmit={(event) => void handleReassignZone(event)}
              className="space-y-2"
            >
              <label className="flex flex-col gap-1.5 text-sm font-medium text-[var(--text-primary)]">
                Assigned Zone
                <select
                  required
                  value={targetZoneId}
                  onChange={(event) => setTargetZoneId(event.target.value)}
                  className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 font-normal outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
                >
                  {zones.length === 0 ? (
                    <option value={selectedMeter.zoneId}>
                      {selectedMeter.zoneName ?? selectedMeter.zoneId}
                    </option>
                  ) : (
                    zones.map((zone) => (
                      <option key={zone.id} value={zone.id}>
                        {zone.name} ({zone.id})
                      </option>
                    ))
                  )}
                </select>
              </label>
            </form>
          </div>
        ) : null}
      </Modal>

      <ConfirmDialog
        isOpen={pendingAction !== null}
        onClose={() => {
          if (!isUpdatingStatus) setPendingAction(null);
        }}
        onConfirm={() => void handleConfirmStatusChange()}
        title={confirmTitle}
        message={confirmMessage}
        confirmLabel={
          pendingAction?.kind === 'activate'
            ? 'Activate'
            : pendingAction?.kind === 'maintenance'
              ? 'Set Maintenance'
              : 'Deactivate'
        }
        tone={pendingAction?.kind === 'deactivate' ? 'danger' : 'default'}
        isLoading={isUpdatingStatus}
      />
    </section>
  );
}
