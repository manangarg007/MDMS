import { useTranslation } from 'react-i18next';
import { useMemo } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import {
  DataTable,
  EmptyState,
  PageHeader,
  SkeletonCard,
  SkeletonTable,
  StatusBadge,
  useToast,
} from '../../../shared/components';
import type { Bill, BillDay, TableColumn } from '../../../shared/types';
import { useBillDetails } from '../hooks/useBillDetails';
import { formatDate, formatInr, formatMonth } from '../utils/formatters';

function escapeHtml(value: string | number): string {
  return String(value)
    .replaceAll('&', '&amp;')
    .replaceAll('<', '&lt;')
    .replaceAll('>', '&gt;')
    .replaceAll('"', '&quot;')
    .replaceAll("'", '&#39;');
}

function openBillPrintDocument(bill: Bill, billDays: BillDay[]): boolean {
  const printWindow = window.open('', '_blank');
  if (!printWindow) return false;

  const dailyRows = billDays.length > 0
    ? billDays
        .map((day) => {
          const cells = [
            formatDate(day.date),
            day.reading.toFixed(2),
            day.consumption.toFixed(2),
            formatInr(day.cost),
          ];
          return `<tr>${cells.map((cell) => `<td>${escapeHtml(cell)}</td>`).join('')}</tr>`;
        })
        .join('')
    : '<tr><td colspan="4">Daily breakdown is not available for this bill.</td></tr>';
  const title = bill.code ? `Bill-${bill.code}-${bill.month}` : `Bill-${bill.month}`;
  const documentHtml = `<!doctype html><html><head><title>${escapeHtml(title)}</title>
    <style>body{font:14px Arial,sans-serif;color:#172033;margin:32px}h1{font-size:22px}.summary{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:16px;margin:24px 0}.summary p{margin:4px 0;color:#475569}.summary strong{color:#172033}table{width:100%;border-collapse:collapse;margin-top:20px}th,td{border:1px solid #cbd5e1;padding:8px;text-align:left}th{background:#f1f5f9}@media print{body{margin:12mm}}</style>
    </head><body><h1>Electricity bill · ${escapeHtml(formatMonth(bill.month))}</h1>
    <p>Bill ID ${escapeHtml(bill.code || 'Unavailable')} · Meter ${escapeHtml(bill.meterNumber || 'Unavailable')}</p>
    <section class="summary"><div><p>Total amount</p><strong>${escapeHtml(formatInr(bill.amount))}</strong><p>${escapeHtml(bill.units.toFixed(1))} kWh billed</p></div>
    <div><p>Status</p><strong>${escapeHtml(bill.status)}</strong></div>
    <div><p>Due date</p><strong>${escapeHtml(formatDate(bill.dueDate))}</strong></div>
    <div><p>Payment date</p><strong>${escapeHtml(bill.paidDate ? formatDate(bill.paidDate) : 'Not paid')}</strong></div></section>
    <h2>Daily breakdown</h2><table><thead><tr><th>Date</th><th>Reading</th><th>Consumption (kWh)</th><th>Cost</th></tr></thead><tbody>${dailyRows}</tbody></table></body></html>`;
  printWindow.document.write(documentHtml);
  printWindow.document.close();
  printWindow.focus();
  window.setTimeout(() => printWindow.print(), 250);
  return true;
}

