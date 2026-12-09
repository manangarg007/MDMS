import { LastSynced } from '../../../shared/components/LastSynced';
import { useTranslation } from 'react-i18next';
import { useMemo, useState } from 'react';
import {
  CartesianGrid,
  Legend,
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
  Pagination,
  Skeleton,
  SkeletonTable,
  TimeRangeToggle,
  type TimeRangeOption,
} from '../../../shared/components';
import type { MeterReading, TableColumn, TimeRange } from '../../../shared/types';
import { useMeterData } from '../hooks/useMeterData';
import { formatDateTime } from '../utils/formatters';
import { downsampleChart } from '../../../shared/utils/downsampleChart';

const PAGE_SIZE = 10;

const RANGE_OPTIONS: TimeRangeOption[] = [
  { value: 'day', label: 'common.day' },
  { value: 'week', label: 'common.week' },
  { value: 'month', label: 'table.headers.month' },
  { value: 'year', label: 'common.year' },
];

function subtractDays(isoDate: string, days: number): string {
  const date = new Date(`${isoDate}T00:00:00.000Z`);
  date.setUTCDate(date.getUTCDate() - days);
  return date.toISOString().slice(0, 10);
}

const DEFAULT_TO = new Date().toISOString().slice(0, 10);
const DEFAULT_FROM = subtractDays(DEFAULT_TO, 29);

