import { useTranslation } from 'react-i18next';
import { memo, useCallback, useId, useMemo, useState } from "react";
import { Link } from "react-router-dom";
import {
  Area,
  AreaChart,
  Bar,
  BarChart,
  CartesianGrid,
  Tooltip,
  XAxis,
  YAxis,
} from "recharts";
import {
  ChartCard,
  ChartWrapper,
  EmptyState,
  PageHeader,
  StatCard,
  StatusBadge,
  TimeRangeToggle,
} from "../../../shared/components";
import { Skeleton, SkeletonCard } from "../../../shared/components/loading";
import { EnterpriseZoneMap } from "../components/EnterpriseZoneMap";
import { generateMonthlyBills, type GeneratedBillSummary } from '../../billing/billingService';
import { getEnterpriseBillingTotals } from '../services/enterpriseDashboardService';
import type { Alert, ChartSeriesPoint, TimeRange } from "../../../shared/types";
import type {
  ZoneConsumptionPeriod,
  ZoneConsumptionTotal,
} from "../../../shared/utils/chartGrouping";
import { getEnterpriseDashboard, mapDashboardChart } from "../../../services/api/dashboardApi";
import { mapAlertDto } from "../../../services/api/alertsApi";
import { LastSynced } from "../../../shared/components/LastSynced";
import { usePolling } from "../../../shared/hooks/usePolling";
import { downsampleChart } from "../../../shared/utils/downsampleChart";
import { formatNumber } from "../../../shared/utils/localeFormatters";

function formatKwh(value: number): string {
  return `${formatNumber(value, { maximumFractionDigits: 1 })} kWh`;
}

function formatMoney(value: number): string {
  return new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR' }).format(value);
}

function formatExactKwh(value: number): string {
  return `${formatNumber(value, {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  })} kWh`;
}

function formatRelativeTime(isoString: string): string {
  const diffMs = Date.now() - new Date(isoString).getTime();
  const diffMins = Math.max(0, Math.floor(diffMs / 60_000));
  if (diffMins < 60) return `${diffMins}m ago`;
  const diffHrs = Math.floor(diffMins / 60);
  if (diffHrs < 24) return `${diffHrs}h ago`;
  const diffDays = Math.floor(diffHrs / 24);
  return `${diffDays}d ago`;
}

function EnterpriseDashboardSkeleton() {
  return (
    <div className="space-y-6" aria-label="Loading enterprise dashboard">
      <div className="flex flex-col gap-4 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)] sm:flex-row sm:items-center sm:justify-between">
        <div className="space-y-2.5">
          <Skeleton className="h-7 w-64" />
          <Skeleton className="h-4 w-80" />
        </div>
        <div className="flex gap-2">
          <Skeleton className="h-9 w-32 rounded-lg" />
          <Skeleton className="h-9 w-28 rounded-lg" />
        </div>
      </div>

      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
        {Array.from({ length: 4 }, (_, index) => (
          <SkeletonCard key={index} />
        ))}
      </div>

      <div className="grid gap-6 lg:grid-cols-2">
        <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)]">
          <Skeleton className="mb-4 h-5 w-48" />
          <Skeleton className="h-64 w-full rounded-lg" />
        </div>
        <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)]">
          <Skeleton className="mb-4 h-5 w-48" />
          <Skeleton className="h-64 w-full rounded-lg" />
        </div>
      </div>

      <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)]">
        <Skeleton className="mb-4 h-5 w-44" />
        <div className="space-y-3">
          {Array.from({ length: 3 }, (_, index) => (
            <Skeleton key={index} className="h-14 w-full rounded-lg" />
          ))}
        </div>
      </div>
    </div>
  );
}

interface OrgConsumptionChartProps {
  points: ChartSeriesPoint[];
}

