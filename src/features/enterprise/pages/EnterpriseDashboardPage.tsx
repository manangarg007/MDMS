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
  TimeRangeToggle,
} from "../../../shared/components";
import { Skeleton, SkeletonCard } from "../../../shared/components/loading";
import { EnterpriseZoneMap } from "../components/EnterpriseZoneMap";
import { EnterpriseZoneMap } from "../components/EnterpriseZoneMap";
import type { Alert, ChartSeriesPoint, TimeRange } from "../../../shared/types";
import type {
  ZoneConsumptionPeriod,
  ZoneConsumptionTotal,
} from "../../../shared/utils/chartGrouping";
import {
  getEnterpriseConsumptionTrend,
  getEnterpriseDashboardOverview,
  getEnterpriseZoneConsumptionHeatmap,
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
  const gradientId = useId();

  if (points.length === 0) {
    return (
      <EmptyState
        title="No consumption data"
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
  if (items.length === 0) {
    return (
      <EmptyState
        title="No zone comparison data"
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
  if (zones.length === 0) {
    return (
      <EmptyState
        title="No zone readings for this period"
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

export default function EnterpriseDashboardPage() {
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
  const [heatmapPeriod, setHeatmapPeriod] =
    useState<ZoneConsumptionPeriod>("month");
  const [heatmapData, setHeatmapData] = useState<
    Record<ZoneConsumptionPeriod, ZoneConsumptionTotal[]>
  >({
    month: [],
    year: [],
  });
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
            : "Unable to load enterprise dashboard metrics. Check that JSON Server is running.";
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
        const data = await getEnterpriseZoneConsumptionHeatmap(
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
          title="Enterprise Dashboard"
          subtitle="Organization-wide summary across all distribution zones, smart meters, and alerts."
          actions={
            <button
              type="button"
              onClick={handleRetry}
              className="rounded-lg bg-[var(--accent)] px-4 py-2 text-sm font-medium text-white transition hover:opacity-90"
            >
              Retry
            </button>
          }
        />

        <EmptyState
          title="Could not load enterprise dashboard"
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
        title="Enterprise Dashboard"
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
              Manage Zones
            </Link>
            <Link
              to="/enterprise/alerts"
              className="inline-flex items-center rounded-lg bg-[var(--accent)] px-3.5 py-2 text-sm font-medium text-white transition hover:opacity-90"
            >
              View Alerts
            </Link>
          </>
        }
      />

      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard
          title="Total Zones"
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
          title="Total Meters"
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
          title="Critical Alerts"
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
          title="Enterprise Consumption Trend"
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
          title="Enterprise Consumption Trend"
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
          title="Cross-Zone Consumption Comparison"
          description={`Total consumption by zone (${chartRange}).`}
          actions={
            <Link
              to="/enterprise/zones"
              className="text-sm font-medium text-[var(--accent-text)] hover:underline"
            >
              Explore zones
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
        title="Enterprise Zone Map"
        description="Hover over or select a zone marker to view users, this month's consumption, and critical alerts."
      >
        <EnterpriseZoneMap zones={zoneComparison} />
      </ChartCard>

      <ChartCard
        title="Zone Consumption Heat Map"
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
        {heatmapLoading ? (
          <Skeleton className="h-48 w-full rounded-lg" />
        ) : heatmapError ? (
          <EmptyState
            title="Could not load zone consumption"
            description={heatmapError}
            action={{ label: "Retry", onClick: handleRetry }}
            className="min-h-44"
          />
        ) : (
          <ZoneConsumptionHeatMap
            zones={heatmapData[heatmapPeriod]}
            period={heatmapPeriod}
          />
        )}
      </ChartCard>

      <ChartCard
        title="Enterprise Zone Map"
        description="Hover over or select a zone marker to view users, this month's consumption, and critical alerts."
      >
        <EnterpriseZoneMap zones={zoneComparison} />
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
            View all alerts
          </Link>
        </div>

        {recentCriticalAlerts.length === 0 ? (
          <EmptyState
            title="No critical alerts"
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
