import { downsampleChart } from '../../../shared/utils/downsampleChart';
import { useTranslation } from 'react-i18next';
import { useCallback, useEffect, useRef, useState } from "react";
import { useSearchParams } from "react-router-dom";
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
  Tabs,
  TimeRangeToggle,
  useToast,
} from "../../../shared/components";
import { BillsTable } from "../../../shared/components/BillsTable";
import type { ChartSeriesPoint, Meter, TimeRange } from "../../../shared/types";
import { downloadCsv, toCsv } from "../../../shared/utils/csv";
import { getConsumptionPeriod, isValidConsumptionPeriod } from "../../../shared/utils/reporting";
import { useAuth } from "../../auth/AuthContext";
import { useZoneDisplayName } from "../hooks/useZoneDisplayName";
import {
  getZoneBillingSummary,
  getZoneMeterOptions,
  getZoneReportSummary,
} from "../services";
import type { ZoneBillingSummary, ZoneReportData } from "../types";

const REPORT_TABS = [
  {
    id: "consumption",
    label: 'pageTitles.consumptionTrends',
    panelId: "zone-report-consumption-panel",
  },
  {
    id: "billing",
    label: 'pageTitles.billingAndRevenue',
    panelId: "zone-report-billing-panel",
  },
] as const;

interface DateRange {
  from: string;
  to: string;
}

function getDateRange(range: TimeRange): DateRange {
  const period = getConsumptionPeriod(range);
  return { from: period.fromDate, to: period.toDate };
}

import {
  formatCurrency as formatEnterpriseCurrency,
  formatNumber,
} from "../../../shared/utils/localeFormatters";

function formatKwh(value: number): string {
  return `${formatNumber(value, { maximumFractionDigits: 1 })} kWh`;
}

function formatCurrency(value: number): string {
  return formatEnterpriseCurrency(value, { maximumFractionDigits: 0 });
}

function saveDownload(fileName: string, content: string, mimeType: string) {
  const url = URL.createObjectURL(new Blob([content], { type: mimeType }));
  const link = document.createElement("a");
  link.href = url;
  link.download = fileName;
  link.click();
  window.setTimeout(() => URL.revokeObjectURL(url), 1000);
}

function escapeHtml(value: string | number): string {
  return String(value)
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;")
    .replaceAll('"', "&quot;")
    .replaceAll("'", "&#39;");
}

function openPrintDocument(title: string, body: string): boolean {
  const printWindow = window.open("", "_blank");
  if (!printWindow) return false;
  printWindow.document
    .write(`<!doctype html><html><head><title>${escapeHtml(title)}</title>
    <style>body{font:14px Arial,sans-serif;color:#172033;margin:32px}h1{font-size:22px}p{color:#475569}table{width:100%;border-collapse:collapse;margin-top:20px}th,td{border:1px solid #cbd5e1;padding:8px;text-align:left}th{background:#f1f5f9}.summary{display:flex;gap:28px;flex-wrap:wrap;margin:20px 0}.summary strong{display:block;margin-top:4px}</style>
    </head><body>${body}</body></html>`);
  printWindow.document.close();
  printWindow.focus();
  window.setTimeout(() => printWindow.print(), 250);
  return true;
}

function ConsumptionTrendChart({ points }: { points: ChartSeriesPoint[] }) {
  const { t } = useTranslation();
  if (points.length === 0) {
    return (
      <EmptyState
        title={t('messages.noConsumption')}
        description="No readings are available for this zone and time range."
        className="min-h-48"
      />
    );
  }

  return (
    <ChartWrapper height={300}>
      {(theme) => (
        <AreaChart
          data={downsampleChart(points, (point) => point.value)}
          margin={{ top: 8, right: 12, left: 4, bottom: 0 }}
        >
          <defs>
            <linearGradient
              id="zone-report-consumption-fill"
              x1="0"
              y1="0"
              x2="0"
              y2="1"
            >
              <stop offset="5%" stopColor="var(--accent)" stopOpacity={0.25} />
              <stop offset="95%" stopColor="var(--accent)" stopOpacity={0.02} />
            </linearGradient>
          </defs>
          <CartesianGrid
            stroke={theme.gridColor}
            strokeDasharray="3 3"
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
            tickFormatter={(value: number) =>
              value >= 1000 ? `${(value / 1000).toFixed(1)}k` : String(value)
            }
            width={48}
          />
          <Tooltip
            contentStyle={theme.tooltipContentStyle}
            labelStyle={theme.tooltipLabelStyle}
            itemStyle={theme.tooltipItemStyle}
          />
          <Area
            type="monotone"
            dataKey="value"
            name="Consumption (kWh)"
            stroke="var(--accent)"
            strokeWidth={2.5}
            fill="url(#zone-report-consumption-fill)"
            activeDot={{ r: 5 }}
          />
        </AreaChart>
      )}
    </ChartWrapper>
  );
}