export function OrgConsumptionChart({ points }: OrgConsumptionChartProps) {
  const { t } = useTranslation();
  const gradientId = useId();

  if (points.length === 0) {
    return (
      <EmptyState
        title={t('messages.noConsumption')}
        description="No organization-wide trend data is available for this range."
        className="min-h-44"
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
            <linearGradient
              id={`${gradientId}-fill`}
              x1="0"
              y1="0"
              x2="0"
              y2="1"
            >
              <stop offset="5%" stopColor="var(--accent)" stopOpacity={0.25} />
              <stop offset="95%" stopColor="var(--accent)" stopOpacity={0.03} />
            </linearGradient>
            <linearGradient
              id={`${gradientId}-prev`}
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
            formatter={(value) => [formatKwh(Number(value)), ""]}
          />

          <Area
            type="monotone"
            dataKey="previousValue"
            name="Previous period"
            stroke="var(--text-muted)"
            strokeWidth={1.5}
            strokeDasharray="4 2"
            fill={`url(#${gradientId}-prev)`}
            dot={false}
            activeDot={false}
          />

          <Area
            type="monotone"
            dataKey="value"
            name="This period"
            stroke="var(--accent)"
            strokeWidth={2}
            fill={`url(#${gradientId}-fill)`}
            dot={false}
            activeDot={{ r: 4, fill: "var(--accent)" }}
          />
        </AreaChart>
      )}
    </ChartWrapper>
  );
}

interface ZoneComparisonChartProps {
  items: ZoneConsumptionTotal[];
}

function ZoneComparisonChart({ items }: ZoneComparisonChartProps) {
  const { t } = useTranslation();
  if (items.length === 0) {
    return (
      <EmptyState
        title={t('messages.noZoneComparison')}
        description="No zone consumption metrics are available for this range."
        className="min-h-44"
      />
    );
  }

  return (
    <ChartWrapper height={260}>
      {(theme) => (
        <BarChart
          data={items}
          margin={{ top: 4, right: 8, left: 8, bottom: 0 }}
        >
          <CartesianGrid
            strokeDasharray="3 3"
            stroke={theme.gridColor}
            vertical={false}
          />
          <XAxis
            dataKey="zoneName"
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
            formatter={(value) => [formatKwh(Number(value)), "Consumption"]}
          />
          <Bar
            dataKey="consumptionKwh"
            name="Consumption"
            fill="var(--accent)"
            radius={[6, 6, 0, 0]}
          />
        </BarChart>
      )}
    </ChartWrapper>
  );
}

interface ZoneConsumptionHeatMapProps {
  zones: ZoneConsumptionTotal[];
  period: ZoneConsumptionPeriod;
}

function ZoneConsumptionHeatMap({
  zones,
  period,
}: ZoneConsumptionHeatMapProps) {
  const { t } = useTranslation();
  if (zones.length === 0) {
    return (
      <EmptyState
        title={t('messages.noZoneReadings')}
        description={`No meter readings are available for ${period === "month" ? "this month" : "this year"}.`}
        className="min-h-44"
      />
    );
  }

  const highestConsumption = Math.max(
    ...zones.map((zone) => zone.consumptionKwh),
  );
  const orderedZones = [...zones].sort(
    (left, right) => right.consumptionKwh - left.consumptionKwh,
  );

  return (
    <div>
      <div className="grid grid-cols-2 gap-3 sm:grid-cols-3 xl:grid-cols-4">
        {orderedZones.map((zone, index) => {
          const intensity =
            highestConsumption > 0
              ? Math.round(18 + (zone.consumptionKwh / highestConsumption) * 65)
              : 0;
          const tooltipId = `zone-consumption-tooltip-${index}`;
          return (
            <div key={zone.zoneId} className="group relative min-w-0">
              <div
                role="img"
                tabIndex={0}
                aria-label={`${zone.zoneName}: ${formatExactKwh(zone.consumptionKwh)} consumed.`}
                aria-describedby={tooltipId}
                className="flex min-h-24 flex-col justify-between rounded-lg border border-[var(--border-subtle)] p-3 shadow-[var(--shadow-sm)] outline-none transition hover:-translate-y-0.5 hover:shadow-[var(--shadow-md)] focus-visible:ring-2 focus-visible:ring-[var(--focus-ring)]"
                style={{
                  backgroundColor:
                    zone.consumptionKwh > 0
                      ? `color-mix(in srgb, var(--accent) ${intensity}%, var(--bg-surface))`
                      : "var(--bg-subtle)",
                }}
              >
                <span className="truncate text-sm font-medium text-[var(--text-primary)]">
                  {zone.zoneName}
                </span>
                <span className="mt-3 text-sm font-semibold tabular-nums text-[var(--text-primary)]">
                  {formatExactKwh(zone.consumptionKwh)}
                </span>
              </div>
              <div
                id={tooltipId}
                role="tooltip"
                className="pointer-events-none absolute bottom-[calc(100%+0.5rem)] left-1/2 z-10 w-max max-w-56 -translate-x-1/2 rounded-md bg-[var(--text-primary)] px-3 py-2 text-xs font-medium text-[var(--bg-surface)] opacity-0 shadow-[var(--shadow-md)] transition-opacity group-hover:opacity-100 group-focus-within:opacity-100"
              >
                {zone.zoneName} ({zone.zoneId}):{" "}
                {formatExactKwh(zone.consumptionKwh)}
              </div>
            </div>
          );
        })}
      </div>
      <div
        role="img"
        aria-label="Consumption intensity scale from lower to higher"
        className="mt-4 flex items-center gap-3 text-xs text-[var(--text-secondary)]"
      >
        <span>Lower</span>
        <span
          aria-hidden="true"
          className="h-2.5 flex-1 rounded-full"
          style={{
            backgroundImage:
              "linear-gradient(to right, var(--bg-subtle), color-mix(in srgb, var(--accent) 83%, var(--bg-surface)))",
          }}
        />
        <span>Higher</span>
      </div>
    </div>
  );
}

