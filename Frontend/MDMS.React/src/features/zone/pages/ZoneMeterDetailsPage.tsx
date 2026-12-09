import { useTranslation } from 'react-i18next';
import { useCallback, useMemo } from 'react';
import { Link, useParams } from 'react-router-dom';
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
import type { MeterReading, TableColumn } from '../../../shared/types';
import { usePolling } from '../../../shared/hooks/usePolling';
import { LastSynced } from '../../../shared/components/LastSynced';
import { downsampleChart } from '../../../shared/utils/downsampleChart';
import { useAuth } from '../../auth/AuthContext';
import { useZoneDisplayName } from '../hooks/useZoneDisplayName';
import { getZoneMeterById, getZoneMeterReadings } from '../services';

const EMPTY_READINGS: MeterReading[] = [];

interface UsagePoint {
  timestamp: string;
  label: string;
  consumption: number;
}

function formatDateTime(value: string | undefined): string {
  if (!value) return '—';
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? value : date.toLocaleString();
}

const READING_COLUMNS: TableColumn<MeterReading>[] = [
  {
    key: 'timestamp',
    header: 'columns.dateTime',
    accessorKey: 'timestamp',
    sortable: true,
    render: (reading) => formatDateTime(reading.timestamp),
  },
  {
    key: 'reading',
    header: 'columns.meterReading',
    accessorKey: 'reading',
    sortable: true,
    align: 'right',
    render: (reading) => `${reading.reading.toLocaleString()} kWh`,
  },
  {
    key: 'consumption',
    header: 'columns.consumption',
    accessorKey: 'consumption',
    sortable: true,
    align: 'right',
    render: (reading) => `${reading.consumption.toLocaleString()} kWh`,
  },
  {
    key: 'notes',
    header: 'columns.notes',
    accessorKey: 'notes',
    render: (reading) => reading.notes || '—',
  },
];

export default function ZoneMeterDetailsPage() {
  const { t } = useTranslation();
  const { meterId } = useParams<{ meterId: string }>();
  const { user } = useAuth();
  const zoneId = user?.zoneId ?? '';
  const loadDetails = useCallback(async (signal: AbortSignal) => {
    const meter = await getZoneMeterById(meterId ?? '', signal);
    if (meter.zoneId !== zoneId) throw new Error('This meter is not assigned to the active zone.');
    const readings = await getZoneMeterReadings(meter.id, 20, signal);
    return { meter, readings };
  }, [meterId, zoneId]);
  const details = usePolling(meterId && zoneId ? loadDetails : null);
  const detailsLoading = details.loading;
  const detailsError = details.data ? null : details.error?.message ?? null;
  const currentReadings = details.data?.readings ?? EMPTY_READINGS;

  const usagePoints = useMemo<UsagePoint[]>(() => downsampleChart(
    [...currentReadings]
      .sort((left, right) => left.timestamp.localeCompare(right.timestamp))
      .map((reading) => ({
        timestamp: reading.timestamp,
        label: new Date(reading.timestamp).toLocaleDateString(),
        consumption: reading.consumption,
      })),
    (point) => point.consumption,
  ), [currentReadings]);

  const meter = details.data?.meter;
  const zoneName = useZoneDisplayName(zoneId, meter?.zoneName?.trim() || user?.zoneName);

  return (
    <section className="space-y-6">
      <PageHeader
        title={meter ? meter.meterNumber : 'Meter details'}
        subtitle={meter ? `Meter profile and recent usage for ${zoneName ?? 'your zone'}.` : 'Meter profile, usage, and recent readings.'}
        breadcrumb={(
          <Link className="text-[var(--accent)] hover:underline" to={`/zone/meters?zoneId=${encodeURIComponent(zoneId)}`}>
            {t('pageTitles.zoneMeters')}
          </Link>
        )}
        metadataBadge={meter ? (
          <StatusBadge status={meter.status === 'deactivated' ? 'inactive' : meter.status} />
        ) : undefined}
        actions={<LastSynced at={details.lastSyncedAt} stale={Boolean(details.error)} />}
      />

      {!meterId ? (
        <EmptyState
          title={t('messages.unableMeter')}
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
          title={t('messages.unableMeter')}
          description={detailsError}
          action={{ label: 'Try again', onClick: details.refresh }}
        />
      ) : meter ? (
        <>
          <section aria-label={t('pageTitles.meterInformation')} className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)]">
            <h2 className="text-base font-semibold text-[var(--text-primary)]">{t('pageTitles.meterInformation')}</h2>
            <dl className="mt-4 grid gap-x-6 gap-y-5 sm:grid-cols-2 lg:grid-cols-3">
              <div><dt className="text-xs font-medium uppercase tracking-wide text-[var(--text-muted)]">{t('table.headers.meterId')}</dt><dd className="mt-1 break-all text-sm text-[var(--text-primary)]">{meter.meterCode ?? (/^M\d+$/.test(meter.id) ? meter.id : /^M\d+$/.test(meter.meterNumber) ? meter.meterNumber : meter.id)}</dd></div>
              <div><dt className="text-xs font-medium uppercase tracking-wide text-[var(--text-muted)]">{t('table.headers.owner')}</dt><dd className="mt-1 text-sm text-[var(--text-primary)]">{meter.ownerName || meter.ownerId}</dd></div>
              <div><dt className="text-xs font-medium uppercase tracking-wide text-[var(--text-muted)]">{t('table.headers.address')}</dt><dd className="mt-1 text-sm text-[var(--text-primary)]">{meter.address || '—'}</dd></div>
              <div><dt className="text-xs font-medium uppercase tracking-wide text-[var(--text-muted)]">{t('columns.installed')}</dt><dd className="mt-1 text-sm text-[var(--text-primary)]">{formatDateTime(meter.installedDate)}</dd></div>
              <div><dt className="text-xs font-medium uppercase tracking-wide text-[var(--text-muted)]">{t('columns.tariffCategory')}</dt><dd className="mt-1 text-sm capitalize text-[var(--text-primary)]">{meter.tariffCategory}</dd></div>
              <div><dt className="text-xs font-medium uppercase tracking-wide text-[var(--text-muted)]">{t('table.headers.lastReading')}</dt><dd className="mt-1 text-sm text-[var(--text-primary)]">{meter.lastReading.toLocaleString()} kWh{meter.lastReadingAt ? ` · ${formatDateTime(meter.lastReadingAt)}` : ''}</dd></div>
            </dl>
          </section>

          <ChartCard title={t('pageTitles.recentConsumption')} description="Consumption recorded with the latest meter readings, in chronological order.">
            {usagePoints.length === 0 ? (
              <EmptyState title={t('messages.noUsage')} description="Recent consumption will appear here when readings are available." />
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
              <h2 id="recent-readings-heading" className="text-base font-semibold text-[var(--text-primary)]">{t('pageTitles.recentReadings')}</h2>
              <p className="mt-1 text-sm text-[var(--text-secondary)]">Latest {currentReadings.length} readings for this meter.</p>
            </div>
            <DataTable
              data={currentReadings}
              columns={READING_COLUMNS}
              getRowId={(reading) => reading.id}
              searchKeys={['timestamp', 'notes']}
              searchPlaceholder={t('common.searchReadings')}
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
