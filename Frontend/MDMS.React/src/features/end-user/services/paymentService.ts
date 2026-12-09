import { backendHttp } from '../../../services/http';
import { downloadApiFile } from '../../../services/api/fileDownloadsApi';

export type PaymentMethod = 'upi' | 'card' | 'netbanking';

export interface PaymentTransaction {
  readonly id: string;
  readonly billId: string;
  readonly billCode: string;
  readonly referenceNumber: string;
  readonly billAmount: number;
  readonly lateFee: number;
  readonly amount: number;
  readonly methodLabel: string;
  readonly status: string;
  readonly failureReason: string | null;
  readonly processedAtUtc: string;
}

export interface RazorpayOrder {
  readonly transactionId: string;
  readonly orderId: string;
  readonly keyId: string;
  readonly amountPaise: number;
  readonly currency: string;
  readonly billCode: string;
  readonly description: string;
}

export interface RazorpayPaymentResult {
  readonly transaction: PaymentTransaction;
  readonly billId: string;
  readonly billCode: string;
  readonly billStatus: string;
  readonly billPaidDate: string | null;
}

export interface RazorpayCheckoutResponse {
  readonly razorpay_order_id: string;
  readonly razorpay_payment_id: string;
  readonly razorpay_signature: string;
}

export interface RazorpayFailureResponse {
  readonly error?: {
    readonly description?: string;
    readonly metadata?: {
      readonly order_id?: string;
      readonly payment_id?: string;
    };
  };
}

export async function createRazorpayOrder(billId: string, idempotencyKey: string): Promise<RazorpayOrder> {
  const { data } = await backendHttp.post<RazorpayOrder>(
    `/api/bills/${encodeURIComponent(billId)}/payments/razorpay/order`,
    { idempotencyKey },
  );
  return data;
}

export async function verifyRazorpayPayment(
  response: RazorpayCheckoutResponse,
): Promise<RazorpayPaymentResult> {
  const { data } = await backendHttp.post<RazorpayPaymentResult>(
    '/api/payments/razorpay/verify',
    {
      orderId: response.razorpay_order_id,
      paymentId: response.razorpay_payment_id,
      signature: response.razorpay_signature,
    },
  );
  return data;
}

export async function recordRazorpayFailure(
  orderId: string,
  paymentId: string,
  failureReason?: string,
): Promise<RazorpayPaymentResult> {
  const { data } = await backendHttp.post<RazorpayPaymentResult>(
    '/api/payments/razorpay/failure',
    { orderId, paymentId, failureReason },
  );
  return data;
}

export async function getBillPaymentHistory(billId: string, signal?: AbortSignal): Promise<PaymentTransaction[]> {
  const { data } = await backendHttp.get<PaymentTransaction[]>(
    `/api/bills/${encodeURIComponent(billId)}/payments`,
    { signal },
  );
  return data;
}

export async function getUserPaymentHistory(signal?: AbortSignal): Promise<PaymentTransaction[]> {
  const { data } = await backendHttp.get<PaymentTransaction[]>('/api/payments', { signal });
  return data;
}

export function downloadPaymentReceipt(transactionId: string): Promise<void> {
  return downloadApiFile(
    `/api/payments/${encodeURIComponent(transactionId)}/receipt`,
    `payment-receipt-${transactionId}.pdf`,
  );
}