interface CriticalAlertRowProps {
  alert: Alert;
}

function CriticalAlertRow({ alert }: CriticalAlertRowProps) {
  return (
    <li className="flex flex-col gap-2 rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-surface)] px-4 py-3 sm:flex-row sm:items-center sm:justify-between">
      <div className="min-w-0 flex-1">
        <div className="flex flex-wrap items-center gap-2">
          <p className="truncate text-sm font-medium text-[var(--text-primary)]">
            {alert.title}
          </p>
          {alert.zoneName || alert.zoneId ? (
            <span className="rounded bg-[var(--bg-subtle)] px-2 py-0.5 text-xs font-medium text-[var(--text-secondary)]">
              {alert.zoneName ?? alert.zoneId}
            </span>
          ) : null}
        </div>
        <p className="mt-0.5 truncate text-xs text-[var(--text-secondary)]">
          {(alert.meterNumber ?? alert.meterId)
            ? `Meter ${alert.meterNumber ?? alert.meterId} · `
            : ""}
          {alert.message}
        </p>
      </div>

      <div className="flex shrink-0 items-center gap-2.5">
        <StatusBadge status={alert.severity} size="sm" />
        <StatusBadge status={alert.status} size="sm" />
        <span className="text-xs text-[var(--text-muted)]">
          {formatRelativeTime(alert.createdAt)}
        </span>
      </div>
    </li>
  );
}

const MemoOrgConsumptionChart = memo(OrgConsumptionChart);
const MemoZoneComparisonChart = memo(ZoneComparisonChart);