function BillingSummaryChart({ summary }: { summary: ZoneBillingSummary }) {
  const { t } = useTranslation();
  if (summary.points.length === 0) {
    return (
      <EmptyState
        title={t('messages.noBilling')}
        description="No bills are available for this zone and time range."
        className="min-h-48"
      />
    );
  }

  // Billing points are monthly aggregates; downsampling would drop buckets and change totals.
  return (
    <ChartWrapper height={300}>
      {(theme) => (
        <BarChart
          data={summary.points}
          margin={{ top: 8, right: 12, left: 8, bottom: 0 }}
        >
          <CartesianGrid
            stroke={theme.gridColor}
            strokeDasharray="3 3"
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
            tickFormatter={(value: number) =>
              value >= 1000 ? `${(value / 1000).toFixed(0)}k` : String(value)
            }
            width={48}
          />
          <Tooltip
            contentStyle={theme.tooltipContentStyle}
            labelStyle={theme.tooltipLabelStyle}
            itemStyle={theme.tooltipItemStyle}
          />
          <Bar
            dataKey="paidAmount"
            name="Collected"
            fill="var(--status-success-text)"
            radius={[4, 4, 0, 0]}
          />
          <Bar
            dataKey="outstandingAmount"
            name="Outstanding"
            fill="var(--status-warning-text)"
            radius={[4, 4, 0, 0]}
          />
        </BarChart>
      )}
    </ChartWrapper>
  );
}

