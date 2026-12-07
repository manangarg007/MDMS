import { useTranslation } from 'react-i18next';
import axios from "axios";
import { useCallback, useEffect, useId, useState } from "react";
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
import type { Alert, ChartSeriesPoint, TimeRange } from "../../../shared/types";
import type { ZoneDailyConsumptionDto } from "../../../services/api/reportsApi";
import {
  getEnterpriseConsumptionTrend,
  getEnterpriseDashboardOverview,
  getEnterpriseZoneDailyConsumption,
  getEnterpriseZoneComparison,
} from "../services";
import type { EnterpriseDashboardOverview, ZoneComparisonItem } from "../types";

function formatKwh(value: number): string {
  return `${new Intl.NumberFormat("en-IN", { maximumFractionDigits: 1 }).format(value)} kWh`;
}

function formatExactKwh(value: number): string {
  return `${new Intl.NumberFormat("en-IN", {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  }).format(value)} kWh`;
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
  items: ZoneComparisonItem[];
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
  readings: ZoneDailyConsumptionDto[];
}

function ZoneConsumptionHeatMap({
  readings,
}: ZoneConsumptionHeatMapProps) {
  const { t, i18n } = useTranslation();
  if (readings.length === 0) {
    return (
      <EmptyState
        title={t('messages.noZoneReadings')}
        description={t('map.noDailyHeatmapData')}
        className="min-h-44"
      />
    );
  }

  const zonesById = new Map<string, string>();
  const consumptionByCell = new Map<string, number>();
  const dates = [...new Set(readings.map((reading) => reading.date))].sort();
  for (const reading of readings) {
    zonesById.set(reading.zoneId, reading.zoneName);
    consumptionByCell.set(`${reading.date}:${reading.zoneId}`, reading.consumptionKwh);
  }
  const zones = [...zonesById].map(([zoneId, zoneName]) => ({ zoneId, zoneName }))
    .sort((left, right) => left.zoneName.localeCompare(right.zoneName));
  const consumptions = readings.map((reading) => reading.consumptionKwh);
  const lowestConsumption = Math.min(...consumptions);
  const highestConsumption = Math.max(...consumptions);
  const dayFormatter = new Intl.DateTimeFormat(i18n.resolvedLanguage || i18n.language, {
    day: 'numeric', month: 'short', timeZone: 'UTC',
  });

  return (
    <div className="space-y-3">
      <div
        role="region"
        aria-label={t('map.dailyHeatmapAriaLabel')}
        tabIndex={0}
        className="overflow-x-scroll rounded-lg border border-[var(--border-subtle)] focus-visible:outline focus-visible:outline-2 focus-visible:outline-[var(--focus-ring)]"
      >
        <table className="min-w-max border-separate border-spacing-1 text-sm" aria-label={t('map.dailyHeatmapAriaLabel')}>
          <thead>
            <tr>
              <th scope="col" className="sticky left-0 z-20 min-w-40 bg-[var(--bg-card)] px-3 py-2 text-left text-xs font-semibold uppercase tracking-wide text-[var(--text-muted)]">
                {t('common.zone')}
              </th>
              {dates.map((date) => (
                <th key={date} scope="col" className="min-w-28 px-2 py-2 text-center text-xs font-semibold text-[var(--text-secondary)]">
                  {dayFormatter.format(new Date(`${date}T00:00:00Z`))}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {zones.map((zone) => (
              <tr key={zone.zoneId}>
                <th scope="row" className="sticky left-0 z-10 max-w-48 truncate bg-[var(--bg-card)] px-3 py-1.5 text-left text-xs font-medium text-[var(--text-secondary)]" title={zone.zoneName}>
                  {zone.zoneName}
                </th>
                {dates.map((date) => {
                  const consumption = consumptionByCell.get(`${date}:${zone.zoneId}`) ?? 0;
                  const ratio = highestConsumption === lowestConsumption
                    ? 0.5
                    : Math.max(0, Math.min(1,
                      (consumption - lowestConsumption) / (highestConsumption - lowestConsumption)));
                  const intensity = Math.round(12 + ratio * 63);
                  const formatted = formatExactKwh(consumption);
                  return (
                    <td key={date} className="p-0.5">
                      <div
                        role="img"
                        aria-label={t('map.dailyHeatmapCell', { date: dayFormatter.format(new Date(`${date}T00:00:00Z`)), zone: zone.zoneName, consumption: formatted })}
                        title={`${zone.zoneName} · ${formatted}`}
                        className="flex min-h-9 min-w-28 items-center justify-end rounded px-2 text-xs font-medium tabular-nums text-[var(--text-primary)]"
                        style={{ backgroundColor: `color-mix(in srgb, #f97316 ${intensity}%, var(--bg-surface))` }}
                      >
                        {formatted}
                      </div>
                    </td>
                  );
                })}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <div
        role="img"
        aria-label={t('map.heatmapScaleAriaLabel')}
        className="mt-4 flex items-center gap-3 text-xs text-[var(--text-secondary)]"
      >
        <span>{t('map.lower')}</span>
        <span
          aria-hidden="true"
          className="h-2.5 flex-1 rounded-full"
          style={{
            backgroundImage:
              "linear-gradient(to right, color-mix(in srgb, #f97316 12%, var(--bg-surface)), color-mix(in srgb, #f97316 75%, var(--bg-surface)))",
          }}
        />
        <span>{t('map.higher')}</span>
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

export default function EnterpriseDashboardPage() {
  const { t } = useTranslation();
  const [overview, setOverview] = useState<EnterpriseDashboardOverview | null>(
    null,
  );
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [reloadCount, setReloadCount] = useState(0);

  const [chartRange, setChartRange] = useState<TimeRange>("month");
  const [trendPoints, setTrendPoints] = useState<ChartSeriesPoint[]>([]);
  const [zoneComparison, setZoneComparison] = useState<ZoneComparisonItem[]>(
    [],
  );
  const [chartLoading, setChartLoading] = useState(false);
  const [heatmapData, setHeatmapData] = useState<ZoneDailyConsumptionDto[]>([]);
  const [heatmapLoading, setHeatmapLoading] = useState(true);
  const [heatmapError, setHeatmapError] = useState<string | null>(null);

  const handleRetry = useCallback(() => {
    setReloadCount((prev) => prev + 1);
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    let cancelled = false;

    async function loadOverview() {
      setLoading(true);
      setError(null);

      try {
        const data = await getEnterpriseDashboardOverview(
          "month",
          controller.signal,
        );
        if (!cancelled) {
          setOverview(data);
          setTrendPoints(data.consumptionTrend);
          setZoneComparison(data.zoneComparison);
          setChartRange("month");
        }
      } catch (err: unknown) {
        if (cancelled || axios.isCancel(err) || controller.signal.aborted) {
          return;
        }
        const message =
          err instanceof Error
            ? err.message
            : "Unable to load enterprise dashboard metrics.";
        setError(message);
      } finally {
        if (!cancelled) {
          setLoading(false);
        }
      }
    }

    void loadOverview();

    return () => {
      cancelled = true;
      controller.abort();
    };
  }, [reloadCount]);

  useEffect(() => {
    if (!overview) return;
    if (
      chartRange === "month" &&
      trendPoints.length > 0 &&
      zoneComparison.length > 0
    ) {
      return;
    }

    const controller = new AbortController();
    let cancelled = false;

    async function loadRangeData() {
      setChartLoading(true);
      try {
        const [nextTrend, nextZones] = await Promise.all([
          getEnterpriseConsumptionTrend(chartRange, controller.signal),
          getEnterpriseZoneComparison(chartRange, controller.signal),
        ]);
        if (!cancelled) {
          setTrendPoints(nextTrend);
          setZoneComparison(nextZones);
        }
      } catch {
        // Keep existing series if range switch fails
      } finally {
        if (!cancelled) {
          setChartLoading(false);
        }
      }
    }

    void loadRangeData();

    return () => {
      cancelled = true;
      controller.abort();
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [chartRange]);

  useEffect(() => {
    const controller = new AbortController();
    let cancelled = false;

    async function loadHeatmapData() {
      setHeatmapLoading(true);
      setHeatmapError(null);
      try {
        const now = new Date();
        const fromDate = new Date(Date.UTC(now.getUTCFullYear(), now.getUTCMonth() - 1, 1))
          .toISOString()
          .slice(0, 10);
        const toDate = new Date(Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), 0))
          .toISOString()
          .slice(0, 10);
        const data = await getEnterpriseZoneDailyConsumption(
          fromDate,
          toDate,
          controller.signal,
        );
        if (!cancelled) setHeatmapData(data);
      } catch (err: unknown) {
        if (cancelled || controller.signal.aborted || axios.isCancel(err))
          return;
        setHeatmapError(
          err instanceof Error
            ? err.message
            : "Unable to load zone consumption readings.",
        );
      } finally {
        if (!cancelled) setHeatmapLoading(false);
      }
    }

    void loadHeatmapData();
    return () => {
      cancelled = true;
      controller.abort();
    };
  }, [reloadCount]);

  if (loading) {
    return <EnterpriseDashboardSkeleton />;
  }

  if (error || !overview) {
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
            error ?? "No enterprise metrics were returned from the server."
          }
          action={{ label: "Try Again", onClick: handleRetry }}
        />
      </section>
    );
  }

  const { kpis, recentCriticalAlerts } = overview;
  const activeRatio =
    kpis.totalMeters > 0
      ? Math.round((kpis.activeMeters / kpis.totalMeters) * 100)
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

      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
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
            description: `${kpis.activeMeters} active · ${kpis.tamperedMeters} tampered`,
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
      </div>

      <div>
        <ChartCard
          title={t('pageTitles.enterpriseConsumptionTrend')}
          description={`Total usage across all meters (${chartRange}).`}
          actions={
            <TimeRangeToggle value={chartRange} onChange={setChartRange} />
          }
        >
          {chartLoading ? (
            <Skeleton className="h-[260px] w-full rounded-lg" />
          ) : (
            <OrgConsumptionChart points={trendPoints} />
          )}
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
          {chartLoading ? (
            <Skeleton className="h-[260px] w-full rounded-lg" />
          ) : (
            <ZoneComparisonChart items={zoneComparison} />
          )}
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
        description={t('map.dailyHeatmapDescription')}
      >
        {heatmapLoading ? (
          <Skeleton className="h-48 w-full rounded-lg" />
        ) : heatmapError ? (
          <EmptyState
            title={t('messages.zoneConsumptionFailed')}
            description={heatmapError}
            action={{ label: "Retry", onClick: handleRetry }}
            className="min-h-44"
          />
        ) : (
          <ZoneConsumptionHeatMap
            readings={heatmapData}
          />
        )}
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
