import { backendHttp } from '../../../services/http';
import { downloadApiFile } from '../../../services/api/fileDownloadsApi';
import type { PagedResultDto } from '../../../services/api/contracts';
import type { Bill, BillDay, BillStatus, PaginatedResult } from '../../../shared/types';

interface BackendBillDto {
  id: string;
  code: string;
  userId: string;
  userName: string;
  meterId: string;
  meterNumber: string;
  billingMonth: string;
  units: number;
  amount: number;
  generatedDate: string;
  dueDate: string;
  paidDate?: string | null;
  status: string;
  tariffBreakdown?: Bill['tariffBreakdown'];
  lateFeeIfPaidToday?: number;
}

interface BackendBillDayDto {
  id: string;
  billId: string;
  date: string;
  reading: number;
  consumption: number;
  cost: number;
}

interface BackendBillDetailsDto extends BackendBillDto {
  dailyBreakdowns: BackendBillDayDto[];
}

function mapBillStatus(status: string): BillStatus {
  switch (status.toLowerCase()) {
    case 'paid':
      return 'paid';
    case 'overdue':
      return 'overdue';
    default:
      return 'pending';
  }
}

function toBackendBillStatus(status?: BillStatus): string | undefined {
  if (!status) return undefined;
  switch (status) {
    case 'paid':
      return 'Paid';
    case 'overdue':
      return 'Overdue';
    case 'pending':
      return 'Pending';
  }
}

function mapBill(dto: BackendBillDto): Bill {
  const status = mapBillStatus(dto.status);
  const effectiveStatus = status === 'paid'
    ? status
    : status === 'overdue' || dto.dueDate.slice(0, 10) < new Date().toISOString().slice(0, 10)
      ? 'overdue'
      : 'pending';

  return {
    id: dto.id,
    code: dto.code,
    userId: dto.userId,
    userName: dto.userName,
    meterId: dto.meterId,
    meterNumber: dto.meterNumber,
    month: dto.billingMonth,
    units: dto.units,
    amount: dto.amount,
    tariffBreakdown: dto.tariffBreakdown,
    generatedDate: dto.generatedDate,
    dueDate: dto.dueDate,
    paidDate: dto.paidDate ?? undefined,
    status: effectiveStatus,
    lateFeeIfPaidToday: dto.lateFeeIfPaidToday ?? 0,
  };
}

function mapBillDay(dto: BackendBillDayDto): BillDay {
  return {
    id: dto.id,
    billId: dto.billId,
    date: dto.date,
    reading: dto.reading,
    consumption: dto.consumption,
    cost: dto.cost,
  };
}

export function downloadBillPdf(billId: string): Promise<void> {
  return downloadApiFile(`/api/bills/${encodeURIComponent(billId)}/pdf`, `bill-${billId}.pdf`);
}
export interface GetBillsParams {
  userId: string;
  status?: BillStatus;
  page: number;
  limit: number;
  billingMonth?: string;
}

export async function getBills({
  userId,
  status,
  page,
  limit,
  billingMonth,
}: GetBillsParams): Promise<PaginatedResult<Bill>> {
  const response = await backendHttp.get<PagedResultDto<BackendBillDto>>('/api/bills', {
    params: {
      userId,
      billingMonth,
      status: toBackendBillStatus(status),
      page,
      pageSize: limit,
      sortBy: 'billingMonth',
      sortDirection: 'desc',
    },
  });

  const data = response.data;
  return {
    items: data.items.map(mapBill),
    total: data.totalCount,
    page: data.page,
    limit: data.pageSize,
  };
}

export async function getBillById(id: string): Promise<Bill> {
  const response = await backendHttp.get<BackendBillDetailsDto>(
    `/api/bills/${encodeURIComponent(id)}`,
  );
  return mapBill(response.data);
}

export async function getBillDays(billId: string): Promise<BillDay[]> {
  const response = await backendHttp.get<BackendBillDetailsDto>(
    `/api/bills/${encodeURIComponent(billId)}`,
  );
  return response.data.dailyBreakdowns.map(mapBillDay);
}

export async function getLatestBill(userId: string): Promise<Bill | null> {
  const result = await getBills({ userId, page: 1, limit: 1 });
  return result.items[0] ?? null;
}

export async function getOutstandingBills(userId: string): Promise<Bill[]> {
  const [pending, overdue] = await Promise.all([
    backendHttp.get<PagedResultDto<BackendBillDto>>('/api/bills', {
      params: {
        userId,
        status: 'Pending',
        page: 1,
        pageSize: 100,
        sortBy: 'billingMonth',
        sortDirection: 'desc',
      },
    }),
    backendHttp.get<PagedResultDto<BackendBillDto>>('/api/bills', {
      params: {
        userId,
        status: 'Overdue',
        page: 1,
        pageSize: 100,
        sortBy: 'billingMonth',
        sortDirection: 'desc',
      },
    }),
  ]);

  return [...pending.data.items, ...overdue.data.items].map(mapBill);
}

export interface UserPaymentDto {
  readonly id: string;
  readonly billId: string;
  readonly billCode: string;
  readonly amount: number;
  readonly status: string;
  readonly processedAtUtc: string;
}

export async function getUserPayments(signal?: AbortSignal): Promise<UserPaymentDto[]> {
  const response = await backendHttp.get<UserPaymentDto[]>('/api/payments', { signal });
  return response.data.filter((payment) => payment.status.toLowerCase() === 'succeeded');
}
