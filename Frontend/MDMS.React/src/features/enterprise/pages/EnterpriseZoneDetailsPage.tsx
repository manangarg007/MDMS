import { downsampleChart } from '../../../shared/utils/downsampleChart';
import { useTranslation } from 'react-i18next';
import axios from 'axios';
import { useCallback, useEffect, useId, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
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
  Tabs,
  TimeRangeToggle,
} from '../../../shared/components';
import { Skeleton, SkeletonCard } from '../../../shared/components/loading';
import type { ChartSeriesPoint, Meter, TimeRange, User } from '../../../shared/types';
import {
  getEnterpriseMetersPage,
  getEnterpriseUsersPage,
  getEnterpriseZoneDetails,
} from '../services';
import type { EnterpriseZoneDetails } from '../types';

const PREVIEW_LIMIT = 5;

function formatKwh(value: number): string {
  return `${new Intl.NumberFormat('en-IN', { maximumFractionDigits: 1 }).format(value)} kWh`;
}

function ZoneDetailsSkeleton() {
  return (
    <div className="space-y-6" aria-label="Loading zone details">
      <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)]">
        <Skeleton className="mb-2 h-4 w-36" />
        <Skeleton className="mb-2 h-7 w-56" />
        <Skeleton className="h-4 w-80" />
      </div>

      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        {Array.from({ length: 4 }, (_, index) => (
          <SkeletonCard key={index} />
        ))}
      </div>

      <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)]">
        <Skeleton className="mb-4 h-5 w-48" />
        <Skeleton className="h-64 w-full rounded-lg" />
      </div>

      <div className="grid gap-6 lg:grid-cols-2">
        <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)]">
          <Skeleton className="mb-4 h-5 w-36" />
          <div className="space-y-3">
            {Array.from({ length: 3 }, (_, index) => (
              <Skeleton key={index} className="h-12 w-full rounded-lg" />
            ))}
          </div>
        </div>
        <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)]">
          <Skeleton className="mb-4 h-5 w-36" />
          <div className="space-y-3">
            {Array.from({ length: 3 }, (_, index) => (
              <Skeleton key={index} className="h-12 w-full rounded-lg" />
            ))}
          </div>
        </div>
      </div>
    </div>
  );
}

interface ZoneConsumptionChartProps {
  points: ChartSeriesPoint[];
}

function ZoneConsumptionChart({ points }: ZoneConsumptionChartProps) {
  const { t } = useTranslation();
  const gradientId = useId();

  if (points.length === 0) {
    return (
      <EmptyState
        title={t('messages.noConsumption')}
        description="No trend data is available for this zone and time range."
        className="min-h-44"
      />
    );
  }

  return (
    <ChartWrapper height={260}>
      {(theme) => (
        <AreaChart data={downsampleChart(points, (point) => point.value)} margin={{ top: 4, right: 8, left: 8, bottom: 0 }}>
          <defs>
            <linearGradient id={`${gradientId}-fill`} x1="0" y1="0" x2="0" y2="1">
              <stop offset="5%" stopColor="var(--accent)" stopOpacity={0.25} />
              <stop offset="95%" stopColor="var(--accent)" stopOpacity={0.03} />
            </linearGradient>
            <linearGradient id={`${gradientId}-prev`} x1="0" y1="0" x2="0" y2="1">
              <stop offset="5%" stopColor="var(--text-muted)" stopOpacity={0.15} />
              <stop offset="95%" stopColor="var(--text-muted)" stopOpacity={0} />
            </linearGradient>
          </defs>

          <CartesianGrid strokeDasharray="3 3" stroke={theme.gridColor} vertical={false} />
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
            tickFormatter={(v: number) => (v >= 1000 ? `${(v / 1000).toFixed(1)}k` : String(v))}
            width={48}
          />
          <Tooltip
            contentStyle={theme.tooltipContentStyle}
            labelStyle={theme.tooltipLabelStyle}
            itemStyle={theme.tooltipItemStyle}
            formatter={(value) => [formatKwh(Number(value)), '']}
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
            activeDot={{ r: 4, fill: 'var(--accent)' }}
          />
        </AreaChart>
      )}
    </ChartWrapper>
  );
}