export default function MeterDataPage() {
  const { t } = useTranslation();
  const [range, setRange] = useState<TimeRange>('month');
  const [from, setFrom] = useState<string>(DEFAULT_FROM);
  const [to, setTo] = useState<string>(DEFAULT_TO);
  const [readingAt, setReadingAt] = useState('');
  const [page, setPage] = useState(1);
  const [dateError, setDateError] = useState<string | null>(null);

  const {
    meter,
    points,
    seriesLoading,
    seriesError,
    reloadSeries,
    readings,
    totalReadings,
    readingsLoading,
    readingsError,
    reloadReadings,
    lastSyncedAt,
    stale,
  } = useMeterData({
    range,
    from,
    to,
    readingAt: readingAt || undefined,
    page,
    limit: PAGE_SIZE,
  });
  const chartPoints = useMemo(
    () => downsampleChart(points, (point) => point.value),
    [points],
  );

  const handleFromChange = (nextFrom: string) => {
    if (!nextFrom) return;
    if (nextFrom > to) {
      setDateError('messages.startDateAfterEndDate');
      return;
    }
    setDateError(null);
    setReadingAt('');
    setFrom(nextFrom);
    setPage(1);
  };

  const handleToChange = (nextTo: string) => {
    if (!nextTo) return;
    if (nextTo < from) {
      setDateError('messages.endDateBeforeStartDate');
      return;
    }
    setDateError(null);
    setReadingAt('');
    setTo(nextTo);
    setPage(1);
  };

  const handleRangeChange = (nextRange: TimeRange) => {
    setRange(nextRange);
    setDateError(null);
    setReadingAt('');
    const days =
      nextRange === 'day' ? 1 : nextRange === 'week' ? 7 : nextRange === 'year' ? 365 : 30;
    const end = new Date();
    const start = new Date();
    start.setDate(end.getDate() - days);
    setFrom(start.toISOString().slice(0, 10));
    setTo(end.toISOString().slice(0, 10));
    setPage(1);
  };

  const handleResetDates = () => {
    setDateError(null);
    setReadingAt('');
    setFrom(DEFAULT_FROM);
    setTo(DEFAULT_TO);
    setPage(1);
  };

  const columns = useMemo<TableColumn<MeterReading>[]>(
    () => [
      {
        key: 'timestamp',
        header: 'columns.dateTimeShort',
        accessorKey: 'timestamp',
        render: (row) => (
          <span className="font-medium text-slate-900 dark:text-slate-100">
            {formatDateTime(row.timestamp)}
          </span>
        ),
      },
      {
        key: 'reading',
        header: 'columns.reading',
        accessorKey: 'reading',
        align: 'right',
        render: (row) => row.reading.toFixed(2),
      },
      {
        key: 'consumption',
        header: 'Difference',
        accessorKey: 'consumption',
        align: 'right',
        render: (row) => `${row.consumption.toFixed(2)} kWh`,
      },
      {
        key: 'notes',
        header: 'columns.notes',
        accessorKey: 'notes',
        render: (row) => row.notes ?? '—',
      },
    ],
    [],
  );

  return (
    <div className="space-y-6">
      <PageHeader
        title={t('navigation.meterData')}
        subtitle={
          meter
            ? t('messages.meterDataForMeter', {
              meterNumber: meter.meterNumber,
              zoneName: meter.zoneName ?? t('common.yourZone'),
            })
            : t('messages.meterDataAssigned')
        }
        actions={
          <TimeRangeToggle
            value={range}
            onChange={handleRangeChange}
            options={RANGE_OPTIONS}
          />
        }
      />

      <LastSynced at={lastSyncedAt} stale={stale} />

      {/* Date range filter bar */}
      <section className="rounded-xl border border-slate-200 bg-white p-4 dark:border-slate-800 dark:bg-slate-900">
        <div className="flex flex-wrap items-end gap-4">
          <div className="space-y-1">
            <label
              htmlFor="meter-date-from"
              className="block text-xs font-medium text-slate-600 dark:text-slate-300"
            >
              {t('common.fromDate')}
            </label>
            <input
              id="meter-date-from"
              type="date"
              value={from}
              max={to}
              onChange={(e) => handleFromChange(e.target.value)}
              className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm text-slate-900 focus:border-indigo-500 focus:outline-none focus:ring-2 focus:ring-indigo-500/20 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100"
            />
          </div>

          <div className="space-y-1">
            <label
              htmlFor="meter-date-to"
              className="block text-xs font-medium text-slate-600 dark:text-slate-300"
            >
              {t('common.toDate')}
            </label>
            <input
              id="meter-date-to"
              type="date"
              value={to}
              min={from}
              onChange={(e) => handleToChange(e.target.value)}
              className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm text-slate-900 focus:border-indigo-500 focus:outline-none focus:ring-2 focus:ring-indigo-500/20 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100"
            />
          </div>

          <button
            type="button"
            onClick={handleResetDates}
            className="rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm font-medium text-slate-700 transition hover:bg-slate-50 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-200 dark:hover:bg-slate-800"
          >
            {t('buttons.last30Days')}
          </button>
        </div>

        {dateError ? (
          <p role="alert" className="mt-2 text-xs text-red-600 dark:text-red-400">
            {t(dateError)}
          </p>
        ) : null}
      </section>

      {/* Comparison line chart */}
      <ChartCard
        title={t('pageTitles.consumptionComparison')}
        description={`Showing ${range}ly comparison in kWh`}
      >
        {seriesLoading ? (
          <Skeleton className="h-[280px] w-full rounded-lg" />
        ) : seriesError ? (
          <div
            role="alert"
            className="flex flex-col items-start justify-between gap-3 rounded-lg border border-red-200 bg-red-50 p-4 text-sm text-red-800 sm:flex-row sm:items-center dark:border-red-800/60 dark:bg-red-950/40 dark:text-red-200"
          >
            <p>{seriesError}</p>
            <button
              type="button"
              onClick={reloadSeries}
              className="shrink-0 rounded-lg bg-red-600 px-3.5 py-1.5 text-xs font-semibold text-white transition hover:bg-red-700"
            >
              {t('buttons.retry')}
            </button>
          </div>
        ) : chartPoints.length === 0 ? (
          <EmptyState
            title={t('messages.noChartData')}
            description="No consumption series points were found for this time range."
          />
        ) : (
          <ChartWrapper height={280}>
            {(theme) => (
              <LineChart data={chartPoints} margin={{ top: 8, right: 16, left: 0, bottom: 0 }}>
                <CartesianGrid stroke={theme.gridColor} strokeDasharray="3 3" />
                <XAxis dataKey="label" stroke={theme.axisColor} fontSize={12} />
                <YAxis stroke={theme.axisColor} fontSize={12} unit=" kWh" width={64} />
                <Tooltip
                  contentStyle={theme.tooltipContentStyle}
                  labelStyle={theme.tooltipLabelStyle}
                  itemStyle={theme.tooltipItemStyle}
                />
                <Legend />
                <Line
                  type="monotone"
                  dataKey="previousValue"
                  name="Previous"
                  stroke="#94a3b8"
                  strokeWidth={2}
                  dot={false}
                />
                <Line
                  type="monotone"
                  dataKey="value"
                  name="Current"
                  stroke="#4f46e5"
                  strokeWidth={2.5}
                  dot={false}
                  activeDot={{ r: 5 }}
                />
              </LineChart>
            )}
          </ChartWrapper>
        )}
      </ChartCard>

      {/* Readings table */}
      <section className="space-y-4">
        <h2 className="text-base font-semibold text-slate-900 dark:text-slate-100">
          {t('pageTitles.meterReadingsPeriod', { from, to })}
        </h2>

        {readingsLoading ? (
          <SkeletonTable rows={6} columns={4} />
        ) : readingsError ? (
          <div
            role="alert"
            className="flex flex-col items-start justify-between gap-3 rounded-xl border border-red-200 bg-red-50 p-4 text-sm text-red-800 sm:flex-row sm:items-center dark:border-red-800/60 dark:bg-red-950/40 dark:text-red-200"
          >
            <p>{readingsError}</p>
            <button
              type="button"
              onClick={reloadReadings}
              className="shrink-0 rounded-lg bg-red-600 px-3.5 py-1.5 text-xs font-semibold text-white transition hover:bg-red-700"
            >
              {t('buttons.retry')}
            </button>
          </div>
        ) : readings.length === 0 ? (
          <EmptyState
            title={t('messages.noReadingRange')}
            description={readingAt
              ? t('messages.noReadingsAtTime', { dateTime: readingAt.replace('T', ' ') })
              : t('messages.noReadingsBetweenDates', { from, to })}
            action={{ label: t('buttons.resetToLast30Days'), onClick: handleResetDates }}
          />
        ) : (
          <div className="space-y-4">
            <DataTable
              data={readings}
              columns={columns}
              initialPageSize={PAGE_SIZE}
              getRowId={(row) => row.id}
              searchKeys={['timestamp', 'notes']}
              showSearch={false}
              filterSlot={(
                <label className="flex w-full flex-col gap-1.5 text-sm font-medium text-slate-700 dark:text-slate-300 md:max-w-xs">
                  {t('table.search')}
                  <input
                    type="datetime-local"
                    aria-label={t('common.searchReadingTime')}
                    value={readingAt}
                    max={`${DEFAULT_TO}T23:59`}
                    onChange={(event) => {
                      const selectedDateTime = event.target.value;
                      setReadingAt(selectedDateTime);
                      if (!selectedDateTime) return;
                      setDateError(null);
                      const selectedDate = selectedDateTime.slice(0, 10);
                      setFrom(selectedDate);
                      setTo(selectedDate);
                      setPage(1);
                    }}
                    className="rounded-lg border border-slate-300 bg-white px-3 py-2 text-sm font-normal text-slate-900 outline-none transition focus:border-blue-500 focus:ring-2 focus:ring-blue-500/20 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-100"
                  />
                </label>
              )}
            />

            <Pagination
              currentPage={page}
              totalItems={totalReadings}
              pageSize={PAGE_SIZE}
              onPageChange={setPage}
            />
          </div>
        )}
      </section>
    </div>
  );
}
