import { useTranslation } from 'react-i18next';
import { useMemo, useState } from 'react';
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
import type { BillDay, TableColumn } from '../../../shared/types';
import { calculateBill, calculateDailyBillCosts, tariffFromBreakdown } from '../../billing/tariff';
import { useBillDetails } from '../hooks/useBillDetails';
import { downloadBillPdf } from '../services/billService';
import { formatDate, formatInr, formatMonth } from '../utils/formatters';

export default function BillDetailsPage() {
  const { t } = useTranslation();
  const { showToast } = useToast();
  const { billId } = useParams<{ billId: string }>();
  const navigate = useNavigate();
  const [downloadingPdf, setDownloadingPdf] = useState(false);
  const { bill, billDays, loading, notFound, error, reload } = useBillDetails(billId);
  const displayBillDays = useMemo(() => {
    if (!bill || !bill.tariffBreakdown) return billDays;
    return calculateDailyBillCosts(
      billDays,
      bill.units,
      bill.amount,
      tariffFromBreakdown(bill.tariffBreakdown),
      bill.lateFeeIfPaidToday ?? 0,
    );
  }, [bill, billDays]);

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
                setDownloadingPdf(true);
                void downloadBillPdf(bill.id)
                  .catch((downloadError: unknown) => showToast({
                    type: 'error',
                    message: downloadError instanceof Error ? downloadError.message : 'Unable to download this bill PDF.',
                  }))
                  .finally(() => setDownloadingPdf(false));
              }}
              disabled={downloadingPdf}
              title={t('common.chosePdf')}
              className="rounded-lg border border-slate-300 bg-white px-3.5 py-2 text-sm font-medium text-slate-700 disabled:cursor-not-allowed disabled:opacity-50 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-300"
            >
              {downloadingPdf ? 'Downloading...' : t('actions.downloadPdf')}
            </button>
            <button
              type="button"
              onClick={() => window.print()}
              className="rounded-lg border border-slate-300 bg-white px-3.5 py-2 text-sm font-medium text-slate-700 transition hover:bg-slate-50 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-200 dark:hover:bg-slate-800"
            >
              {t('actions.print')}
            </button>
            {bill.status !== 'paid' ? (
              <Link
                to={`/user/bills/${bill.id}/pay`}
                className="rounded-lg bg-indigo-600 px-4 py-2 text-sm font-semibold text-white transition hover:bg-indigo-700"
              >
                {t('actions.payNow')}
              </Link>
            ) : null}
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

      {bill.tariffBreakdown && (
        <section className="space-y-3">
          <h2 className="text-base font-semibold">
            {bill.tariffBreakdown.isReference ? 'Current slab rates' : 'Progressive slab tariff'}
          </h2>
          {bill.tariffBreakdown.isReference && (
            <p className="text-sm">The original slab breakdown is unavailable. These rates are shown for reference.</p>
          )}
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead>
                <tr>
                  <th scope="col" className="p-2">Consumption band</th>
                  {!bill.tariffBreakdown.isReference && <th scope="col" className="p-2">Billed units (kWh)</th>}
                  <th scope="col" className="p-2">Rate per kWh</th>
                  {!bill.tariffBreakdown.isReference && <th scope="col" className="p-2">Energy charge</th>}
                </tr>
              </thead>
              <tbody>
                {bill.tariffBreakdown.slabs.map((slab) => (
                  <tr key={slab.fromUnits} className="border-t border-slate-200 dark:border-slate-700">
                    <td className="p-2">{slab.toUnits === null ? `Above ${slab.fromUnits}` : `${slab.fromUnits}–${slab.toUnits}`} kWh</td>
                    {!bill.tariffBreakdown?.isReference && <td className="p-2">{slab.units}</td>}
                    <td className="p-2">{bill.tariffBreakdown?.currency} {slab.ratePerKwh.toFixed(2)}</td>
                    {!bill.tariffBreakdown?.isReference && (
                      <td className="p-2">{bill.tariffBreakdown?.currency} {slab.amount.toFixed(2)}</td>
                    )}
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {!bill.tariffBreakdown.isReference && (() => {
            const calculation = calculateBill(
              bill.units,
              tariffFromBreakdown(bill.tariffBreakdown),
              bill.lateFeeIfPaidToday ?? 0,
            );
            return (
              <dl className="grid gap-3 rounded-lg bg-slate-50 p-4 text-sm sm:grid-cols-2 dark:bg-slate-800/60">
                <div><dt className="text-slate-500">Energy charge</dt><dd className="font-semibold">{formatInr(calculation.energyCharge)}</dd></div>
                <div><dt className="text-slate-500">Fixed charge</dt><dd className="font-semibold">{formatInr(calculation.fixedCharge)}</dd></div>
                <div><dt className="text-slate-500">Tax ({(bill.tariffBreakdown.taxRate * 100).toFixed(0)}%)</dt><dd className="font-semibold">{formatInr(calculation.taxAmount)}</dd></div>
                {calculation.lateFee > 0 && <div><dt className="text-slate-500">Late fee</dt><dd className="font-semibold">{formatInr(calculation.lateFee)}</dd></div>}
                <div className="sm:col-span-2"><dt className="text-slate-500">{calculation.lateFee > 0 ? 'Total due today' : 'Bill total'}</dt><dd className="text-base font-bold">{formatInr(calculation.total)}</dd></div>
              </dl>
            );
          })()}
          {bill.tariffBreakdown.isReference && (
            <dl className="grid gap-3 rounded-lg bg-slate-50 p-4 text-sm sm:grid-cols-2 dark:bg-slate-800/60">
              <div><dt className="text-slate-500">Bill total</dt><dd className="font-semibold">{formatInr(bill.amount)}</dd></div>
              <div><dt className="text-slate-500">Late fee if paid today</dt><dd className="font-semibold">{formatInr(bill.lateFeeIfPaidToday ?? 0)}</dd></div>
              <div className="sm:col-span-2"><dt className="text-slate-500">Total due today</dt><dd className="text-base font-bold">{formatInr(bill.amount + (bill.lateFeeIfPaidToday ?? 0))}</dd></div>
            </dl>
          )}
        </section>
      )}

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
            data={displayBillDays}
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
