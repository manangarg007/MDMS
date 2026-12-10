import { useTranslation } from 'react-i18next';
import { memo, useCallback, useId, useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  Area,
  AreaChart,
  CartesianGrid,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import {
  ChartCard,
  ChartWrapper,
  EmptyState,
  PageHeader,
  StatCard,
  StatusBadge,
  TimeRangeToggle,
} from '../../../shared/components';
import { Skeleton, SkeletonCard } from '../../../shared/components/loading';
import type { ChartSeriesPoint, TimeRange } from '../../../shared/types';
import { useAuth } from '../../auth/AuthContext';
import { useZoneDisplayName } from '../hooks/useZoneDisplayName';
import { getZoneBillingTotals, getZoneById } from '../services';
import { getZoneDashboard, mapDashboardChart } from '../../../services/api/dashboardApi';
import { LastSynced } from '../../../shared/components/LastSynced';
import { usePolling } from '../../../shared/hooks/usePolling';
import { downsampleChart } from '../../../shared/utils/downsampleChart';
import {
  formatCurrency as formatEnterpriseCurrency,
  formatNumber,
} from '../../../shared/utils/localeFormatters';

// ─── constants ───────────────────────────────────────────────────────────────

// ─── helpers ─────────────────────────────────────────────────────────────────

function formatKwh(value: number): string {
  return `${formatNumber(value, { maximumFractionDigits: 1 })} kWh`;
}

function formatMoney(value: number): string {
  return formatEnterpriseCurrency(value);
}

function calculateDeltaPercent(
  current: number,
  previous: number,
): number | null {
  if (previous <= 0) return null;
  return Math.round(((current - previous) / previous) * 1000) / 10;
}

// ─── skeleton ────────────────────────────────────────────────────────────────

function ZoneDashboardSkeleton() {
  return (
    <div className="space-y-6" aria-label="Loading zone dashboard">
      {/* header */}
      <div className="flex flex-col gap-4 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)] sm:flex-row sm:items-center sm:justify-between">
        <div className="space-y-2.5">
          <Skeleton className="h-7 w-56" />
          <Skeleton className="h-4 w-72" />
        </div>
        <div className="flex gap-2">
          <Skeleton className="h-9 w-28 rounded-lg" />
          <Skeleton className="h-9 w-28 rounded-lg" />
        </div>
      </div>

      {/* KPI grid */}
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        {Array.from({ length: 4 }, (_, index) => (
          <SkeletonCard key={index} />
        ))}
      </div>

      {/* chart skeleton */}
      <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)]">
        <Skeleton className="mb-4 h-5 w-44" />
        <Skeleton className="h-64 w-full rounded-lg" />
      </div>

      {/* alerts skeleton */}
      <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)]">
        <Skeleton className="mb-4 h-5 w-36" />
        <div className="space-y-3">
          {Array.from({ length: 3 }, (_, index) => (
            <Skeleton key={index} className="h-14 w-full rounded-lg" />
          ))}
        </div>
      </div>
    </div>
  );
}

// ─── consumption chart ────────────────────────────────────────────────────────

interface ConsumptionChartProps {
  points: ChartSeriesPoint[];
}

function ConsumptionChart({ points }: ConsumptionChartProps) {
  const { t } = useTranslation();
  const tooltipId = useId();

  if (points.length === 0) {
    return (
      <EmptyState
        title={t('messages.noConsumption')}
        description="No trend data is available for this period."
        className="min-h-40"
      />
    );
  }

  return (
    <ChartWrapper height={260}>
      {(theme) => (
        <AreaChart
          data={points}
          margin={{ top: 4, right: 8, left: 8, bottom: 0 }}
        >
          <defs>
            <linearGradient id={`${tooltipId}-fill`} x1="0" y1="0" x2="0" y2="1">
              <stop
                offset="5%"
                stopColor="var(--accent)"
                stopOpacity={0.25}
              />
              <stop
                offset="95%"
                stopColor="var(--accent)"
                stopOpacity={0.03}
              />
            </linearGradient>
            <linearGradient
              id={`${tooltipId}-fill-prev`}
              x1="0"
              y1="0"
              x2="0"
              y2="1"
            >
              <stop
                offset="5%"
                stopColor="var(--text-muted)"
                stopOpacity={0.15}
              />
              <stop
                offset="95%"
                stopColor="var(--text-muted)"
                stopOpacity={0}
              />
            </linearGradient>
          </defs>

          <CartesianGrid
            strokeDasharray="3 3"
            stroke={theme.gridColor}
            vertical={false}
          />

          <XAxis
            dataKey="label"
            tick={{ fill: theme.axisColor, fontSize: 11 }}
            axisLine={false}
            tickLine={false}
          />

          <YAxis
            tick={{ fill: theme.axisColor, fontSize: 11 }}
            axisLine={false}
            tickLine={false}
            tickFormatter={(v: number) =>
              v >= 1000 ? `${(v / 1000).toFixed(1)}k` : String(v)
            }
            width={48}
          />

          <Tooltip
            contentStyle={theme.tooltipContentStyle}
            labelStyle={theme.tooltipLabelStyle}
            itemStyle={theme.tooltipItemStyle}
            formatter={(value) => [formatKwh(Number(value)), '']}
          />

          {/* previous period */}
          <Area
            type="monotone"
            dataKey="previousValue"
            name="Previous period"
            stroke="var(--text-muted)"
            strokeWidth={1.5}
            strokeDasharray="4 2"
            fill={`url(#${tooltipId}-fill-prev)`}
            dot={false}
            activeDot={false}
          />

          {/* current period */}
          <Area
            type="monotone"
            dataKey="value"
            name="This period"
            stroke="var(--accent)"
            strokeWidth={2}
            fill={`url(#${tooltipId}-fill)`}
            dot={false}
            activeDot={{ r: 4, fill: 'var(--accent)' }}
          />
        </AreaChart>
      )}
    </ChartWrapper>
  );
}