export default function EnterpriseZoneDetailsPage() {
  const { t } = useTranslation();
  const { zoneId = '' } = useParams<{ zoneId: string }>();

  const [details, setDetails] = useState<EnterpriseZoneDetails | null>(null);
  const [scopedMeters, setScopedMeters] = useState<Meter[]>([]);
  const [scopedUsers, setScopedUsers] = useState<User[]>([]);
  const [chartRange, setChartRange] = useState<TimeRange>('month');
  const [activeZoneTab, setActiveZoneTab] = useState<'meters' | 'users'>('meters');
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [reloadCount, setReloadCount] = useState(0);

  const handleRetry = useCallback(() => {
    setReloadCount((current) => current + 1);
  }, []);

  useEffect(() => {
    if (!zoneId) {
      return undefined;
    }

    const controller = new AbortController();
    let cancelled = false;

    async function loadZoneDetails() {
      setLoading(true);
      setError(null);

      try {
        const [zoneDetails, metersPage, usersPage] = await Promise.all([
          getEnterpriseZoneDetails(zoneId, chartRange, controller.signal),
          getEnterpriseMetersPage(
            { zoneId, page: 1, limit: PREVIEW_LIMIT, sortBy: 'meterNumber', sortOrder: 'asc' },
            controller.signal,
          ),
          getEnterpriseUsersPage(
            { zoneId, page: 1, limit: PREVIEW_LIMIT, sortBy: 'name', sortOrder: 'asc' },
            controller.signal,
          ),
        ]);

        if (!cancelled) {
          setDetails(zoneDetails);
          setScopedMeters(metersPage.data);
          setScopedUsers(usersPage.data);
        }
      } catch (err: unknown) {
        if (cancelled || axios.isCancel(err) || controller.signal.aborted) {
          return;
        }
        const message =
          err instanceof Error ? err.message : 'Unable to load zone details.';
        setError(message);
      } finally {
        if (!cancelled) {
          setLoading(false);
        }
      }
    }

    void loadZoneDetails();

    return () => {
      cancelled = true;
      controller.abort();
    };
  }, [zoneId, chartRange, reloadCount]);

  if (!zoneId) {
    return (
      <section className="space-y-6">
        <PageHeader
          title={t('pageTitles.zoneDetails')}
          breadcrumb={
            <Link to="/enterprise/zones" className="text-[var(--accent-text)] hover:underline">
              ← Back to Zone Management
            </Link>
          }
        />
        <EmptyState
          title={t('messages.missingZoneId')}
          description="No zone ID was provided in the route."
        />
      </section>
    );
  }

  if (loading && !details) {
    return <ZoneDetailsSkeleton />;
  }

  if (error || !details) {
    return (
      <section className="space-y-6">
        <PageHeader
          title={t('pageTitles.zoneDetails')}
          breadcrumb={
            <Link to="/enterprise/zones" className="text-[var(--accent-text)] hover:underline">
              ← Back to Zone Management
            </Link>
          }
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
          title={t('messages.zoneDetailsFailed')}
          description={error ?? `No details found for zone ${zoneId}.`}
          action={{ label: 'Try Again', onClick: handleRetry }}
        />
      </section>
    );
  }

  const { zone } = details;
  const periodConsumptionKwh = details.consumptionTrend.reduce(
    (sum, point) => sum + point.value,
    0,
  );
  const activeRatio =
    details.metersCount > 0
      ? Math.round((details.activeMetersCount / details.metersCount) * 100)
      : 0;

  return (
    <section className="space-y-6">
      <PageHeader
        title={`${zone.name} Zone`}
        subtitle={`${zone.location} · Pincode ${zone.pincode}${zone.description ? ` · ${zone.description}` : ''}`}
        className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)]"
        breadcrumb={
          <Link to="/enterprise/zones" className="text-[var(--accent-text)] hover:underline">
            ← Back to Zone Management
          </Link>
        }
        metadataBadge={
          <div className="flex items-center gap-2">
            <span className="rounded-md border border-[var(--border-subtle)] bg-[var(--bg-subtle)] px-2 py-0.5 font-mono text-xs font-semibold text-[var(--text-secondary)]">
              {zone.id}
            </span>
            <StatusBadge status={zone.status === 'deactivated' ? 'inactive' : zone.status} />
          </div>
        }
        actions={
          <>
            <Link
              to="/enterprise/meters"
              className="inline-flex items-center rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-subtle)] px-3.5 py-2 text-sm font-medium text-[var(--text-primary)] transition hover:bg-[var(--bg-card-hover)]"
            >
              {t('common.allMeters')}
            </Link>
            <Link
              to="/enterprise/users"
              className="inline-flex items-center rounded-lg bg-[var(--accent)] px-3.5 py-2 text-sm font-medium text-white transition hover:opacity-90"
            >
              {t('common.allUsers')}
            </Link>
          </>
        }
      />

      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard
          title={t('pageTitles.metersInZone')}
          value={details.metersCount}
          trend={{
            value: `${activeRatio}% active`,
            direction: activeRatio >= 80 ? 'up' : 'flat',
            tone: activeRatio >= 80 ? 'positive' : 'neutral',
            description: `${details.activeMetersCount} active`,
          }}
        />

        <StatCard
          title={t('pageTitles.zoneUsers')}
          value={details.usersCount}
          description={`Admin: ${details.admin?.name ?? zone.adminName ?? zone.adminId}`}
        />

        <StatCard
          title={t('columns.openAlerts')}
          value={details.openAlertsCount}
          description="Pending & acknowledged alerts"
        />

        <StatCard
          title={t('columns.consumption')}
          value={formatKwh(periodConsumptionKwh)}
          description={`Selected range: ${chartRange}`}
        />
      </div>

      <ChartCard
        title={t('pageTitles.zoneConsumptionTrend')}
        description={`Energy usage profile for ${zone.name} (${zone.id}).`}
        actions={
          <TimeRangeToggle
            value={chartRange}
            onChange={setChartRange}
            ariaLabel="Select zone consumption time range"
          />
        }
      >
        <ZoneConsumptionChart points={details.consumptionTrend} />
      </ChartCard>

      <section className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)]">
        <Tabs
          id="enterprise-zone-content-tabs"
          ariaLabel="Zone meters and users"
          activeTabId={activeZoneTab}
          onChange={(tabId) => setActiveZoneTab(tabId as 'meters' | 'users')}
          tabs={([
            { id: 'meters', label: 'Meters', count: details.metersCount, panelId: 'enterprise-zone-meters-panel' },
            { id: 'users', label: 'Users', count: details.usersCount, panelId: 'enterprise-zone-users-panel' },
          ]).map((tab) => ({ ...tab, label: t(tab.label, { defaultValue: tab.label }) }))}
        />

        {activeZoneTab === 'meters' ? (
          <section
            id="enterprise-zone-meters-panel"
            role="tabpanel"
            aria-labelledby="enterprise-zone-content-tabs-tab-meters"
            className="pt-5"
          >
          <div className="mb-4 flex items-center justify-between gap-2">
            <div>
              <h2 className="text-base font-semibold text-[var(--text-primary)]">
                Scoped Meters Preview
              </h2>
              <p className="text-sm text-[var(--text-secondary)]">
                Showing up to {PREVIEW_LIMIT} meters assigned to {zone.name}.
              </p>
            </div>
            <Link
              to="/enterprise/meters"
              className="text-sm font-medium text-[var(--accent-text)] hover:underline"
            >
              {t('actions.viewAll')}
            </Link>
          </div>

          {scopedMeters.length === 0 ? (
            <EmptyState
              title={t('messages.noMeters')}
              description="No smart meters are currently assigned to this zone."
              className="min-h-36"
            />
          ) : (
            <ul className="space-y-2.5">
              {scopedMeters.map((meter) => (
                <li
                  key={meter.id}
                  className="flex items-center justify-between gap-3 rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-surface)] px-4 py-3"
                >
                  <div className="min-w-0">
                    <p className="truncate text-sm font-medium text-[var(--text-primary)]">
                      {meter.meterNumber}
                    </p>
                    <p className="truncate text-xs text-[var(--text-secondary)]">
                      {meter.ownerName ?? meter.ownerId} · {meter.tariffCategory}
                    </p>
                  </div>
                  <div className="flex shrink-0 items-center gap-2.5">
                    <span className="text-xs font-medium text-[var(--text-secondary)]">
                      {formatKwh(meter.lastReading)}
                    </span>
                    <StatusBadge
                      status={meter.status === 'deactivated' ? 'inactive' : meter.status}
                      size="sm"
                    />
                  </div>
                </li>
              ))}
            </ul>
          )}
          </section>
        ) : (
          <section
            id="enterprise-zone-users-panel"
            role="tabpanel"
            aria-labelledby="enterprise-zone-content-tabs-tab-users"
            className="pt-5"
          >
          <div className="mb-4 flex items-center justify-between gap-2">
            <div>
              <h2 className="text-base font-semibold text-[var(--text-primary)]">
                Scoped Users Preview
              </h2>
              <p className="text-sm text-[var(--text-secondary)]">
                Showing up to {PREVIEW_LIMIT} users assigned to {zone.name}.
              </p>
            </div>
            <Link
              to="/enterprise/users"
              className="text-sm font-medium text-[var(--accent-text)] hover:underline"
            >
              {t('actions.viewAll')}
            </Link>
          </div>

          {scopedUsers.length === 0 ? (
            <EmptyState
              title={t('messages.noUsers')}
              description="No users are currently assigned to this zone."
              className="min-h-36"
            />
          ) : (
            <ul className="space-y-2.5">
              {scopedUsers.map((user) => (
                <li
                  key={user.id}
                  className="flex items-center justify-between gap-3 rounded-lg border border-[var(--border-subtle)] bg-[var(--bg-surface)] px-4 py-3"
                >
                  <div className="min-w-0">
                    <p className="truncate text-sm font-medium text-[var(--text-primary)]">
                      {user.name}
                    </p>
                    <p className="truncate text-xs text-[var(--text-secondary)]">
                      {user.email} · {user.role}
                    </p>
                  </div>
                  <StatusBadge
                    status={user.status === 'deactivated' ? 'inactive' : user.status}
                    size="sm"
                  />
                </li>
              ))}
            </ul>
          )}
          </section>
        )}
      </section>
    </section>
  );
}