export default function ZoneReportsPage() {
  const { t } = useTranslation();
  const [searchParams, setSearchParams] = useSearchParams();
  const { user } = useAuth();
  const { showToast } = useToast();
  const zoneId = user?.zoneId ?? "";
  const zoneName = useZoneDisplayName(zoneId, user?.zoneId === zoneId ? user?.zoneName : undefined);
  const [range, setRange] = useState<TimeRange>("month");
  const [allMetersSelected, setAllMetersSelected] = useState(true);
  const [meterIds, setMeterIds] = useState<string[]>([]);
  const [dateRange, setDateRange] = useState<DateRange>(() =>
    getDateRange("month"),
  );
  const [report, setReport] = useState<ZoneReportData | null>(null);
  const [billing, setBilling] = useState<ZoneBillingSummary | null>(null);
  const [meters, setMeters] = useState<Meter[]>([]);
  const meterFilterRef = useRef<HTMLDetailsElement | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [reloadCount, setReloadCount] = useState(0);
  const invalidDateRange = !isValidConsumptionPeriod(range, dateRange.from, dateRange.to);

  const handleRangeChange = useCallback((nextRange: TimeRange) => {
    setRange(nextRange);
    setDateRange(getDateRange(nextRange));
  }, []);

  useEffect(() => {
    function closeWhenClickingOutside(event: PointerEvent) {
      const dropdown = meterFilterRef.current;
      if (
        dropdown?.open &&
        event.target instanceof Node &&
        !dropdown.contains(event.target)
      ) {
        dropdown.open = false;
      }
    }

    function closeOnEscape(event: KeyboardEvent) {
      const dropdown = meterFilterRef.current;
      if (event.key === "Escape" && dropdown?.open) {
        dropdown.open = false;
        dropdown.querySelector("summary")?.focus();
      }
    }

    document.addEventListener("pointerdown", closeWhenClickingOutside);
    document.addEventListener("keydown", closeOnEscape);
    return () => {
      document.removeEventListener("pointerdown", closeWhenClickingOutside);
      document.removeEventListener("keydown", closeOnEscape);
    };
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    let cancelled = false;

    async function loadReport() {
      if (!zoneId) {
        setError("Your account does not have an assigned zone.");
        setLoading(false);
        return;
      }
      if (invalidDateRange) {
        setError("Choose dates matching the selected day, week, month, or year period.");
        setLoading(false);
        return;
      }
      setLoading(true);
      setError(null);
      const query = {
        zoneId,
        ...(allMetersSelected ? {} : { meterIds }),
        from: dateRange.from,
        to: dateRange.to,
        range,
      };

      try {
        const [reportResult, billingResult, meterOptions] = await Promise.all([
          getZoneReportSummary(query, controller.signal),
          getZoneBillingSummary(query, controller.signal),
          getZoneMeterOptions(zoneId, controller.signal),
        ]);
        if (!cancelled) {
          setReport(reportResult);
          setBilling(billingResult);
          setMeters(meterOptions);
        }
      } catch (loadError: unknown) {
        if (cancelled || controller.signal.aborted) return;
        setError(
          loadError instanceof Error
            ? loadError.message
            : "Unable to load zone report data.",
        );
      } finally {
        if (!cancelled) setLoading(false);
      }
    }

    void loadReport();
    return () => {
      cancelled = true;
      controller.abort();
    };
  }, [
    allMetersSelected,
    dateRange.from,
    dateRange.to,
    invalidDateRange,
    meterIds,
    range,
    reloadCount,
    zoneId,
  ]);

  function exportReport(format: "csv" | "json" | "pdf") {
    if (!report || !billing) return;
    const exportData = {
      zoneId,
      zoneName,
      range,
      from: dateRange.from,
      to: dateRange.to,
      meterIds: allMetersSelected ? "all" : meterIds,
      summary: {
        meterCount: report.meterCount,
        totalConsumptionKwh: report.totalConsumptionKwh,
        averageConsumptionKwh: report.averageConsumptionKwh,
        billedAmount: billing.billedAmount,
        paidAmount: billing.paidAmount,
        outstandingAmount: billing.outstandingAmount,
        billCount: billing.billCount,
      },
      meters: report.summaryRows,
      billingByMonth: billing.points,
    };
    const filenameZone = zoneName?.replace(/[^\p{L}\p{N}]+/gu, "-").replace(/^-|-$/g, "");
    const reportTitle = zoneName ? `${zoneName} report` : "Zone report";
    const filename = `${filenameZone || "zone"}-report-${dateRange.from}-to-${dateRange.to}.${format}`;

    if (format === "pdf") {
      const summary = [
        ["Meters", report.meterCount],
        ["Consumption", `${formatKwh(report.totalConsumptionKwh)}`],
        ["Billed", formatCurrency(billing.billedAmount)],
        ["Collected", formatCurrency(billing.paidAmount)],
        ["Outstanding", formatCurrency(billing.outstandingAmount)],
      ];
      const summaryHtml = summary
        .map(
          ([label, value]) =>
            `<div>${escapeHtml(String(label))}<strong>${escapeHtml(String(value))}</strong></div>`,
        )
        .join("");
      const rowsHtml = report.summaryRows
        .map((row) => {
          const cells = [
            row.meterNumber,
            row.ownerName,
            row.totalConsumptionKwh,
            row.averageConsumptionKwh,
            row.status,
          ];
          return `<tr>${cells.map((cell) => `<td>${escapeHtml(cell)}</td>`).join("")}</tr>`;
        })
        .join("");
      const selectedMetersLabel =
        meterIds.length > 0
          ? `${meterIds.length} selected meter(s)`
          : "All meters";
      const body = `<h1>${escapeHtml(reportTitle)}</h1>
        <p>${escapeHtml(dateRange.from)} to ${escapeHtml(dateRange.to)} - ${selectedMetersLabel}</p>
        <div class="summary">${summaryHtml}</div>
        <table><thead><tr><th>Meter</th><th>Owner</th><th>Consumption (kWh)</th><th>Average (kWh)</th><th>Status</th></tr></thead>
        <tbody>${rowsHtml}</tbody></table>`;
      const printTitle = `${reportTitle} ${dateRange.from} to ${dateRange.to}`;
      if (!openPrintDocument(printTitle, body)) {
        showToast({
          type: "error",
          message: "Allow pop-ups to print or save this report as PDF.",
        });
      }
      return;
    }

    if (format === "json") {
      saveDownload(
        filename,
        JSON.stringify(exportData, null, 2),
        "application/json",
      );
      return;
    }

    const headers = [
      "Meter ID",
      "Meter number",
      "Owner",
      "Tariff",
      "Consumption (kWh)",
      "Average (kWh)",
      "Last reading (kWh)",
      "Status",
    ];
    const rows: Array<Array<string | number>> = [
      ...report.summaryRows.map((row) => [
        row.meterId,
        row.meterNumber,
        row.ownerName,
        row.tariffCategory,
        row.totalConsumptionKwh,
        row.averageConsumptionKwh,
        row.lastReading,
        row.status,
      ]),
      [],
      ["Billing summary", "Amount"],
      ["Billed", billing.billedAmount],
      ["Collected", billing.paidAmount],
      ["Outstanding", billing.outstandingAmount],
    ];
    const columns = headers.map((header, index) => ({ header, value: (row: Array<string | number>) => row[index] ?? '' }));
    downloadCsv(filename, toCsv(rows, columns));
  }

  const activeTab = searchParams.get("reportView") === "billing" ? "billing" : "consumption";

  function changeReportView(view: string) {
    const params = new URLSearchParams(window.location.search);
    params.set("reportView", view);
    setSearchParams(params);
  }

  return (
    <section className="space-y-6">
      <PageHeader
        title={t('pageTitles.zoneReports')}
        subtitle={`Consumption and billing summary for ${zoneName ?? "your zone"} (${dateRange.from} to ${dateRange.to}).`}
        actions={
          <div className="flex flex-wrap items-center gap-2">
            <button
              type="button"
              onClick={() => exportReport("csv")}
              disabled={loading || !report || !billing || invalidDateRange}
              className="rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 text-sm font-medium text-[var(--text-primary)] hover:bg-[var(--bg-subtle)] disabled:cursor-not-allowed disabled:opacity-50"
            >
              {t('buttons.exportCsv')}
            </button>
            <button
              type="button"
              onClick={() => exportReport("json")}
              disabled={loading || !report || !billing || invalidDateRange}
              className="rounded-lg bg-[var(--accent)] px-3 py-2 text-sm font-semibold text-white hover:bg-[var(--accent-hover)] disabled:cursor-not-allowed disabled:opacity-50"
            >
              {t('actions.exportJson')}
            </button>
            <button
              type="button"
              onClick={() => exportReport("pdf")}
              disabled={loading || !report || !billing || invalidDateRange}
              className="rounded-lg bg-[var(--accent)] px-3 py-2 text-sm font-semibold text-white hover:bg-[var(--accent-hover)] disabled:cursor-not-allowed disabled:opacity-50"
            >
              {t('actions.savePdf')}
            </button>
          </div>
        }
      />

      <section
        aria-label="Report filters"
        className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-4 shadow-[var(--shadow-sm)]"
      >
        <div className="mb-3 flex flex-wrap items-center justify-between gap-2">
          <div>
            <h2 className="text-sm font-semibold text-[var(--text-primary)]">
              {t('forms.filters')}
            </h2>
            <p className="text-xs text-[var(--text-secondary)]">
              Choose a period, date range, or meters to include.
            </p>
          </div>
          <TimeRangeToggle value={range} onChange={handleRangeChange} />
        </div>
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <label className="flex min-w-0 flex-col gap-1 text-xs font-medium text-[var(--text-secondary)]">
            From
            <input
              type="date"
              value={dateRange.from}
              max={dateRange.to}
              onChange={(event) =>
                setDateRange((current) => ({
                  ...current,
                  from: event.target.value,
                }))
              }
              className="min-w-0 rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 text-sm text-[var(--text-primary)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--focus-ring)]"
            />
          </label>
          <label className="flex min-w-0 flex-col gap-1 text-xs font-medium text-[var(--text-secondary)]">
            To
            <input
              type="date"
              value={dateRange.to}
              min={dateRange.from}
              onChange={(event) =>
                setDateRange((current) => ({
                  ...current,
                  to: event.target.value,
                }))
              }
              className="min-w-0 rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 text-sm text-[var(--text-primary)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--focus-ring)]"
            />
          </label>
          <div className="relative min-w-0">
            <span className="mb-1 block text-xs font-medium text-[var(--text-secondary)]">
              {t('table.headers.meterCount')}
            </span>
            <details ref={meterFilterRef} className="group">
              <summary className="flex min-h-10 cursor-pointer list-none items-center justify-between gap-3 rounded-lg border border-[var(--border-default)] bg-[var(--bg-surface)] px-3 py-2 text-sm text-[var(--text-primary)] outline-none focus-visible:ring-2 focus-visible:ring-[var(--focus-ring)]">
                <span className="truncate">
                  {allMetersSelected
                    ? `All meters (${meters.length})`
                    : meterIds.length === 0
                      ? "No meters selected"
                      : `${meterIds.length} of ${meters.length} meters`}
                </span>
                <span
                  aria-hidden="true"
                  className="text-[var(--text-muted)] transition group-open:rotate-180"
                >
                  &#9662;
                </span>
              </summary>
              <div className="absolute left-0 top-full z-20 mt-2 max-h-72 w-full min-w-60 overflow-y-auto rounded-lg border border-[var(--border-default)] bg-[var(--bg-elevated)] p-2 shadow-[var(--shadow-md)]">
                <label className="mb-1 flex cursor-pointer items-center gap-2 rounded-md px-2 py-2 text-sm font-semibold text-[var(--text-primary)] hover:bg-[var(--bg-subtle)]">
                  <input
                    type="checkbox"
                    checked={allMetersSelected}
                    disabled={meters.length === 0}
                    onChange={(event) => {
                      setAllMetersSelected(event.target.checked);
                      setMeterIds([]);
                    }}
                    className="h-4 w-4 accent-[var(--accent)]"
                  />
                  <span>{t('common.allMeters')}</span>
                  <span className="ml-auto text-xs font-normal text-[var(--text-secondary)]">
                    {meters.length}
                  </span>
                </label>
                <div className="border-t border-[var(--border-subtle)] pt-1">
                  {meters.map((meter) => (
                    <label
                      key={meter.id}
                      className="flex cursor-pointer items-center gap-2 rounded-md px-2 py-2 text-sm text-[var(--text-primary)] hover:bg-[var(--bg-subtle)]"
                    >
                      <input
                        type="checkbox"
                        checked={
                          allMetersSelected || meterIds.includes(meter.id)
                        }
                        onChange={(event) => {
                          if (allMetersSelected && !event.target.checked) {
                            setAllMetersSelected(false);
                            setMeterIds(
                              meters
                                .filter((item) => item.id !== meter.id)
                                .map((item) => item.id),
                            );
                            return;
                          }

                          const nextMeterIds = event.target.checked
                            ? [...meterIds, meter.id]
                            : meterIds.filter((id) => id !== meter.id);
                          if (
                            nextMeterIds.length === meters.length &&
                            meters.length > 0
                          ) {
                            setAllMetersSelected(true);
                            setMeterIds([]);
                          } else {
                            setMeterIds(nextMeterIds);
                          }
                        }}
                        className="h-4 w-4 accent-[var(--accent)]"
                      />
                      <span className="truncate">{meter.meterNumber}</span>
                    </label>
                  ))}
                  {meters.length === 0 ? (
                    <p className="px-2 py-3 text-sm text-[var(--text-secondary)]">
                      No meters available.
                    </p>
                  ) : null}
                </div>
              </div>
            </details>
          </div>
          <div className="flex items-end">
            {invalidDateRange ? (
              <p
                role="alert"
                className="text-sm text-[var(--status-danger-text)]"
              >
                Choose dates matching the selected day, week, month, or year period.
              </p>
            ) : (
              <p className="text-xs text-[var(--text-secondary)]">
                Showing {dateRange.from} through {dateRange.to}
              </p>
            )}
          </div>
        </div>
      </section>

      <Tabs
        id="zone-report-tabs"
        ariaLabel="Zone report views"
        tabs={([...REPORT_TABS]).map((tab) => ({ ...tab, label: t(tab.label, { defaultValue: tab.label }) }))}
        activeTabId={activeTab}
        onChange={changeReportView}
      />

      {error ? (
        <EmptyState
          title={t('messages.zoneReportsFailed')}
          description={error}
          action={{
            label: "Retry",
            onClick: () => setReloadCount((count) => count + 1),
          }}
        />
      ) : loading || !report || !billing ? (
        <div
          className="rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-6 text-sm text-[var(--text-secondary)]"
          role="status"
        >
          Loading report data...
        </div>
      ) : (
        <>
          <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
            <StatCard title={t('pageTitles.metersInReport')} value={report.meterCount} />
            <StatCard
              title={t('pageTitles.totalConsumption')}
              value={formatKwh(report.totalConsumptionKwh)}
            />
            <StatCard
              title={t('pageTitles.billedAmount')}
              value={formatCurrency(billing.billedAmount)}
            />
            <StatCard
              title={t('columns.outstanding')}
              value={formatCurrency(billing.outstandingAmount)}
            />
          </div>

          {activeTab === "consumption" ? (
            <div
              id="zone-report-consumption-panel"
              role="tabpanel"
              aria-labelledby="zone-report-tabs-tab-consumption"
              className="space-y-6"
            >
              <ChartCard
                title={t('pageTitles.consumptionTrend')}
                description="Energy consumption over the selected period."
              >
                <ConsumptionTrendChart points={report.trend} />
              </ChartCard>

              <section className="overflow-hidden rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] shadow-[var(--shadow-sm)]">
                <div className="border-b border-[var(--border-subtle)] px-5 py-4">
                  <h2 className="text-base font-semibold text-[var(--text-primary)]">
                    Meter consumption breakdown
                  </h2>
                  <p className="mt-1 text-sm text-[var(--text-secondary)]">
                    Summary for meters in the selected report range.
                  </p>
                </div>
                {report.summaryRows.length === 0 ? (
                  <EmptyState
                    title={t('messages.noMeterSummary')}
                    description="No meter readings matched this report."
                    className="border-0"
                  />
                ) : (
                  <div className="overflow-x-auto">
                    <table className="min-w-full divide-y divide-[var(--border-subtle)] text-left text-sm">
                      <thead className="bg-[var(--bg-subtle)] text-xs uppercase tracking-wide text-[var(--text-muted)]">
                        <tr>
                          <th className="px-4 py-3 font-semibold">{t('columns.meter')}</th>
                          <th className="px-4 py-3 font-semibold">{t('table.headers.owner')}</th>
                          <th className="px-4 py-3 font-semibold">{t('columns.tariff')}</th>
                          <th className="px-4 py-3 text-right font-semibold">
                            {t('columns.consumption')}
                          </th>
                          <th className="px-4 py-3 text-right font-semibold">
                            {t('columns.average')}
                          </th>
                          <th className="px-4 py-3 font-semibold">{t('table.headers.status')}</th>
                        </tr>
                      </thead>
                      <tbody className="divide-y divide-[var(--border-subtle)]">
                        {report.summaryRows.map((row) => (
                          <tr key={row.id}>
                            <td className="whitespace-nowrap px-4 py-3 font-medium text-[var(--text-primary)]">
                              {row.meterNumber}
                            </td>
                            <td className="px-4 py-3 text-[var(--text-secondary)]">
                              {row.ownerName}
                            </td>
                            <td className="px-4 py-3 capitalize text-[var(--text-secondary)]">
                              {row.tariffCategory}
                            </td>
                            <td className="whitespace-nowrap px-4 py-3 text-right text-[var(--text-primary)]">
                              {formatKwh(row.totalConsumptionKwh)}
                            </td>
                            <td className="whitespace-nowrap px-4 py-3 text-right text-[var(--text-secondary)]">
                              {formatKwh(row.averageConsumptionKwh)}
                            </td>
                            <td className="px-4 py-3">
                              <StatusBadge
                                status={
                                  row.status === "deactivated"
                                    ? "inactive"
                                    : row.status
                                }
                              />
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                )}
              </section>
            </div>
          ) : (
            <section
              id="zone-report-billing-panel"
              role="tabpanel"
              aria-labelledby="zone-report-tabs-tab-billing"
              className="space-y-6"
            >
              <ChartCard
                title={t('pageTitles.billingRevenueSummary')}
                description="Collected and outstanding bill amounts by month."
              >
                <BillingSummaryChart summary={billing} />
              </ChartCard>
              <div className="grid gap-4 sm:grid-cols-3">
                <StatCard title={t('pageTitles.billsIssued')} value={billing.billCount} />
                <StatCard
                  title={t('pageTitles.revenueCollected')}
                  value={formatCurrency(billing.paidAmount)}
                />
                <StatCard
                  title={t('pageTitles.revenueOutstanding')}
                  value={formatCurrency(billing.outstandingAmount)}
                />
              </div>
            </section>
          )}
        </>
      )}

      {zoneId && activeTab === "billing" ? (
        <section className="space-y-3" aria-labelledby="zone-bills-heading">
          <h2 id="zone-bills-heading" className="text-lg font-semibold">{t('pageTitles.zoneBills')}</h2>
          <BillsTable zoneView />
        </section>
      ) : null}
    </section>
  );
}