// ─── main page ────────────────────────────────────────────────────────────────

const MemoConsumptionChart = memo(ConsumptionChart);

export default function ZoneDashboardPage() {
  const { t } = useTranslation();
  const { user } = useAuth();
  const zoneId = user?.zoneId ?? '';
  const zoneName = useZoneDisplayName(zoneId, user?.zoneName);
  const [chartRange, setChartRange] = useState<TimeRange>('month');
  const loadZone = useCallback((signal: AbortSignal) => getZoneById(zoneId, signal), [zoneId]);
  const loadDashboard = useCallback((signal: AbortSignal) => getZoneDashboard(zoneId, chartRange, signal), [chartRange, zoneId]);
  const loadBilling = useCallback((signal: AbortSignal) => getZoneBillingTotals(zoneId, signal), [zoneId]);
  const zoneRequest = usePolling(zoneId ? loadZone : null, 0);
  const dashboard = usePolling(zoneId ? loadDashboard : null, undefined, zoneId);
  const billing = usePolling(zoneId ? loadBilling : null, undefined, `${zoneId}-billing`);
  const zone = zoneRequest.data;
  const kpis = dashboard.data;
  const overviewLoading = zoneRequest.loading || dashboard.loading;
  const overviewError = (zoneRequest.error ?? dashboard.error)?.message;
  const handleRetry = () => {
    if (!zone) zoneRequest.refresh();
    dashboard.refresh();
  };
  const chartPoints = useMemo(() => downsampleChart(
    mapDashboardChart(kpis?.consumptionTrend ?? null), (point) => point.value,
  ), [kpis?.consumptionTrend]);

  if (overviewLoading) {
    return <ZoneDashboardSkeleton />;
  }

  // ── error state ───────────────────────────────────────────────────────────
  if (!zone || !kpis) {
    return (
      <section className="space-y-6">
        <PageHeader
          title={t('pageTitles.zoneDashboard')}
          subtitle={`Operations overview for ${zoneName ?? 'your zone'}`}
          actions={
            <button
              type="button"
              onClick={handleRetry}
              className="rounded-lg bg-[var(--accent)] px-4 py-2 text-sm font-medium text-white transition hover:opacity-90"
            >
              {t('actions.retry')}
            </button>
          }
        />

        <EmptyState
          title={t('messages.zoneDashboardFailed')}
          description={
            overviewError ?? 'No zone data was returned from the server.'
          }
          action={{ label: 'Try Again', onClick: handleRetry }}
        />
      </section>
    );
  }

  const activeRatio =
    kpis.totalMeters > 0
      ? Math.round((kpis.activeMeters / kpis.totalMeters) * 100)
      : 0;
  const consumptionDelta = calculateDeltaPercent(
    kpis.currentMonthConsumptionKwh,
    kpis.averageUsageKwh,
  );

  return (
    <section className="space-y-6">
      {/* ── header ── */}
      <PageHeader
        title={`${zone.name} ${t('pageTitles.zoneDashboard')}`}
        subtitle={`${zone.location} (${zone.pincode}) · Admin: ${zone.adminName ?? zone.adminId}`}
        className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)]"
        metadataBadge={<StatusBadge status={zone.status} />}
        actions={
          <>
            <LastSynced at={dashboard.lastSyncedAt} stale={Boolean(dashboard.error)} />
            <Link
              to={`/zone/meters?action=add&zoneId=${encodeURIComponent(zone.id)}`}
              className="inline-flex items-center rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] px-3.5 py-2 text-sm font-medium text-[var(--text-primary)] transition hover:bg-[var(--bg-card-hover)]"
            >
              {t('actions.addMeter')}
            </Link>
            <Link
              to="/zone/reports"
              className="inline-flex items-center rounded-lg bg-[var(--accent)] px-3.5 py-2 text-sm font-medium text-white transition hover:opacity-90"
            >
              {t('actions.generateReport')}
            </Link>
          </>
        }
      />

      {/* ── KPI stat cards ── */}
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">

        <StatCard
          title={t('columns.activeMeters')}
          value={kpis.activeMeters}
          trend={{
            value: `${activeRatio}%`,
            direction: activeRatio >= 80 ? 'up' : 'flat',
            tone: activeRatio >= 80 ? 'positive' : 'neutral',
            description: `${kpis.maintenanceMeters} maintenance · ${kpis.inactiveMeters} inactive`,
          }}
          icon={
            <svg
              className="h-5 w-5"
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              strokeWidth={1.75}
            >
              <path
                d="M22 11.08V12a10 10 0 11-5.93-9.14"
                strokeLinecap="round"
              />
              <path
                d="M22 4L12 14.01l-3-3"
                strokeLinecap="round"
                strokeLinejoin="round"
              />
            </svg>
          }
        />

        <StatCard
          title={t('pageTitles.averageUsageMonth')}
          value={formatKwh(kpis.averageUsageKwh)}
          trend={
            consumptionDelta !== null
              ? {
                  value: `${Math.abs(consumptionDelta)}%`,
                  direction:
                    consumptionDelta > 0
                      ? 'up'
                      : consumptionDelta < 0
                        ? 'down'
                        : 'flat',
                  tone: consumptionDelta < 0 ? 'positive' : 'neutral',
                  description: 'vs monthly average',
                }
              : undefined
          }
          description={
            consumptionDelta === null ? 'Current billing period' : undefined
          }
          icon={
            <svg
              className="h-5 w-5"
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              strokeWidth={1.75}
            >
              <path d="M13 2L4 14h7l-1 8 9-12h-7l1-8z" strokeLinejoin="round" />
            </svg>
          }
        />

        <StatCard
          title={t('pageTitles.pendingAlerts')}
          value={kpis.pendingStatusAlerts}
          trend={{
            value: `${kpis.pendingAlerts} open`,
            direction: kpis.pendingStatusAlerts > 0 ? 'up' : 'flat',
            tone: kpis.pendingStatusAlerts > 0 ? 'negative' : 'positive',
            description: `${kpis.tamperedMeters} tamper alert(s)`,
          }}
          icon={
            <svg
              className="h-5 w-5"
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              strokeWidth={1.75}
            >
              <path
                d="M18 8a6 6 0 10-12 0c0 7-3 9-3 9h18s-3-2-3-9"
                strokeLinejoin="round"
              />
              <path
                d="M13.73 21a2 2 0 01-3.46 0"
                strokeLinecap="round"
              />
            </svg>
          }
        />

        <StatCard
          title={t('pageTitles.criticalAlerts')}
          value={kpis.criticalAlerts}
          description="Non-resolved critical alerts"
          icon={<span aria-hidden="true" className="text-lg">!</span>}
        />
      </div>

      <section className="space-y-4" aria-labelledby="zone-billing-summary">
        <h2 id="zone-billing-summary" className="text-lg font-semibold text-[var(--text-primary)]">
          {t('pageTitles.billingRevenueSummary')}
        </h2>
        {billing.error ? (
          <div
            role="alert"
            className="flex flex-wrap items-center justify-between gap-3 rounded-lg border border-[var(--status-danger-border)] bg-[var(--status-danger-bg)] p-3 text-sm text-[var(--status-danger-text)]"
          >
            <span>{billing.error.message}</span>
            <button
              type="button"
              onClick={billing.refresh}
              className="font-medium underline"
            >
              {t('actions.retry')}
            </button>
          </div>
        ) : null}
        {billing.loading && !billing.data ? (
          <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
            {Array.from({ length: 3 }, (_, index) => <SkeletonCard key={index} />)}
          </div>
        ) : billing.data ? (
          <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
            <StatCard
              title={t('pageTitles.totalBilled')}
              value={formatMoney(billing.data.currentMonthBillTotal)}
              description={t('pageTitles.currentMonthBilling')}
            />
            <StatCard
              title={t('pageTitles.revenueCollected')}
              value={formatMoney(billing.data.currentMonthPaidTotal)}
              description={t('pageTitles.currentMonthBilling')}
            />
            <StatCard
              title={t('pageTitles.revenueOutstanding')}
              value={formatMoney(billing.data.outstandingBillTotal)}
              description={t('pageTitles.allOutstandingPeriods')}
            />
          </div>
        ) : null}
      </section>

      {/* ── consumption trend chart ── */}
      <ChartCard
        title={t('pageTitles.consumptionTrend')}
        description="kWh consumed over the selected period (dashed = previous period)"
        actions={
          <TimeRangeToggle value={chartRange} onChange={setChartRange} />
        }
      >
        <MemoConsumptionChart points={chartPoints} />
      </ChartCard>

    </section>
  );
}