export default function BillDetailsPage() {
  const { t } = useTranslation();
  const { showToast } = useToast();
  const { billId } = useParams<{ billId: string }>();
  const navigate = useNavigate();
  const { bill, billDays, loading, notFound, error, reload } = useBillDetails(billId);

  const columns = useMemo<TableColumn<BillDay>[]>(
    () => [
      {
        key: 'date',
        header: 'table.headers.date',
        accessorKey: 'date',
        render: (row) => (
          <span className="font-medium text-slate-900 dark:text-slate-100">
            {formatDate(row.date)}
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
        header: 'columns.consumptionKwh',
        accessorKey: 'consumption',
        align: 'right',
        render: (row) => row.consumption.toFixed(2),
      },
      {
        key: 'cost',
        header: 'columns.costInr',
        accessorKey: 'cost',
        align: 'right',
        render: (row) => (
          <span className="font-medium text-slate-900 dark:text-slate-100">
            {formatInr(row.cost)}
          </span>
        ),
      },
    ],
    [],
  );

  if (loading) {
    return (
      <div className="space-y-6">
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
          <SkeletonCard />
          <SkeletonCard />
          <SkeletonCard />
          <SkeletonCard />
        </div>
        <SkeletonTable rows={8} columns={4} />
      </div>
    );
  }

  if (notFound || (!error && !bill)) {
    return (
      <div className="space-y-4">
        <Link
          to="/user/bills"
          className="inline-flex items-center gap-1.5 text-sm font-medium text-indigo-600 hover:underline dark:text-indigo-400"
        >
          ← Back to My bills
        </Link>
        <EmptyState
          title={t('pageTitles.billNotFound')}
          description={`No bill matching "${billId ?? ''}" could be found.`}
          action={{ label: 'Back to My bills', onClick: () => navigate('/user/bills') }}
        />
      </div>
    );
  }

  if (error || !bill) {
    return (
      <div className="space-y-4">
        <Link
          to="/user/bills"
          className="inline-flex items-center gap-1.5 text-sm font-medium text-indigo-600 hover:underline dark:text-indigo-400"
        >
          ← Back to My bills
        </Link>
        <div
          role="alert"
          className="flex flex-col items-start justify-between gap-3 rounded-xl border border-red-200 bg-red-50 p-4 text-sm text-red-800 sm:flex-row sm:items-center dark:border-red-800/60 dark:bg-red-950/40 dark:text-red-200"
        >
          <p>{error}</p>
          <button
            type="button"
            onClick={reload}
            className="shrink-0 rounded-lg bg-red-600 px-3.5 py-1.5 text-xs font-semibold text-white transition hover:bg-red-700"
          >
            {t('buttons.retry')}
          </button>
        </div>
      </div>
    );
  }

  return (
    <div className="space-y-6">
      <div className="print:hidden">
        <Link
          to="/user/bills"
          className="inline-flex items-center gap-1.5 text-sm font-medium text-indigo-600 hover:underline dark:text-indigo-400"
        >
          ← Back to My bills
        </Link>
      </div>

      <PageHeader
        title={t('messages.billHeading', { month: formatMonth(bill.month) })}
        subtitle={`Bill ID ${bill.code || 'Unavailable'} • Meter ${bill.meterNumber || 'Unavailable'}`}
        metadataBadge={<StatusBadge status={bill.status} size="md" />}
        actions={
          <div className="flex flex-wrap items-center gap-2 print:hidden">
            <button
              type="button"
              onClick={() => {
                if (!openBillPrintDocument(bill, billDays)) {
                  showToast({ type: 'error', message: 'Allow pop-ups to print or save this bill as PDF.' });
                }
              }}
              title={t('common.chosePdf')}
              className="rounded-lg border border-slate-300 bg-white px-3.5 py-2 text-sm font-medium text-slate-700 disabled:cursor-not-allowed disabled:opacity-50 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-300"
            >
              {t('actions.downloadPdf')}
            </button>
            <button
              type="button"
              onClick={() => window.print()}
              className="rounded-lg border border-slate-300 bg-white px-3.5 py-2 text-sm font-medium text-slate-700 transition hover:bg-slate-50 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200 dark:hover:bg-slate-800"
            >
              {t('actions.print')}
            </button>
            <button
              type="button"
              disabled
              title="Coming in a later phase"
              className="rounded-lg bg-indigo-600 px-4 py-2 text-sm font-semibold text-white disabled:cursor-not-allowed disabled:opacity-50"
            >
              {t('actions.payNow')}
            </button>
          </div>
        }
      />

      {/* Top bill summary */}
      <section className="grid gap-4 rounded-xl border border-slate-200 bg-white p-5 sm:grid-cols-2 lg:grid-cols-4 dark:border-slate-800 dark:bg-slate-900">
        <div>
          <p className="text-xs font-medium uppercase tracking-wider text-slate-500 dark:text-slate-400">
            Billing Month
          </p>
          <p className="mt-1 text-lg font-semibold text-slate-900 dark:text-slate-100">
            {formatMonth(bill.month)}
          </p>
        </div>

        <div>
          <p className="text-xs font-medium uppercase tracking-wider text-slate-500 dark:text-slate-400">
            Total Amount
          </p>
          <p className="mt-1 text-lg font-semibold text-slate-900 dark:text-slate-100">
            {formatInr(bill.amount)}
          </p>
          <p className="text-xs text-slate-500 dark:text-slate-400">
            {bill.units.toFixed(1)} kWh billed
          </p>
        </div>

        <div>
          <p className="text-xs font-medium uppercase tracking-wider text-slate-500 dark:text-slate-400">
            {t('table.headers.dueDate')}
          </p>
          <p className="mt-1 text-lg font-semibold text-slate-900 dark:text-slate-100">
            {formatDate(bill.dueDate)}
          </p>
          {bill.paidDate ? (
            <p className="text-xs text-emerald-600 dark:text-emerald-400">
              Paid on {formatDate(bill.paidDate)}
            </p>
          ) : null}
        </div>

        <div>
          <p className="text-xs font-medium uppercase tracking-wider text-slate-500 dark:text-slate-400">
            {t('table.headers.status')}
          </p>
          <div className="mt-1.5">
            <StatusBadge status={bill.status} size="md" />
          </div>
        </div>
      </section>

      {/* Daily breakdown */}
      <section className="space-y-3">
        <h2 className="text-base font-semibold text-slate-900 dark:text-slate-100">
          {t('pageTitles.dailyBreakdown')}
        </h2>

        {billDays.length === 0 ? (
          <EmptyState
            title={t('messages.dailyBreakdownMissing')}
            description="Day-by-day meter readings are only available for the demo customer's bills."
          />
        ) : (
          <DataTable
            data={billDays}
            columns={columns}
            initialPageSize={31}
            getRowId={(row) => row.id}
            searchKeys={['date']}
            searchPlaceholder={t('common.filterDate')}
          />
        )}
      </section>
    </div>
  );
}