export default function EnterpriseDashboardPage() {
  const { t } = useTranslation();
  const [chartRange, setChartRange] = useState<TimeRange>("month");
  const [heatmapPeriod, setHeatmapPeriod] = useState<ZoneConsumptionPeriod>("month");
  const [billingMonth, setBillingMonth] = useState(() => {
    const now = new Date();
    return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}`;
  });
  const [generatingBills, setGeneratingBills] = useState(false);
  const [billingRun, setBillingRun] = useState<GeneratedBillSummary | null>(null);
  const [billingRunError, setBillingRunError] = useState<string | null>(null);
  const loadDashboard = useCallback((signal: AbortSignal) => getEnterpriseDashboard(chartRange, signal), [chartRange]);
  const dashboard = usePolling(loadDashboard, undefined, "enterprise-dashboard");
  const billing = usePolling(getEnterpriseBillingTotals);
  const { data, loading, error } = dashboard;
  const handleRetry = useCallback(() => {
    dashboard.refresh();
    billing.refresh();
  }, [billing, dashboard]);
  const handleGenerateBills = useCallback(async () => {
    setGeneratingBills(true);
    setBillingRun(null);
    setBillingRunError(null);
    try {
      const result = await generateMonthlyBills(billingMonth);
      setBillingRun(result);
      handleRetry();
    } catch (err: unknown) {
      setBillingRunError(err instanceof Error ? err.message : 'Bill generation failed.');
    } finally {
      setGeneratingBills(false);
    }
  }, [billingMonth, handleRetry]);
  const trendPoints = useMemo(() => downsampleChart(
    mapDashboardChart(data?.consumptionTrend ?? null), (point) => point.value,
  ), [data?.consumptionTrend]);
  const zoneComparison = useMemo(() => downsampleChart((data?.zoneConsumption ?? []).map((zone) => ({
    zoneId: zone.zoneId, zoneName: zone.zoneName, consumptionKwh: zone.rangeConsumptionKwh,
  })), (zone) => zone.consumptionKwh), [data?.zoneConsumption]);
  const heatmapZones = useMemo(() => downsampleChart((data?.zoneConsumption ?? []).map((zone) => ({
    zoneId: zone.zoneId,
    zoneName: zone.zoneName,
    consumptionKwh: heatmapPeriod === "month" ? zone.totalConsumptionKwh : zone.yearConsumptionKwh,
  })), (zone) => zone.consumptionKwh), [data?.zoneConsumption, heatmapPeriod]);

  if (loading) {
    return <EnterpriseDashboardSkeleton />;
  }

  if (!data) {
    return (
      <section className="space-y-6">
        <PageHeader
          title={t('pageTitles.enterpriseDashboard')}
          subtitle="Organization-wide summary across all distribution zones, smart meters, and alerts."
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
          title={t('messages.enterpriseDashboardFailed')}
          description={
            error?.message ?? "No enterprise metrics were returned from the server."
          }
          action={{ label: "Try Again", onClick: handleRetry }}
        />
      </section>
    );
  }

  const kpis = data;
  const billingTotals = billing.data ?? { monthlyRevenue: 0, paidRevenue: 0, outstandingRevenue: 0 };
  const recentCriticalAlerts = data.recentCriticalAlerts.map(mapAlertDto);
  const activeMeters = data.zoneConsumption.reduce((total, zone) => total + zone.activeMeters, 0);
  const tamperedMeters = data.zoneConsumption.reduce((total, zone) => total + zone.tamperedMeters, 0);
  const activeRatio =
    kpis.totalMeters > 0
      ? Math.round((activeMeters / kpis.totalMeters) * 100)
      : 0;
  return (
    <section className="space-y-6">
      <PageHeader
        title={t('pageTitles.enterpriseDashboard')}
        subtitle="Organization-wide telemetry, zone performance, revenue, and critical alerts."
        className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)]"
        metadataBadge={
          kpis.criticalAlerts > 0 ? (
            <StatusBadge
              status="critical"
              label={`${kpis.criticalAlerts} Critical Alert${kpis.criticalAlerts === 1 ? "" : "s"}`}
            />
          ) : (
            <StatusBadge status="active" label="All Systems Nominal" />
          )
        }
        actions={
          <>
            <LastSynced at={dashboard.lastSyncedAt} stale={Boolean(dashboard.error)} />
            <label className="sr-only" htmlFor="enterprise-billing-month">Billing month</label>
            <input
              id="enterprise-billing-month"
              type="month"
              value={billingMonth}
              onChange={(event) => setBillingMonth(event.target.value)}
              className="rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-surface)] px-3 py-2 text-sm text-[var(--text-primary)]"
            />
            <button
              type="button"
              onClick={() => void handleGenerateBills()}
              disabled={generatingBills || !billingMonth}
              className="inline-flex items-center rounded-lg bg-[var(--accent)] px-3.5 py-2 text-sm font-medium text-white transition hover:opacity-90 disabled:cursor-wait disabled:opacity-60"
            >
              {generatingBills ? 'Generating…' : 'Generate monthly bills'}
            </button>
            <Link
              to="/enterprise/zones"
              className="inline-flex items-center rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] px-3.5 py-2 text-sm font-medium text-[var(--text-primary)] transition hover:bg-[var(--bg-card-hover)]"
            >
              {t('actions.manageZones')}
            </Link>
            <Link
              to="/enterprise/alerts"
              className="inline-flex items-center rounded-lg bg-[var(--accent)] px-3.5 py-2 text-sm font-medium text-white transition hover:opacity-90"
            >
              {t('actions.viewAlerts')}
            </Link>
          </>
        }
      />

      {billingRun || billingRunError ? (
        <div role={billingRunError || (billingRun?.failed ?? 0) > 0 ? 'alert' : 'status'}
          className="rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-card)] px-4 py-3 text-sm text-[var(--text-primary)]">
          {billingRunError ?? `Billing run for ${billingMonth}: ${billingRun?.generated ?? 0} generated, ${billingRun?.skipped ?? 0} already present, ${billingRun?.failed ?? 0} failed.`}
          {billingRun?.failures.map((failure) => <p key={failure} className="mt-1 text-red-600">{failure}</p>)}
        </div>
      ) : null}

      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
        <StatCard
          title={t('columns.totalZones')}
          value={kpis.totalZones}
          description={`${kpis.activeZones} active · ${kpis.totalUsers} users`}
          icon={
            <svg
              className="h-5 w-5"
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              strokeWidth={1.75}
            >
              <path
                d="M3 9l9-6 9 6v11a1 1 0 01-1 1H4a1 1 0 01-1-1V9z"
                strokeLinejoin="round"
              />
              <path d="M9 21V12h6v9" strokeLinejoin="round" />
            </svg>
          }
        />

        <StatCard
          title={t('columns.totalMeters')}
          value={kpis.totalMeters}
          trend={{
            value: `${activeRatio}% active`,
            direction: activeRatio >= 80 ? "up" : "flat",
            tone: activeRatio >= 80 ? "positive" : "neutral",
            description: `${activeMeters} active · ${tamperedMeters} tampered`,
          }}
          icon={
            <svg
              className="h-5 w-5"
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              strokeWidth={1.75}
            >
              <circle cx="12" cy="12" r="9" />
              <path d="M12 12l4-3M12 7v2" strokeLinecap="round" />
            </svg>
          }
        />

        <StatCard
          title={t('pageTitles.criticalAlerts')}
          value={kpis.criticalAlerts}
          description="Across all distribution zones"
          icon={
            <svg
              className="h-5 w-5"
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              strokeWidth={1.75}
            >
              <path
                d="M6 4h12M6 9h12M9 4c3 0 5 2 5 5s-2 5-5 5H6l8 7"
                strokeLinecap="round"
                strokeLinejoin="round"
              />
            </svg>
          }
        />
        <StatCard title="Billed this month" value={formatMoney(billingTotals.monthlyRevenue)} description="From current month bills" />
        <StatCard title="Paid this month" value={formatMoney(billingTotals.paidRevenue)} description="Bills marked paid" />
        <StatCard title="Outstanding bills" value={formatMoney(billingTotals.outstandingRevenue)} description="Pending and overdue bills" />
      </div>

      <div>
        <ChartCard
          title={t('pageTitles.enterpriseConsumptionTrend')}
          description={`Total usage across all meters (${chartRange}).`}
          actions={
            <TimeRangeToggle value={chartRange} onChange={setChartRange} />
          }
        >
          <MemoOrgConsumptionChart points={trendPoints} />
        </ChartCard>
      </div>

      <div>
        <ChartCard
          title={t('pageTitles.crossZoneComparison')}
          description={`Total consumption by zone (${chartRange}).`}
          actions={
            <Link
              to="/enterprise/zones"
              className="text-sm font-medium text-[var(--accent-text)] hover:underline"
            >
              {t('actions.exploreZones')}
            </Link>
          }
        >
          <MemoZoneComparisonChart items={zoneComparison} />
        </ChartCard>
      </div>

      <ChartCard
        title={t('pageTitles.enterpriseZoneMap')}
        description={t('map.description')}
      >
        <EnterpriseZoneMap />
      </ChartCard>

      <ChartCard
        title={t('pageTitles.zoneHeatmap')}
        description={`Compare each zone's total meter consumption for ${heatmapPeriod === "month" ? "this month" : "this year"}.`}
        actions={
          <TimeRangeToggle
            value={heatmapPeriod}
            onChange={(period) => {
              if (period === "month" || period === "year")
                setHeatmapPeriod(period);
            }}
            options={[
              { value: "month", label: "This Month" },
              { value: "year", label: "This Year" },
            ]}
            ariaLabel="Select zone heat map period"
          />
        }
      >
        <ZoneConsumptionHeatMap zones={heatmapZones} period={heatmapPeriod} />
      </ChartCard>

      <section className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)]">
        <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
          <div>
            <h2 className="text-base font-semibold text-[var(--text-primary)]">
              Recent Critical Alerts
            </h2>
            <p className="text-sm text-[var(--text-secondary)]">
              Highest-priority incidents requiring attention across all zones.
            </p>
          </div>
          <Link
            to="/enterprise/alerts"
            className="text-sm font-medium text-[var(--accent-text)] hover:underline"
          >
            {t('actions.viewAllAlerts')}
          </Link>
        </div>

        {recentCriticalAlerts.length === 0 ? (
          <EmptyState
            title={t('messages.noCriticalAlerts')}
            description="There are no critical alerts across any zone right now."
            className="min-h-36"
          />
        ) : (
          <ul className="space-y-2.5">
            {recentCriticalAlerts.map((alert) => (
              <CriticalAlertRow key={alert.id} alert={alert} />
            ))}
          </ul>
        )}
      </section>
    </section>
  );
}
