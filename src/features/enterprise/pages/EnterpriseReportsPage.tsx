import axios from 'axios';
import { useCallback, useEffect, useId, useState } from 'react';
import {
  Area,
  AreaChart,
  Bar,
  BarChart,
  CartesianGrid,
  Legend,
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
  useToast,
} from '../../../shared/components';
import { Skeleton, SkeletonCard } from '../../../shared/components/loading';
import type { ChartSeriesPoint, TimeRange, Zone } from '../../../shared/types';
import { getEnterpriseReportOverview, getEnterpriseZonesPage } from '../services';
import type {
  EnterpriseBillingMonthPoint,
  EnterpriseReportOverview,
  EnterpriseZoneReportRow,
} from '../types';

type ReportTabId = 'consumption' | 'billing' | 'zones';

const REPORT_TABS = [
  { id: 'consumption', label: 'Consumption', panelId: 'ent-report-consumption-panel' },
  { id: 'billing', label: 'Revenue & Billing', panelId: 'ent-report-billing-panel' },
  { id: 'zones', label: 'Zone Comparison', panelId: 'ent-report-zones-panel' },
] as const;

function formatKwh(value: number): string {
  return `${new Intl.NumberFormat('en-IN', { maximumFractionDigits: 1 }).format(value)} kWh`;
}

function formatInr(value: number): string {
  return new Intl.NumberFormat('en-IN', {
    style: 'currency',
    currency: 'INR',
    maximumFractionDigits: 0,
  }).format(value);
}

function escapeCsvCell(value: string | number): string {
  return `"${String(value).replaceAll('"', '""')}"`;
}

function saveDownload(fileName: string, content: string, mimeType: string) {
  const url = URL.createObjectURL(new Blob([content], { type: mimeType }));
  const link = document.createElement('a');
  link.href = url;
  link.download = fileName;
  link.click();
  window.setTimeout(() => URL.revokeObjectURL(url), 1000);
}

function isReportTabId(value: string): value is ReportTabId {
  return value === 'consumption' || value === 'billing' || value === 'zones';
}

function ReportsSkeleton() {
  return (
    <div className="space-y-6" aria-label="Loading enterprise reports">
      <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)]">
        <Skeleton className="mb-2 h-7 w-60" />
        <Skeleton className="h-4 w-80" />
      </div>
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        {Array.from({ length: 4 }, (_, index) => (
          <SkeletonCard key={index} />
        ))}
      </div>
      <div className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)]">
        <Skeleton className="mb-4 h-5 w-48" />
        <Skeleton className="h-72 w-full rounded-lg" />
      </div>
    </div>
  );
}

