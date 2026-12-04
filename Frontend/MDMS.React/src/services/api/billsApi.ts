import { getJson } from '../http';
import type { JsonServerTableQuery } from '../tableQuery';
import type { Bill, BillStatus } from '../../shared/types';
import type { BillListQuery, BillListSort, PagedResultDto } from './contracts';

type BillDto = Omit<Bill, 'month' | 'paidDate' | 'status'> & {
  code: string;
  billingMonth: string;
  paidDate: string | null;
  status: 'Paid' | 'Pending' | 'Overdue';
};

export type BillTableRow = Bill & { code: string };

const SORT_FIELDS: readonly BillListSort[] = [
  'code', 'billingMonth', 'units', 'amount', 'generatedDate', 'dueDate', 'status', 'userName',
];

export async function loadBillsPage(query: JsonServerTableQuery, signal?: AbortSignal) {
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

  const result = await getJson<PagedResultDto<BillDto>>('/api/bills', { params, signal });
  const data: BillTableRow[] = result.items.map(({ billingMonth, paidDate, status, ...bill }) => ({
    ...bill,
    month: billingMonth,
    paidDate: paidDate ?? undefined,
    status: status.toLowerCase() as BillStatus,
  }));
  return { data, total: result.totalCount };
}
