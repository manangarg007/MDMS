import { useEffect, useMemo, useState } from 'react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import {
  CartesianGrid,
  Line,
  LineChart,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import {
  ChartCard,
  ChartWrapper,
  DataTable,
  EmptyState,
  PageHeader,
  Skeleton,
  SkeletonTable,
  StatusBadge,
} from '../../../shared/components';
import { DEMO_ZONE_ID } from '../../../shared/config/demo';
import type { Meter, MeterReading, TableColumn } from '../../../shared/types';
import { getZoneMeterById, getZoneMeterReadings } from '../services';

const ACTIVE_ZONE_STORAGE_KEY = 'mdms_active_zone_id';
const EMPTY_READINGS: MeterReading[] = [];

interface MeterDetailsState {
  requestKey: string;
  meter: Meter | null;
  readings: MeterReading[];
  error: string | null;
}

interface UsagePoint {
  timestamp: string;
  label: string;
  consumption: number;
}

function resolveActiveZoneId(searchParams: URLSearchParams): string {
  const fromQuery = searchParams.get('zoneId')?.trim();
  if (fromQuery) return fromQuery;

  if (typeof window !== 'undefined') {
    const fromStorage = window.localStorage.getItem(ACTIVE_ZONE_STORAGE_KEY)?.trim();
    if (fromStorage) return fromStorage;
  }

  return DEMO_ZONE_ID;
}

function formatDateTime(value: string | undefined): string {
  if (!value) return '—';
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? value : date.toLocaleString();
}

function getErrorMessage(error: unknown): string {
  return error instanceof Error ? error.message : 'Unable to load meter details.';
}

const READING_COLUMNS: TableColumn<MeterReading>[] = [
  {
    key: 'timestamp',
    header: 'Date and time',
    accessorKey: 'timestamp',
    sortable: true,
    render: (reading) => formatDateTime(reading.timestamp),
  },
  {
    key: 'reading',
    header: 'Meter reading',
    accessorKey: 'reading',
    sortable: true,
    align: 'right',
    render: (reading) => `${reading.reading.toLocaleString()} kWh`,
  },
  {
    key: 'consumption',
    header: 'Consumption',
    accessorKey: 'consumption',
    sortable: true,
    align: 'right',
    render: (reading) => `${reading.consumption.toLocaleString()} kWh`,
  },
  {
    key: 'notes',
    header: 'Notes',
    accessorKey: 'notes',
    render: (reading) => reading.notes || '—',
  },
];

