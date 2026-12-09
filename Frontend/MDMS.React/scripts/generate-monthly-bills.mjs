#!/usr/bin/env node

const API_BASE = (process.env.VITE_BACKEND_API_BASE_URL || 'http://localhost:5000').replace(/\/$/, '');
const token = process.env.MDMS_ACCESS_TOKEN;
const billingMonth = process.argv.find((value) => /^--month=/.test(value))?.slice('--month='.length)
  ?? process.argv[process.argv.indexOf('--month') + 1];

if (!token) {
  console.error('Set MDMS_ACCESS_TOKEN to an Enterprise Admin access token.');
  process.exit(2);
}
if (!billingMonth || !/^\d{4}-(0[1-9]|1[0-2])$/.test(billingMonth)) {
  console.error('Usage: npm run billing:generate -- --month YYYY-MM');
  process.exit(2);
}

async function getPage(path, params) {
  const url = new URL(`${API_BASE}${path}`);
  for (const [key, value] of Object.entries(params)) url.searchParams.set(key, String(value));
  const response = await fetch(url, { headers: { Authorization: `Bearer ${token}` } });
  const payload = await response.json().catch(() => null);
  if (!response.ok) throw new Error(payload?.detail || payload?.title || `Request failed (${response.status}).`);
  return payload;
}

async function collectPages(path, query) {
  const results = [];
  let page = 1;
  while (true) {
    const result = await getPage(path, { ...query, page, pageSize: 100 });
    results.push(...result.items);
    if (page >= result.totalPages || result.items.length === 0) return results;
    page += 1;
  }
}

async function postBill(meterId) {
  const response = await fetch(`${API_BASE}/api/billing/generate`, {
    method: 'POST',
    headers: {
      Authorization: `Bearer ${token}`,
      'Content-Type': 'application/json',
    },
    body: JSON.stringify({ meterId, billingMonth }),
  });
  const payload = await response.json().catch(() => null);
  if (!response.ok) throw new Error(payload?.detail || payload?.title || `Request failed (${response.status}).`);
}

const [meters, existingBills] = await Promise.all([
  collectPages('/api/meters', { status: 'Active' }),
  collectPages('/api/bills', { billingMonth }),
]);
const existingMeterIds = new Set(existingBills.map((bill) => bill.meterId.toLowerCase()));
const activeMeters = meters.filter((meter) => meter.status === 'Active');
const pendingMeters = activeMeters.filter((meter) => !existingMeterIds.has(meter.id.toLowerCase()));
let generated = 0;
let skipped = activeMeters.length - pendingMeters.length;
const failures = [];

for (const meter of pendingMeters) {
  try {
    await postBill(meter.id);
    generated += 1;
    console.log(`Generated ${billingMonth} bill for ${meter.meterNumber}.`);
  } catch (error) {
    const message = error instanceof Error ? error.message : 'Unknown error.';
    if (/already (been )?generated|already exists/i.test(message)) skipped += 1;
    else failures.push(`${meter.meterNumber}: ${message}`);
  }
}

console.log(`Billing run complete for ${billingMonth}: ${generated} generated, ${skipped} already present, ${failures.length} failed.`);
for (const failure of failures) console.error(failure);
if (failures.length > 0) process.exitCode = 1;
