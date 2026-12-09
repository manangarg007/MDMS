import { getAllBills, getAllMeters } from '../../services/listQuery';
import { postJson } from '../../services/http';

export interface GeneratedBillSummary {
  readonly generated: number;
  readonly skipped: number;
  readonly failed: number;
  readonly failures: readonly string[];
}

export interface GeneratedBillDto {
  readonly id: string;
  readonly meterId: string;
  readonly billingMonth: string;
  readonly amount: number;
  readonly status: string;
}

function isValidMonth(month: string): boolean {
  return /^\d{4}-(0[1-9]|1[0-2])$/.test(month);
}

function getErrorMessage(error: unknown): string {
  if (typeof error === 'object' && error !== null && 'response' in error) {
    const response = (error as { response?: { data?: { detail?: string; message?: string } } }).response;
    const problem = response?.data;
    if (problem?.detail) return problem.detail;
    if (problem?.message) return problem.message;
  }
  return error instanceof Error ? error.message : 'Bill generation failed.';
}

export function generateBillForMeter(meterId: string, billingMonth: string): Promise<GeneratedBillDto> {
  return postJson<GeneratedBillDto, { meterId: string; billingMonth: string }>(
    '/api/billing/generate',
    { meterId, billingMonth },
  );
}

/** Generates only missing bills. The API also enforces the unique meter/month rule for concurrent runs. */
export async function generateMonthlyBills(billingMonth: string): Promise<GeneratedBillSummary> {
  if (!isValidMonth(billingMonth)) throw new Error('Choose a billing month in YYYY-MM format.');

  const [meters, existingBills] = await Promise.all([
    getAllMeters({ status: 'Active' }),
    getAllBills({ billingMonth }),
  ]);
  const existingMeterIds = new Set(existingBills.map((bill) => bill.meterId));
  const pendingMeters = meters.filter((meter) =>
    meter.status === 'active' && !existingMeterIds.has(meter.id));
  let generated = 0;
  let skipped = meters.length - pendingMeters.length;
  const failures: string[] = [];

  for (const meter of pendingMeters) {
    try {
      await generateBillForMeter(meter.id, billingMonth);
      generated += 1;
    } catch (error: unknown) {
      const message = getErrorMessage(error);
      if (/already (been )?generated|already exists/i.test(message)) skipped += 1;
      else failures.push(`${meter.meterNumber}: ${message}`);
    }
  }

  return { generated, skipped, failed: failures.length, failures };
}
