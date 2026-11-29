import axios from 'axios';
import { useCallback, useEffect, useMemo, useState } from 'react';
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
  DataTable,
  Modal,
  PageHeader,
  StatusBadge,
  TimeRangeToggle,
} from '../../../shared/components';
import type { DataTableFilter, DataTableServerConfig } from '../../../shared/components';
import type { JsonServerTableQuery } from '../../../services/tableQuery';
import type {
  Meter,
  TableColumn,
  TableRowAction,
  TariffCategory,
  TimeRange,
  Zone,
} from '../../../shared/types';
import {
  getEnterpriseZoneComparison,
  getEnterpriseMetersPage,
  getEnterpriseZonesPage,
} from '../services';
import type { ZoneComparisonItem } from '../types';

type MeterStatusFilter = 'active' | 'inactive';
const STATUS_FILTER: DataTableFilter<Meter> = {
  key: 'status',
  accessorKey: 'status',
  label: 'Status',
  options: [
    { label: 'Active', value: 'active' },
    { label: 'Inactive', value: 'inactive' },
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
  return value === 'active' || value === 'inactive';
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
  const [zones, setZones] = useState<Zone[]>([]);
  const [zoneConsumption, setZoneConsumption] = useState<ZoneComparisonItem[]>([]);
  const [consumptionRange, setConsumptionRange] = useState<TimeRange>('month');
  const [consumptionLoading, setConsumptionLoading] = useState(true);
  const [consumptionError, setConsumptionError] = useState<string | null>(null);
  const [query, setQuery] = useState<JsonServerTableQuery>({
    page: 1,
    limit: 10,
    sortBy: 'id',
    sortOrder: 'asc',
  });
  const refreshKey = 0;

  const [selectedMeter, setSelectedMeter] = useState<Meter | null>(null);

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
  }, []);

  const closeDetailsModal = useCallback(() => {
    setSelectedMeter(null);
  }, []);

  const rowActions = useMemo<TableRowAction<Meter>[]>(
    () => [
      {
        id: 'details',
        label: 'View Details',
        onClick: openDetailsModal,
      },
    ],
    [openDetailsModal],
  );


  return (
    <section className="space-y-6">
      <PageHeader
        title="Meter Management"
        subtitle="Cross-zone smart meter directory and consumption overview."
        actions={
          <Link
            to="/enterprise/zones"
            className="inline-flex items-center rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] px-3.5 py-2 text-sm font-medium text-[var(--text-primary)] transition hover:bg-[var(--bg-card-hover)]"
          >
            Manage Zones
          </Link>
        }
      />

      <ChartCard
        title="Consumption by Zone"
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
              <BarChart data={zoneConsumption} margin={{ top: 8, right: 12, left: 8, bottom: 4 }}>
                <CartesianGrid strokeDasharray="3 3" stroke={theme.gridColor} vertical={false} />
                <XAxis dataKey="zoneName" tick={{ fill: theme.axisColor, fontSize: 11 }} axisLine={false} tickLine={false} />
                <YAxis tick={{ fill: theme.axisColor, fontSize: 11 }} axisLine={false} tickLine={false} width={52} />
                <Tooltip
                  contentStyle={theme.tooltipContentStyle}
                  labelStyle={theme.tooltipLabelStyle}
                  itemStyle={theme.tooltipItemStyle}
                  formatter={(value) => [`${Number(value).toLocaleString('en-IN')} kWh`, 'Consumption']}
                />
                <Bar dataKey="monthlyConsumptionKwh" name="Consumption" fill="var(--accent)" radius={[5, 5, 0, 0]} />
              </BarChart>
            )}
          </ChartWrapper>
        )}
      </ChartCard>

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
          <button
            type="button"
            onClick={closeDetailsModal}
            className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-4 py-2 text-sm font-medium text-[var(--text-primary)] hover:bg-[var(--bg-subtle)]"
          >
            Close
          </button>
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

          </div>
        ) : null}
      </Modal>
    </section>
  );
}