export default function ZoneMeterDetailsPage() {
  const { meterId } = useParams<{ meterId: string }>();
  const [searchParams] = useSearchParams();
  const zoneId = resolveActiveZoneId(searchParams);
  const [retryKey, setRetryKey] = useState(0);
  const [details, setDetails] = useState<MeterDetailsState>({
    requestKey: '',
    meter: null,
    readings: [],
    error: null,
  });
  const requestKey = `${zoneId}:${meterId ?? ''}:${retryKey}`;

  useEffect(() => {
    const controller = new AbortController();
    if (!meterId) {
      return () => controller.abort();
    }

    void getZoneMeterById(meterId, controller.signal)
      .then(async (meter) => {
        if (meter.zoneId !== zoneId) {
          throw new Error('This meter is not assigned to the active zone.');
        }
        const readings = await getZoneMeterReadings(meter.id, 20, controller.signal);
        if (!controller.signal.aborted) {
          setDetails({ requestKey, meter, readings, error: null });
        }
      })
      .catch((error: unknown) => {
        if (controller.signal.aborted) return;
        setDetails({ requestKey, meter: null, readings: [], error: getErrorMessage(error) });
      });

    return () => controller.abort();
  }, [meterId, requestKey, zoneId]);

  const detailsAreCurrent = details.requestKey === requestKey;
  const detailsLoading = Boolean(meterId) && !detailsAreCurrent;
  const detailsError = detailsAreCurrent ? details.error : null;
  const currentMeter = detailsAreCurrent ? details.meter : null;
  const currentReadings = detailsAreCurrent ? details.readings : EMPTY_READINGS;

  const usagePoints = useMemo<UsagePoint[]>(() => (
    [...currentReadings]
      .sort((left, right) => left.timestamp.localeCompare(right.timestamp))
      .map((reading) => ({
        timestamp: reading.timestamp,
        label: new Date(reading.timestamp).toLocaleDateString(),
        consumption: reading.consumption,
      }))
  ), [currentReadings]);

  const meter = currentMeter;

  return (
    <section className="space-y-6">
      <PageHeader
        title={meter ? meter.meterNumber : 'Meter details'}
        subtitle={meter ? `Meter profile and recent usage for ${meter.zoneName ?? zoneId}.` : 'Meter profile, usage, and recent readings.'}
        breadcrumb={(
          <Link className="text-[var(--accent)] hover:underline" to={`/zone/meters?zoneId=${encodeURIComponent(zoneId)}`}>
            Zone meters
          </Link>
        )}
        metadataBadge={meter ? (
          <StatusBadge status={meter.status === 'deactivated' ? 'inactive' : meter.status} />
        ) : undefined}
      />

      {!meterId ? (
        <EmptyState
          title="Unable to load meter"
          description="Meter ID is missing."
        />
      ) : detailsLoading ? (
        <>
          <Skeleton className="h-44 w-full rounded-xl" />
          <Skeleton className="h-80 w-full rounded-xl" />
          <SkeletonTable rows={5} columns={4} />
        </>
      ) : detailsError ? (
        <EmptyState
          title="Unable to load meter"
          description={detailsError}
          action={{ label: 'Try again', onClick: () => setRetryKey((current) => current + 1) }}
        />
      ) : meter ? (
        <>
          <section aria-label="Meter information" className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)]">
            <h2 className="text-base font-semibold text-[var(--text-primary)]">Meter information</h2>
            <dl className="mt-4 grid gap-x-6 gap-y-5 sm:grid-cols-2 lg:grid-cols-3">
              <div><dt className="text-xs font-medium uppercase tracking-wide text-[var(--text-muted)]">Meter ID</dt><dd className="mt-1 break-all text-sm text-[var(--text-primary)]">{meter.id}</dd></div>
              <div><dt className="text-xs font-medium uppercase tracking-wide text-[var(--text-muted)]">Owner</dt><dd className="mt-1 text-sm text-[var(--text-primary)]">{meter.ownerName || meter.ownerId}</dd></div>
              <div><dt className="text-xs font-medium uppercase tracking-wide text-[var(--text-muted)]">Address</dt><dd className="mt-1 text-sm text-[var(--text-primary)]">{meter.address || '—'}</dd></div>
              <div><dt className="text-xs font-medium uppercase tracking-wide text-[var(--text-muted)]">Installed</dt><dd className="mt-1 text-sm text-[var(--text-primary)]">{formatDateTime(meter.installedDate)}</dd></div>
              <div><dt className="text-xs font-medium uppercase tracking-wide text-[var(--text-muted)]">Tariff category</dt><dd className="mt-1 text-sm capitalize text-[var(--text-primary)]">{meter.tariffCategory}</dd></div>
              <div><dt className="text-xs font-medium uppercase tracking-wide text-[var(--text-muted)]">Last reading</dt><dd className="mt-1 text-sm text-[var(--text-primary)]">{meter.lastReading.toLocaleString()} kWh{meter.lastReadingAt ? ` · ${formatDateTime(meter.lastReadingAt)}` : ''}</dd></div>
            </dl>
          </section>

          <ChartCard title="Recent consumption" description="Consumption recorded with the latest meter readings, in chronological order.">
            {usagePoints.length === 0 ? (
              <EmptyState title="No usage data yet" description="Recent consumption will appear here when readings are available." />
            ) : (
              <ChartWrapper height={280}>
                {(theme) => (
                  <LineChart data={usagePoints} margin={{ top: 8, right: 16, left: 0, bottom: 0 }}>
                    <CartesianGrid stroke={theme.gridColor} strokeDasharray="3 3" />
                    <XAxis dataKey="label" stroke={theme.axisColor} fontSize={12} />
                    <YAxis stroke={theme.axisColor} fontSize={12} unit=" kWh" width={64} />
                    <Tooltip contentStyle={theme.tooltipContentStyle} labelStyle={theme.tooltipLabelStyle} itemStyle={theme.tooltipItemStyle} />
                    <Line type="monotone" dataKey="consumption" name="Consumption" stroke="var(--accent)" strokeWidth={2.5} dot={false} activeDot={{ r: 5 }} />
                  </LineChart>
                )}
              </ChartWrapper>
            )}
          </ChartCard>

          <section className="space-y-3" aria-labelledby="recent-readings-heading">
            <div>
              <h2 id="recent-readings-heading" className="text-base font-semibold text-[var(--text-primary)]">Recent readings</h2>
              <p className="mt-1 text-sm text-[var(--text-secondary)]">Latest {currentReadings.length} readings for this meter.</p>
            </div>
            <DataTable
              data={currentReadings}
              columns={READING_COLUMNS}
              getRowId={(reading) => reading.id}
              searchKeys={['timestamp', 'notes']}
              searchPlaceholder="Search readings..."
              initialPageSize={10}
              emptyTitle="No readings found"
              emptyDescription="There are no readings recorded for this meter yet."
            />
          </section>
        </>
      ) : null}
    </section>
  );
}
