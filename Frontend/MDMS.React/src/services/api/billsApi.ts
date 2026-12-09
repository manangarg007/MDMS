import { getJson } from '../http';
import type { ApiTableQuery } from '../apiTableQuery';
import type { Bill, BillStatus } from '../../shared/types';
import type { BillListQuery, BillListSort, PagedResultDto } from './contracts';

type BillDto = Omit<Bill, 'month' | 'paidDate' | 'status'> & {
  code: string;
  billingMonth: string;
  paidDate: string | null;
  status: 'Paid' | 'Pending' | 'Overdue' | 'Unpaid';
};

export type BillTableRow = Bill & { code: string };

const SORT_FIELDS: readonly BillListSort[] = [
  'code', 'billingMonth', 'units', 'amount', 'generatedDate', 'dueDate', 'status', 'userName',
];

export async function loadBillsPage(query: ApiTableQuery, signal?: AbortSignal) {
  const { status, fromDate, toDate } = query.filters ?? {};
  const params: BillListQuery = {
    page: query.page,
    pageSize: query.limit,
    search: query.search?.trim() || undefined,
    sortBy: SORT_FIELDS.find((field) => field === query.sortBy) ?? 'billingMonth',
    sortDirection: query.sortOrder,
    status: status === 'paid' || status === 'pending' || status === 'overdue' ? status : undefined,
    fromDate: typeof fromDate === 'string' ? fromDate || undefined : undefined,
    toDate: typeof toDate === 'string' ? toDate || undefined : undefined,
  };

  const result = await getBills(params, signal);
  return { data: result.items.map(mapBillDto), total: result.totalCount };
}

export function getBills(params?: Partial<BillListQuery> & {
  zoneId?: string; userId?: string; meterId?: string; billingMonth?: string;
}, signal?: AbortSignal) {
  return getJson<PagedResultDto<BillDto>>('/api/bills', { params, signal });
}

export function mapBillDto({ billingMonth, paidDate, status, ...bill }: BillDto): BillTableRow {
  const normalizedStatus = status.toLowerCase();
  const dueDate = bill.dueDate.slice(0, 10);
  const today = new Date().toISOString().slice(0, 10);
  const effectiveStatus = normalizedStatus === 'paid'
    ? 'paid'
    : normalizedStatus === 'overdue' || dueDate < today
      ? 'overdue'
      : 'pending';

  return {
    ...bill,
    month: billingMonth,
    paidDate: paidDate ?? undefined,
    status: effectiveStatus as BillStatus,
  };
}
