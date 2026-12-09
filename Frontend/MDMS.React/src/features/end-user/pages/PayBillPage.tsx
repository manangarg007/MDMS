import { useCallback, useRef, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { EmptyState, PageHeader, SkeletonCard, StatusBadge } from '../../../shared/components';
import { formatDate, formatInr, formatMonth } from '../utils/formatters';
import { useBillDetails } from '../hooks/useBillDetails';
import {
  createRazorpayOrder,
  downloadPaymentReceipt,
  recordRazorpayFailure,
  verifyRazorpayPayment,
  type PaymentMethod,
  type RazorpayCheckoutResponse,
  type RazorpayFailureResponse,
  type RazorpayPaymentResult,
} from '../services/paymentService';

interface RazorpayCheckoutOptions {
  key: string;
  amount: number;
  currency: string;
  name: string;
  description: string;
  order_id: string;
  method: PaymentMethod;
  config: {
    display: {
      blocks: Record<string, { name: string; instruments: { method: PaymentMethod }[] }>;
      sequence: string[];
      preferences: { show_default_blocks: boolean };
    };
  };
  theme: { color: string };
  handler: (response: RazorpayCheckoutResponse) => void;
  modal: { ondismiss: () => void };
}

interface RazorpayCheckoutInstance {
  open(): void;
  close(): void;
  on(event: 'payment.failed', listener: (response: RazorpayFailureResponse) => void): void;
}

declare global {
  interface Window {
    Razorpay?: new (options: RazorpayCheckoutOptions) => RazorpayCheckoutInstance;
    __mdmsRazorpayLoader?: Promise<boolean>;
  }
}

function loadRazorpayCheckout(): Promise<boolean> {
  if (window.Razorpay) return Promise.resolve(true);
  if (window.__mdmsRazorpayLoader) return window.__mdmsRazorpayLoader;

  window.__mdmsRazorpayLoader = new Promise((resolve) => {
    const script = document.createElement('script');
    script.src = 'https://checkout.razorpay.com/v1/checkout.js';
    script.async = true;
    script.onload = () => resolve(Boolean(window.Razorpay));
    script.onerror = () => resolve(false);
    document.head.appendChild(script);
  });
  return window.__mdmsRazorpayLoader;
}

function errorMessage(error: unknown): string {
  if (typeof error === 'object' && error !== null && 'response' in error) {
    const response = (error as { response?: { data?: { detail?: string; message?: string } } }).response;
    if (response?.data?.detail) return response.data.detail;
    if (response?.data?.message) return response.data.message;
  }
  return error instanceof Error ? error.message : 'Unable to start the payment. Please retry.';
}

const PAYMENT_METHODS: { value: PaymentMethod; label: string; description: string }[] = [
  { value: 'upi', label: 'UPI', description: 'Pay with a UPI app or ID' },
  { value: 'card', label: 'Card', description: 'Credit or debit card through Razorpay' },
  { value: 'netbanking', label: 'Net banking', description: 'Pay through your bank' },
];

export default function PayBillPage() {
  const { billId } = useParams<{ billId: string }>();
  const { bill, loading, notFound, error } = useBillDetails(billId);
  const [method, setMethod] = useState<PaymentMethod>('upi');
  const [processing, setProcessing] = useState(false);
  const [paymentError, setPaymentError] = useState<string | null>(null);
  const [result, setResult] = useState<RazorpayPaymentResult | null>(null);
  const [downloadingReceipt, setDownloadingReceipt] = useState(false);
  const submitLock = useRef(false);
  const resultHandled = useRef(false);

  const onCheckoutSuccess = useCallback(async (response: RazorpayCheckoutResponse) => {
    if (resultHandled.current) return;
    resultHandled.current = true;
    try {
      const verified = await verifyRazorpayPayment(response);
      setResult(verified);
      setPaymentError(null);
    } catch (cause: unknown) {
      setPaymentError(`We could not confirm the payment yet. Check your bill status before retrying. ${errorMessage(cause)}`);
    } finally {
      submitLock.current = false;
      setProcessing(false);
    }
  }, []);

  async function startPayment() {
    if (!bill || submitLock.current || bill.status === 'paid') return;
    submitLock.current = true;
    resultHandled.current = false;
    setProcessing(true);
    setPaymentError(null);
    setResult(null);

    try {
      const loaded = await loadRazorpayCheckout();
      if (!loaded || !window.Razorpay) throw new Error('Razorpay Checkout could not be loaded. Check your connection and retry.');
      const order = await createRazorpayOrder(bill.id, crypto.randomUUID());
      const methodLabel = PAYMENT_METHODS.find((item) => item.value === method)?.label ?? method;
      const checkout = new window.Razorpay({
        key: order.keyId,
        amount: order.amountPaise,
        currency: order.currency,
        name: 'MDMS',
        description: `${order.description} · ${methodLabel}`,
        order_id: order.orderId,
        method,
        config: {
          display: {
            blocks: {
              selectedMethod: {
                name: `Pay using ${methodLabel}`,
                instruments: [{ method }],
              },
            },
            sequence: ['block.selectedMethod'],
            preferences: { show_default_blocks: false },
          },
        },
        theme: { color: '#2563eb' },
        handler: (response) => { void onCheckoutSuccess(response); },
        modal: {
          ondismiss: () => {
            if (!resultHandled.current) {
              submitLock.current = false;
              setProcessing(false);
            }
          },
        },
      });

      checkout.on('payment.failed', (response) => {
        void (async () => {
          if (resultHandled.current) return;
          resultHandled.current = true;
          const orderId = response.error?.metadata?.order_id;
          const paymentId = response.error?.metadata?.payment_id;
          try {
            if (!orderId || !paymentId) {
              setPaymentError('Razorpay reported a failed attempt, but MDMS could not verify its final status. Check your bill before retrying.');
              return;
            }
            await recordRazorpayFailure(orderId, paymentId, response.error?.description);
            setPaymentError('Payment failed - amount not deducted. Please retry.');
          } catch {
            setPaymentError('Razorpay reported a failed attempt, but MDMS could not verify its final status. Check your bill before retrying.');
          } finally {
            checkout.close();
            submitLock.current = false;
            setProcessing(false);
          }
        })();
      });
      checkout.open();
    } catch (cause: unknown) {
      submitLock.current = false;
      setProcessing(false);
      setPaymentError(errorMessage(cause));
    }
  }

  async function downloadReceipt() {
    if (!result) return;
    setDownloadingReceipt(true);
    try {
      await downloadPaymentReceipt(result.transaction.id);
    } catch (cause: unknown) {
      setPaymentError(errorMessage(cause));
    } finally {
      setDownloadingReceipt(false);
    }
  }

  if (loading) return <div className="max-w-2xl"><SkeletonCard /></div>;
  if (notFound || !bill) {
    return <EmptyState title="Bill unavailable" description={error ?? 'This bill could not be found.'} action={{ label: 'Back to bills', onClick: () => { window.location.href = '/user/bills'; } }} />;
  }

  const lateFee = bill.status === 'paid' ? 0 : bill.lateFeeIfPaidToday ?? 0;
  const totalDue = bill.amount + lateFee;

  return (
    <div className="mx-auto max-w-3xl space-y-6">
      <Link to={`/user/bills/${bill.id}`} className="text-sm font-medium text-[var(--accent-text)] hover:underline">← Back to bill</Link>
      <PageHeader title={result ? 'Payment successful' : 'Pay bill'} subtitle={`${bill.code} · ${formatMonth(bill.month)}`} metadataBadge={<StatusBadge status={result ? 'paid' : bill.status} />} />

      {result ? (
        <section className="space-y-5 rounded-xl border border-emerald-300 bg-emerald-50 p-6 dark:border-emerald-900 dark:bg-emerald-950/30" aria-live="polite">
          <div>
            <h2 className="text-xl font-semibold text-emerald-900 dark:text-emerald-200">Payment confirmed</h2>
            <p className="mt-1 text-sm text-emerald-800 dark:text-emerald-300">Bill {result.billCode} is marked paid. Your payment was verified by Razorpay.</p>
          </div>
          <dl className="grid gap-4 sm:grid-cols-2">
            <div><dt className="text-xs uppercase text-[var(--text-muted)]">Amount paid</dt><dd className="mt-1 text-lg font-semibold">{formatInr(result.transaction.amount)}</dd></div>
            <div><dt className="text-xs uppercase text-[var(--text-muted)]">Transaction reference</dt><dd className="mt-1 break-all font-mono text-sm">{result.transaction.referenceNumber}</dd></div>
            <div><dt className="text-xs uppercase text-[var(--text-muted)]">Paid at</dt><dd className="mt-1">{formatDate(result.transaction.processedAtUtc)}</dd></div>
            <div><dt className="text-xs uppercase text-[var(--text-muted)]">Payment method</dt><dd className="mt-1">{result.transaction.methodLabel}</dd></div>
          </dl>
          <div className="flex flex-wrap gap-3">
            <button type="button" onClick={() => void downloadReceipt()} disabled={downloadingReceipt} className="rounded-lg bg-[var(--accent)] px-4 py-2 font-semibold text-white disabled:opacity-50">
              {downloadingReceipt ? 'Preparing receipt…' : 'Download receipt PDF'}
            </button>
            <Link to={`/user/bills/${bill.id}`} className="rounded-lg border border-[var(--border-subtle)] px-4 py-2 font-medium">View bill</Link>
          </div>
        </section>
      ) : (
        <>
          <section className="grid gap-4 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5 sm:grid-cols-3">
            <div><p className="text-xs font-medium uppercase text-[var(--text-muted)]">Bill amount</p><p className="mt-1 text-xl font-semibold">{formatInr(bill.amount)}</p></div>
            <div><p className="text-xs font-medium uppercase text-[var(--text-muted)]">Late fee</p><p className="mt-1 text-xl font-semibold">{formatInr(lateFee)}</p>{lateFee > 0 ? <p className="text-xs text-[var(--text-muted)]">Applied because this bill is overdue</p> : null}</div>
            <div><p className="text-xs font-medium uppercase text-[var(--text-muted)]">Total due</p><p className="mt-1 text-xl font-semibold">{formatInr(totalDue)}</p></div>
          </section>

          {bill.status === 'paid' ? (
            <div role="status" className="rounded-lg border border-emerald-300 bg-emerald-50 p-4 text-emerald-900 dark:border-emerald-900 dark:bg-emerald-950/30 dark:text-emerald-200">This bill has already been paid. It cannot be paid again.</div>
          ) : (
            <section className="space-y-4 rounded-xl border border-[var(--border-subtle)] bg-[var(--bg-card)] p-5">
              <div>
                <h2 className="text-lg font-semibold">Choose a payment method</h2>
                <p className="mt-1 text-sm text-[var(--text-muted)]">Payment details are entered securely in Razorpay Checkout. MDMS does not collect card numbers, UPI PINs, or bank credentials.</p>
              </div>
              <fieldset disabled={processing}>
                <legend className="sr-only">Payment method</legend>
                <div className="grid gap-3 sm:grid-cols-3">
                  {PAYMENT_METHODS.map((item) => (
                    <label key={item.value} className={`cursor-pointer rounded-lg border p-4 transition ${method === item.value ? 'border-[var(--accent)] ring-2 ring-[var(--accent)]/20' : 'border-[var(--border-subtle)]'}`}>
                      <input className="sr-only" type="radio" name="paymentMethod" value={item.value} checked={method === item.value} onChange={() => setMethod(item.value)} />
                      <span className="block font-semibold">{item.label}</span>
                      <span className="mt-1 block text-xs text-[var(--text-muted)]">{item.description}</span>
                    </label>
                  ))}
                </div>
              </fieldset>
              {paymentError ? <p role="alert" className="rounded-lg border border-red-300 bg-red-50 p-3 text-sm text-red-800 dark:border-red-900 dark:bg-red-950/40 dark:text-red-200">{paymentError}</p> : null}
              <button type="button" onClick={() => void startPayment()} disabled={processing} className="inline-flex min-h-11 items-center justify-center gap-2 rounded-lg bg-emerald-600 px-5 py-2.5 font-semibold text-white transition hover:bg-emerald-700 disabled:cursor-wait disabled:opacity-60">
                {processing ? <><span aria-hidden="true" className="h-4 w-4 animate-spin rounded-full border-2 border-white/40 border-t-white" />Processing payment…</> : `Continue securely · ${formatInr(totalDue)}`}
              </button>
            </section>
          )}
        </>
      )}
    </div>
  );
}