function ConsumptionChart({ points }: { points: ChartSeriesPoint[] }) {
  const gradientId = useId();

  if (points.length === 0) {
    return (
      <EmptyState
        title="No consumption data"
        description="No consumption trend points are available for the selected zone and range."
        className="min-h-48"
      />
    );
  }

  return (
    <ChartWrapper height={300}>
      {(theme) => (
        <AreaChart data={points} margin={{ top: 8, right: 12, left: 4, bottom: 0 }}>
          <defs>
            <linearGradient id={`${gradientId}-fill`} x1="0" y1="0" x2="0" y2="1">
              <stop offset="5%" stopColor="var(--accent)" stopOpacity={0.25} />
              <stop offset="95%" stopColor="var(--accent)" stopOpacity={0.02} />
            </linearGradient>
          </defs>
          <CartesianGrid stroke={theme.gridColor} strokeDasharray="3 3" vertical={false} />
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
            fill="none"
            dot={false}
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

function BillingChart({ points }: { points: EnterpriseBillingMonthPoint[] }) {
  if (points.length === 0) {
    return (
      <EmptyState
        title="No billing data"
        description="No billing records matched the selected filter."
        className="min-h-48"
      />
    );
  }

  return (
    <ChartWrapper height={300}>
      {(theme) => (
        <BarChart data={points} margin={{ top: 8, right: 12, left: 4, bottom: 0 }}>
          <CartesianGrid stroke={theme.gridColor} strokeDasharray="3 3" vertical={false} />
          <XAxis
            dataKey="month"
            tick={{ fill: theme.axisColor, fontSize: 11 }}
            axisLine={false}
            tickLine={false}
          />
          <YAxis
            tick={{ fill: theme.axisColor, fontSize: 11 }}
            axisLine={false}
            tickLine={false}
            tickFormatter={(v: number) => (v >= 1000 ? `${(v / 1000).toFixed(0)}k` : String(v))}
            width={52}
          />
          <Tooltip
            contentStyle={theme.tooltipContentStyle}
            labelStyle={theme.tooltipLabelStyle}
            itemStyle={theme.tooltipItemStyle}
            formatter={(value) => [formatInr(Number(value)), '']}
          />
          <Legend />
          <Bar dataKey="paidAmount" name="Paid" stackId="a" fill="var(--status-success)" radius={[0, 0, 0, 0]} />
          <Bar dataKey="pendingAmount" name="Pending" stackId="a" fill="var(--status-warning)" radius={[0, 0, 0, 0]} />
          <Bar dataKey="overdueAmount" name="Overdue" stackId="a" fill="var(--status-danger)" radius={[4, 4, 0, 0]} />
        </BarChart>
      )}
    </ChartWrapper>
  );
}

function ZoneComparisonChart({ rows }: { rows: EnterpriseZoneReportRow[] }) {
  if (rows.length === 0) {
    return (
      <EmptyState
        title="No zone comparison data"
        description="No zones matched the selected filter."
        className="min-h-48"
      />
    );
  }

  return (
    <ChartWrapper height={300}>
      {(theme) => (
        <BarChart data={rows} margin={{ top: 8, right: 12, left: 4, bottom: 0 }}>
          <CartesianGrid stroke={theme.gridColor} strokeDasharray="3 3" vertical={false} />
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
            tickFormatter={(v: number) => (v >= 1000 ? `${(v / 1000).toFixed(1)}k` : String(v))}
            width={52}
          />
          <Tooltip
            contentStyle={theme.tooltipContentStyle}
            labelStyle={theme.tooltipLabelStyle}
            itemStyle={theme.tooltipItemStyle}
            formatter={(value, name) => [
              name === 'Consumption (kWh)' ? formatKwh(Number(value)) : formatInr(Number(value)),
              String(name),
            ]}
          />
          <Legend />
          <Bar dataKey="totalConsumptionKwh" name="Consumption (kWh)" fill="var(--accent)" radius={[4, 4, 0, 0]} />
        </BarChart>
      )}
    </ChartWrapper>
  );
}

export default function EnterpriseReportsPage() {
  const { showToast } = useToast();

  const [zones, setZones] = useState<Zone[]>([]);
  const [selectedZoneId, setSelectedZoneId] = useState<string>('all');
  const [range, setRange] = useState<TimeRange>('month');
  const [activeTab, setActiveTab] = useState<ReportTabId>('consumption');

  const [overview, setOverview] = useState<EnterpriseReportOverview | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [reloadCount, setReloadCount] = useState(0);

  const handleRetry = useCallback(() => {
    setReloadCount((current) => current + 1);
  }, []);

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
        if (cancelled || axios.isCancel(err) || controller.signal.aborted) return;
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

    async function loadReport() {
      setLoading(true);
      setError(null);

      try {
        const data = await getEnterpriseReportOverview(
          { zoneId: selectedZoneId, range },
          controller.signal,
        );
        if (!cancelled) {
          setOverview(data);
        }
      } catch (err: unknown) {
        if (cancelled || axios.isCancel(err) || controller.signal.aborted) return;
        const message =
          err instanceof Error ? err.message : 'Unable to load enterprise reports.';
        setError(message);
      } finally {
        if (!cancelled) {
          setLoading(false);
        }
      }
    }

    void loadReport();

    return () => {
      cancelled = true;
      controller.abort();
    };
  }, [selectedZoneId, range, reloadCount]);

  function handleExportCsv() {
    if (!overview) return;

    const header = [
      'Zone ID',
      'Zone Name',
      'Status',
      'Total Meters',
      'Active Meters',
      'Consumption (kWh)',
      'Billed (INR)',
      'Paid (INR)',
      'Outstanding (INR)',
      'Open Alerts',
    ].join(',');

    const rows = overview.zoneRows.map((row) =>
      [
        escapeCsvCell(row.zoneId),
        escapeCsvCell(row.zoneName),
        escapeCsvCell(row.status),
        row.totalMeters,
        row.activeMeters,
        row.totalConsumptionKwh,
        row.billedAmount,
        row.paidAmount,
        row.outstandingAmount,
        row.openAlerts,
      ].join(','),
    );

    saveDownload(
      `enterprise-report-${selectedZoneId}-${range}.csv`,
      [header, ...rows].join('\n'),
      'text/csv;charset=utf-8',
    );
    showToast({ type: 'success', message: 'Exported enterprise report as CSV.' });
  }

  function handleExportJson() {
    if (!overview) return;

    saveDownload(
      `enterprise-report-${selectedZoneId}-${range}.json`,
      JSON.stringify(overview, null, 2),
      'application/json;charset=utf-8',
    );
    showToast({ type: 'success', message: 'Exported enterprise report as JSON.' });
  }

  if (loading && !overview) {
    return <ReportsSkeleton />;
  }

  if (error || !overview) {
    return (
      <section className="space-y-6">
        <PageHeader
          title="Reports & Analytics"
          subtitle="Organization-wide consumption, revenue, and cross-zone performance."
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
          title="Could not load enterprise reports"
          description={error ?? 'No report data was returned from the server.'}
          action={{ label: 'Try Again', onClick: handleRetry }}
        />
      </section>
    );
  }

  return (
    <section className="space-y-6">
      <PageHeader
        title="Reports & Analytics"
        subtitle="Compare energy consumption, billing collections, and operational health across zones."
        actions={
          <div className="flex flex-wrap items-center gap-2">
            <button
              type="button"
              onClick={handleExportCsv}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3.5 py-2 text-sm font-medium text-[var(--text-primary)] transition hover:bg-[var(--bg-subtle)]"
            >
              Export CSV
            </button>
            <button
              type="button"
              onClick={handleExportJson}
              className="rounded-lg bg-[var(--accent)] px-3.5 py-2 text-sm font-semibold text-white transition hover:bg-[var(--accent-hover)]"
            >
              Export JSON
            </button>
          </div>
        }
      />

      <section
        aria-label="Report filters"
        className="flex flex-col gap-4 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-4 shadow-[var(--shadow-sm)] sm:flex-row sm:items-end sm:justify-between"
      >
        <label className="flex w-full max-w-sm flex-col gap-1 text-xs font-medium text-[var(--text-secondary)]">
          Zone
          <select
            aria-label="Filter report by zone"
            value={selectedZoneId}
            onChange={(event) => setSelectedZoneId(event.target.value)}
            className="w-full rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 text-sm text-[var(--text-primary)] outline-none focus:border-[var(--accent)] focus:ring-2 focus:ring-[var(--focus-ring)]"
          >
            <option value="all">All zones</option>
            {zones.map((zone) => (
              <option key={zone.id} value={zone.id}>
                {zone.name} ({zone.id})
              </option>
            ))}
          </select>
        </label>
        <div className="min-w-0">
          <span className="mb-1 block text-xs font-medium text-[var(--text-secondary)]">
            Time range
          </span>
          <TimeRangeToggle
            value={range}
            onChange={setRange}
            ariaLabel="Select report time range"
          />
        </div>
      </section>

      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <StatCard
          title="Total Consumption"
          value={formatKwh(overview.totalConsumptionKwh)}
          description={`Range: ${range}`}
        />
        <StatCard
          title="Total Billed"
          value={formatInr(overview.totalBilledAmount)}
          description="Across selected zones"
        />
        <StatCard
          title="Collected Revenue"
          value={formatInr(overview.totalPaidAmount)}
          description="Paid invoices"
        />
        <StatCard
          title="Outstanding"
          value={formatInr(overview.totalOutstandingAmount)}
          description="Pending & overdue"
        />
      </div>

      <Tabs
        id="enterprise-reports-tabs"
        tabs={[...REPORT_TABS]}
        activeTabId={activeTab}
        onChange={(tabId) => {
          if (isReportTabId(tabId)) setActiveTab(tabId);
        }}
        ariaLabel="Enterprise report views"
      />

      {activeTab === 'consumption' ? (
        <div
          id="ent-report-consumption-panel"
          role="tabpanel"
          className="space-y-6"
        >
          <ChartCard
            title="Consumption Trend"
            description={`Energy usage over the selected ${range} window.`}
          >
            <ConsumptionChart points={overview.trend} />
          </ChartCard>

          <section className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)]">
            <h2 className="mb-4 text-base font-semibold text-[var(--text-primary)]">
              Consumption Summary by Zone
            </h2>
            <div className="overflow-x-auto">
              <table className="w-full min-w-[640px] text-left text-sm">
                <thead>
                  <tr className="border-b border-[var(--border-subtle)] text-xs uppercase text-[var(--text-muted)]">
                    <th className="py-2.5 pr-4">Zone</th>
                    <th className="py-2.5 pr-4">Status</th>
                    <th className="py-2.5 pr-4 text-right">Total Meters</th>
                    <th className="py-2.5 pr-4 text-right">Active Meters</th>
                    <th className="py-2.5 text-right">Consumption</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[var(--border-subtle)]">
                  {overview.zoneRows.map((row) => (
                    <tr key={row.zoneId}>
                      <td className="py-3 pr-4 font-medium text-[var(--text-primary)]">
                        {row.zoneName} ({row.zoneId})
                      </td>
                      <td className="py-3 pr-4">
                        <StatusBadge
                          status={row.status === 'deactivated' ? 'inactive' : row.status}
                          size="sm"
                        />
                      </td>
                      <td className="py-3 pr-4 text-right text-[var(--text-secondary)]">
                        {row.totalMeters}
                      </td>
                      <td className="py-3 pr-4 text-right text-[var(--text-secondary)]">
                        {row.activeMeters}
                      </td>
                      <td className="py-3 text-right font-medium text-[var(--text-primary)]">
                        {formatKwh(row.totalConsumptionKwh)}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>
        </div>
      ) : null}

      {activeTab === 'billing' ? (
        <div
          id="ent-report-billing-panel"
          role="tabpanel"
          className="space-y-6"
        >
          <ChartCard
            title="Monthly Billing & Collections"
            description="Paid, pending, and overdue invoice totals by billing month."
          >
            <BillingChart points={overview.billingByMonth} />
          </ChartCard>

          <section className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)]">
            <h2 className="mb-4 text-base font-semibold text-[var(--text-primary)]">
              Monthly Revenue Breakdown
            </h2>
            <div className="overflow-x-auto">
              <table className="w-full min-w-[680px] text-left text-sm">
                <thead>
                  <tr className="border-b border-[var(--border-subtle)] text-xs uppercase text-[var(--text-muted)]">
                    <th className="py-2.5 pr-4">Month</th>
                    <th className="py-2.5 pr-4 text-right">Bills</th>
                    <th className="py-2.5 pr-4 text-right">Billed</th>
                    <th className="py-2.5 pr-4 text-right">Paid</th>
                    <th className="py-2.5 pr-4 text-right">Pending</th>
                    <th className="py-2.5 text-right">Overdue</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[var(--border-subtle)]">
                  {overview.billingByMonth.map((row) => (
                    <tr key={row.month}>
                      <td className="py-3 pr-4 font-medium text-[var(--text-primary)]">
                        {row.month}
                      </td>
                      <td className="py-3 pr-4 text-right text-[var(--text-secondary)]">
                        {row.billCount}
                      </td>
                      <td className="py-3 pr-4 text-right font-medium text-[var(--text-primary)]">
                        {formatInr(row.billedAmount)}
                      </td>
                      <td className="py-3 pr-4 text-right text-[var(--status-success-text)]">
                        {formatInr(row.paidAmount)}
                      </td>
                      <td className="py-3 pr-4 text-right text-[var(--status-warning-text)]">
                        {formatInr(row.pendingAmount)}
                      </td>
                      <td className="py-3 text-right text-[var(--status-danger-text)]">
                        {formatInr(row.overdueAmount)}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>
        </div>
      ) : null}

      {activeTab === 'zones' ? (
        <div
          id="ent-report-zones-panel"
          role="tabpanel"
          className="space-y-6"
        >
          <ChartCard
            title="Cross-Zone Consumption Comparison"
            description={`Energy usage comparison across zones (${range}).`}
          >
            <ZoneComparisonChart rows={overview.zoneRows} />
          </ChartCard>

          <section className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 shadow-[var(--shadow-sm)]">
            <h2 className="mb-4 text-base font-semibold text-[var(--text-primary)]">
              Zone Performance Matrix
            </h2>
            <div className="overflow-x-auto">
              <table className="w-full min-w-[820px] text-left text-sm">
                <thead>
                  <tr className="border-b border-[var(--border-subtle)] text-xs uppercase text-[var(--text-muted)]">
                    <th className="py-2.5 pr-4">Zone</th>
                    <th className="py-2.5 pr-4">Status</th>
                    <th className="py-2.5 pr-4 text-right">Meters</th>
                    <th className="py-2.5 pr-4 text-right">Consumption</th>
                    <th className="py-2.5 pr-4 text-right">Billed</th>
                    <th className="py-2.5 pr-4 text-right">Paid</th>
                    <th className="py-2.5 pr-4 text-right">Outstanding</th>
                    <th className="py-2.5 text-right">Open Alerts</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[var(--border-subtle)]">
                  {overview.zoneRows.map((row) => (
                    <tr key={row.zoneId}>
                      <td className="py-3 pr-4 font-medium text-[var(--text-primary)]">
                        {row.zoneName} ({row.zoneId})
                      </td>
                      <td className="py-3 pr-4">
                        <StatusBadge
                          status={row.status === 'deactivated' ? 'inactive' : row.status}
                          size="sm"
                        />
                      </td>
                      <td className="py-3 pr-4 text-right text-[var(--text-secondary)]">
                        {row.activeMeters}/{row.totalMeters}
                      </td>
                      <td className="py-3 pr-4 text-right font-medium text-[var(--text-primary)]">
                        {formatKwh(row.totalConsumptionKwh)}
                      </td>
                      <td className="py-3 pr-4 text-right text-[var(--text-secondary)]">
                        {formatInr(row.billedAmount)}
                      </td>
                      <td className="py-3 pr-4 text-right text-[var(--status-success-text)]">
                        {formatInr(row.paidAmount)}
                      </td>
                      <td className="py-3 pr-4 text-right text-[var(--text-secondary)]">
                        {formatInr(row.outstandingAmount)}
                      </td>
                      <td className="py-3 text-right font-medium text-[var(--text-primary)]">
                        {row.openAlerts}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>
        </div>
      ) : null}
    </section>
  );
}
