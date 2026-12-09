import { useEffect, useState } from 'react';
import { downloadPaymentReceipt, getUserPaymentHistory, type PaymentTransaction } from '../services/paymentService';
import { formatDate, formatInr } from '../utils/formatters';

export function PaymentHistoryTable() {
  const [payments, setPayments] = useState<PaymentTransaction[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [downloadingId, setDownloadingId] = useState<string | null>(null);

  useEffect(() => {
    const controller = new AbortController();
    void getUserPaymentHistory(controller.signal)
      .then(setPayments)
      .catch((cause: unknown) => {
        if (!controller.signal.aborted) {
          setError(cause instanceof Error ? cause.message : 'Unable to load payment history.');
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, []);

  async function downloadReceipt(payment: PaymentTransaction) {
    setDownloadingId(payment.id);
    try {
      await downloadPaymentReceipt(payment.id);
    } catch (cause: unknown) {
      setError(cause instanceof Error ? cause.message : 'Unable to download the receipt.');
    } finally {
      setDownloadingId(null);
    }
  }

  return (
    <section className="space-y-3" aria-labelledby="payment-history-heading">
      <div>
        <h2 id="payment-history-heading" className="text-lg font-semibold text-[var(--text-primary)]">Payment history</h2>
        <p className="text-sm text-[var(--text-muted)]">Your recorded payment attempts and receipts.</p>
      </div>
      {error ? <p role="alert" className="rounded-lg border border-red-300 bg-red-50 p-3 text-sm text-red-800 dark:border-red-900 dark:bg-red-950/40 dark:text-red-200">{error}</p> : null}
      <div className="overflow-x-auto rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)]">
        <table className="min-w-full divide-y divide-[var(--border-subtle)] text-sm">
          <thead className="bg-[var(--bg-subtle)] text-left text-xs uppercase tracking-wide text-[var(--text-muted)]">
            <tr>
              <th scope="col" className="px-4 py-3">Bill</th>
              <th scope="col" className="px-4 py-3">Transaction</th>
              <th scope="col" className="px-4 py-3">Date</th>
              <th scope="col" className="px-4 py-3">Method</th>
              <th scope="col" className="px-4 py-3 text-right">Amount</th>
              <th scope="col" className="px-4 py-3">Status</th>
              <th scope="col" className="px-4 py-3">Receipt</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-[var(--border-subtle)] text-[var(--text-primary)]">
            {loading ? (
              <tr><td colSpan={7} className="px-4 py-6 text-center text-[var(--text-muted)]">Loading payment history…</td></tr>
            ) : payments.length === 0 ? (
              <tr><td colSpan={7} className="px-4 py-6 text-center text-[var(--text-muted)]">No payment attempts have been recorded.</td></tr>
            ) : payments.map((payment) => {
              const succeeded = payment.status.toLowerCase() === 'succeeded';
              return (
                <tr key={payment.id}>
                  <td className="whitespace-nowrap px-4 py-3 font-medium">{payment.billCode}</td>
                  <td className="max-w-48 truncate px-4 py-3 font-mono text-xs" title={payment.referenceNumber}>{payment.referenceNumber}</td>
                  <td className="whitespace-nowrap px-4 py-3">{formatDate(payment.processedAtUtc)}</td>
                  <td className="whitespace-nowrap px-4 py-3">{payment.methodLabel}</td>
                  <td className="whitespace-nowrap px-4 py-3 text-right">{formatInr(payment.amount)}</td>
                  <td className="whitespace-nowrap px-4 py-3">
                    <span className={`rounded-full px-2.5 py-1 text-xs font-medium ${succeeded ? 'bg-emerald-100 text-emerald-800 dark:bg-emerald-950 dark:text-emerald-200' : payment.status.toLowerCase() === 'failed' ? 'bg-red-100 text-red-800 dark:bg-red-950 dark:text-red-200' : 'bg-amber-100 text-amber-800 dark:bg-amber-950 dark:text-amber-200'}`}>
                      {payment.status}
                    </span>
                  </td>
                  <td className="whitespace-nowrap px-4 py-3">
                    {succeeded ? (
                      <button type="button" disabled={downloadingId === payment.id} onClick={() => void downloadReceipt(payment)} className="font-medium text-[var(--accent-text)] hover:underline disabled:opacity-50">
                        {downloadingId === payment.id ? 'Downloading…' : 'Download PDF'}
                      </button>
                    ) : <span className="text-[var(--text-muted)]">—</span>}
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
    </section>
  );
}
