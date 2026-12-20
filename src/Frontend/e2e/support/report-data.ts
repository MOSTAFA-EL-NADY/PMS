import { APIRequestContext } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { Session, apiContext, registerTenant } from './api';

/**
 * A big, reproducible data set for the reports, seeded through the real API, plus an independent
 * "oracle" that works out every figure the reports should show from the data it generated — in
 * TypeScript, never by asking the backend. Money is kept in integer cents.
 *
 * Volume: 30 categories × 2 items that sell, 2 items that last sold 45 days ago, 10 that never
 * sold; 3 stores (C holds stock only); ~1,200 sales over the last 90 days synced as offline sales
 * (the only API that takes a past sale time), 20 sales rung up today through checkout, 3 of them
 * voided, 4 returns today (one against a 10-day-old sale, one taken at another store) and a
 * purchase receipt that raises three items' cost after they sold.
 *
 * Days are counted in Asia/Tokyo (UTC+9, no daylight saving) — the browser runs there too, so a
 * local day never lines up with a UTC day.
 */

export const TIME_ZONE = 'Asia/Tokyo';
const TZ_OFFSET = 9 * 3_600_000;
export const DAY = 86_400_000;
const HOUR = 3_600_000;
export const TAX_RATE = 14;

/** Override with REPORT_E2E_SALES=5000 for a heavier run. */
export const HISTORY_SALES = Number(process.env['REPORT_E2E_SALES'] ?? 1_200);
export const HISTORY_DAYS = 90;
const SYNC_BATCH = 100;              // mirrors SaleLimits.MaxSyncBatchSize
const TODAY_SALES = 20;
const VOIDED_TODAY = [5, 11, 17];
const STORE_C_STOCK = 200;
const NEVER_SOLD_STOCK = 5;          // ≤ the default reorder point (15): every one is "low"
const RECEIVED_QTY = 10;

export type Method = 'cash' | 'card' | 'wallet' | 'points';
/** Every tender the reports list (the data set pays with the first three; points stay at zero). */
export const METHODS: Method[] = ['cash', 'card', 'wallet', 'points'];

export interface Item {
  sku: string; name: string; category: string; categoryId: string; variantId: string;
  priceCents: number; costCents: number;
  /** The cost now, in cents with up to 2 decimals (the server keeps 4 decimal places of money). */
  currentCostCents: number;
  kind: 'sell' | 'slow' | 'never';
}
export interface StoreRef { id: string; name: string }
export interface SaleLine { item: Item; qty: number; netCents: number; taxCents: number; costCents: number; lineId?: string }
export interface Sale {
  id: string; storeId: string; at: number; lines: SaleLine[]; totalCents: number;
  payments: { method: Method; cents: number }[]; voided: boolean; number: string; source: 'sync' | 'checkout';
}
export interface ReturnLine { sale: Sale; line: SaleLine; qty: number; refundCents: number; restock: boolean }
export interface Return { at: number; storeId: string; method: Method; lines: ReturnLine[]; refundCents: number }

export interface Dataset {
  session: Session;
  stores: { a: StoreRef; b: StoreRef; c: StoreRef };
  items: Item[];
  sales: Sale[];
  returns: Return[];
  /** Units added per `${variantId}|${storeId}` (adjustments + receipts). */
  stockIn: Map<string, number>;
  /** When the history was generated: no sale lies within 30 min of `baseNow − N days`. */
  baseNow: number;
  /** When seeding finished: "today" and every period are counted from here. */
  now: number;
  /** Items whose cost a purchase receipt raised after they sold. */
  recosted: Item[];
}

// ---------------------------------------------------------------- helpers

/** Deterministic PRNG (mulberry32), so every run builds the same data set. */
function rng(seed: number) {
  let a = seed >>> 0;
  const next = () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
  return { next, int: (min: number, max: number) => min + Math.floor(next() * (max - min + 1)) };
}

/** Money rounding as the server does it (2 decimals, halves away from zero), in cents. */
export const roundCents = (cents: number) => Math.sign(cents) * Math.round(Math.abs(cents) + 1e-9);
const taxOf = (netCents: number) => roundCents((netCents * TAX_RATE) / 100);
const dollars = (cents: number) => Math.round(cents) / 100;

export const localDate = (ms: number) => new Date(ms + TZ_OFFSET).toISOString().slice(0, 10);
export const startOfLocalDay = (ms: number) => Math.floor((ms + TZ_OFFSET) / DAY) * DAY - TZ_OFFSET;

async function call<T>(api: APIRequestContext, method: 'get' | 'post' | 'put', url: string, data?: unknown): Promise<T> {
  const response = await api[method](url, data === undefined ? undefined : { data });
  if (!response.ok()) throw new Error(`${method.toUpperCase()} ${url} failed: ${response.status()} ${await response.text()}`);
  return (await response.json()).data as T;
}

/** Runs `work` over `items`, `limit` at a time. */
async function inBatches<T>(items: T[], limit: number, work: (item: T) => Promise<unknown>) {
  for (let i = 0; i < items.length; i += limit) await Promise.all(items.slice(i, i + limit).map(work));
}

// ---------------------------------------------------------------- seeding

export interface SeedOptions {
  /** Sales spread over the last 90 days (default `HISTORY_SALES`). */
  historySales?: number;
  /** Organization name of the new tenant (default: a generated "E2E Org …"). */
  organizationName?: string;
  seed?: number;
}

export async function seedReportData(options: SeedOptions = {}): Promise<Dataset> {
  const historySales = options.historySales ?? HISTORY_SALES;
  /** Per item per selling store; grows with the history so a heavier run never sells out. */
  const INITIAL_STOCK = Math.max(1_000, historySales);
  const r = rng(options.seed ?? 20261121);
  // The business and its branches count days in TIME_ZONE, like the oracle below.
  const session = await registerTenant({ lang: 'en', storeName: 'Store A', organizationName: options.organizationName, timeZone: TIME_ZONE });
  const api = await apiContext(session.token);

  await call(api, 'put', 'tax-rate/default', { name: 'VAT', ratePercent: TAX_RATE });

  // Stores: A comes with the tenant; B sells too; C only holds stock.
  await call(api, 'post', 'store', { name: 'Store B', isActive: true });
  await call(api, 'post', 'store', { name: 'Store C', isWarehouse: true, isActive: true });
  const storeList = (await call<{ items: StoreRef[] }>(api, 'get', 'store?pageSize=200')).items;
  const byName = (name: string) => storeList.find(s => s.name === name)!;
  const stores = { a: byName('Store A'), b: byName('Store B'), c: byName('Store C') };

  // Catalog: 30 categories, 2 selling items each (distinct margins), 2 slow and 10 never-sold items.
  const categories = Array.from({ length: 30 }, (_, i) => `Category ${String(i + 1).padStart(2, '0')}`);
  await inBatches(categories, 10, name => call(api, 'post', 'category', { name }));
  const categoryIds = new Map((await call<{ items: { id: string; name: string }[] }>(api, 'get', 'category?pageSize=200'))
    .items.map(c => [c.name, c.id]));

  const specs: Omit<Item, 'variantId' | 'categoryId' | 'currentCostCents'>[] = [];
  for (let i = 0; i < 60; i++) {
    const priceCents = r.int(500, 20_000);
    specs.push({
      sku: `RPT-${String(i + 1).padStart(2, '0')}`, name: `Report Item ${String(i + 1).padStart(2, '0')}`,
      category: categories[Math.floor(i / 2)], priceCents,
      costCents: Math.round(priceCents * (0.25 + i * 0.009)), kind: 'sell',
    });
  }
  for (let i = 0; i < 2; i++) {
    specs.push({ sku: `SLOW-${i + 1}`, name: `Slow Item ${i + 1}`, category: categories[0], priceCents: 4_000 + i * 500, costCents: 1_500 + i * 100, kind: 'slow' });
  }
  for (let i = 0; i < 10; i++) {
    specs.push({ sku: `NEVER-${String(i + 1).padStart(2, '0')}`, name: `Never Item ${i + 1}`, category: categories[i], priceCents: 2_500 + i * 100, costCents: 1_000 + i * 50, kind: 'never' });
  }
  await inBatches(specs, 10, s => call(api, 'post', 'product', {
    name: s.name, category: s.category, sku: s.sku, price: dollars(s.priceCents), cost: dollars(s.costCents), status: 'active',
  }));
  const variantIds = new Map((await call<{ items: { sku: string; variantId: string }[] }>(api, 'get', 'product?pageSize=200'))
    .items.map(v => [v.sku, v.variantId]));
  const items: Item[] = specs.map(s => ({
    ...s, variantId: variantIds.get(s.sku)!, categoryId: categoryIds.get(s.category)!, currentCostCents: s.costCents,
  }));
  const selling = items.filter(i => i.kind === 'sell');
  const slow = items.filter(i => i.kind === 'slow');
  const never = items.filter(i => i.kind === 'never');

  // Stock.
  const stockIn = new Map<string, number>();
  const adjustments: { item: Item; storeId: string; qty: number }[] = [];
  for (const item of [...selling, ...slow]) {
    adjustments.push({ item, storeId: stores.a.id, qty: INITIAL_STOCK }, { item, storeId: stores.b.id, qty: INITIAL_STOCK });
  }
  for (const item of selling.slice(0, 20)) adjustments.push({ item, storeId: stores.c.id, qty: STORE_C_STOCK });
  for (const item of never) adjustments.push({ item, storeId: stores.a.id, qty: NEVER_SOLD_STOCK });
  await inBatches(adjustments, 12, a => call(api, 'post', 'inventory/adjust', {
    variantId: a.item.variantId, storeId: a.storeId, quantityChange: a.qty, reason: 'report seed',
  }));
  for (const a of adjustments) stockIn.set(`${a.item.variantId}|${a.storeId}`, (stockIn.get(`${a.item.variantId}|${a.storeId}`) ?? 0) + a.qty);

  // ---- history: ~1,200 sales over 90 days, synced as offline sales ----
  const baseNow = Date.now();
  const sales: Sale[] = [];
  const makeLines = (picks: { item: Item; qty: number }[]): SaleLine[] => picks.map(p => {
    const netCents = p.item.priceCents * p.qty;
    return { item: p.item, qty: p.qty, netCents, taxCents: taxOf(netCents), costCents: p.item.costCents };
  });
  const makePayments = (totalCents: number): Sale['payments'] => {
    const roll = r.next();
    if (roll < 0.45) return [{ method: 'cash', cents: totalCents }];
    if (roll < 0.8) return [{ method: 'card', cents: totalCents }];
    if (roll < 0.9) return [{ method: 'wallet', cents: totalCents }];
    const cash = Math.floor(totalCents / 3);
    return [{ method: 'cash', cents: cash }, { method: 'card', cents: totalCents - cash }];
  };
  const historySale = (at: number, storeId: string, picks: { item: Item; qty: number }[]): Sale => {
    const lines = makeLines(picks);
    const totalCents = lines.reduce((s, l) => s + l.netCents + l.taxCents, 0);
    return { id: randomUUID(), storeId, at, lines, totalCents, payments: makePayments(totalCents), voided: false, number: '', source: 'sync' };
  };
  const randomPicks = (maxLines: number, maxQty: number) => {
    const count = r.int(1, maxLines);
    const chosen = new Set<Item>();
    while (chosen.size < count) chosen.add(selling[r.int(0, selling.length - 1)]);
    return [...chosen].map(item => ({ item, qty: r.next() < 0.7 ? r.int(1, 4) : r.int(5, 20) }));
  };

  for (let k = 0; k < historySales; k++) {
    // Whole days back plus 0.5–23.5 h: never within 30 minutes of `baseNow − N days`.
    const at = baseNow - r.int(0, HISTORY_DAYS - 1) * DAY - Math.round((0.5 + r.next() * 23) * HOUR);
    sales.push(historySale(at, r.next() < 0.65 ? stores.a.id : stores.b.id, randomPicks(5, 20)));
  }
  // The two slow items each sold once, 45 days ago, and never again.
  for (const item of slow) sales.push(historySale(baseNow - 45 * DAY - 2 * HOUR, stores.a.id, [{ item, qty: 3 }]));
  // Just either side of a Tokyo midnight, five days ago.
  const midnight = startOfLocalDay(baseNow - 5 * DAY);
  sales.push(historySale(midnight - 30_000, stores.a.id, [{ item: selling[0], qty: 1 }]));
  sales.push(historySale(midnight + 30_000, stores.a.id, [{ item: selling[1], qty: 1 }]));
  // A sale 10 days ago that comes back today.
  const tenDaysAgo = historySale(baseNow - 10 * DAY - 3 * HOUR, stores.a.id, [{ item: selling[10], qty: 3 }, { item: selling[11], qty: 2 }]);
  sales.push(tenDaysAgo);

  const toSync = sales.map(s => ({
    id: s.id, storeId: s.storeId, transactionDateTime: new Date(s.at).toISOString(),
    lines: s.lines.map(l => ({ variantId: l.item.variantId, quantity: l.qty, unitPrice: dollars(l.item.priceCents), taxRatePercent: TAX_RATE })),
    payments: s.payments.map(p => ({ method: p.method, amount: dollars(p.cents) })),
  }));
  const synced = new Map<string, string>();
  for (let i = 0; i < toSync.length; i += SYNC_BATCH) {
    const results = await call<{ results: { id: string; status: string; number?: string; error?: unknown }[] }>(
      api, 'post', 'pos/sync', { sales: toSync.slice(i, i + SYNC_BATCH) });
    for (const res of results.results) {
      if (res.status === 'rejected') throw new Error(`offline sale rejected: ${JSON.stringify(res)}`);
      synced.set(res.id, res.number ?? '');
    }
  }
  for (const s of sales) s.number = synced.get(s.id) ?? '';

  // ---- today: 20 checkout sales, 3 voided ----
  const checkoutPicks: { item: Item; qty: number }[][] = [];
  for (let k = 0; k < TODAY_SALES; k++) checkoutPicks.push(randomPicks(4, 5));
  // Sale #2 has a line of 4 units at an even price, returned 2 + 2 below.
  const evenItem = selling.find(i => i.priceCents % 2 === 0 && !checkoutPicks[1].some(p => p.item === i))!;
  checkoutPicks[1] = [{ item: evenItem, qty: 4 }, ...checkoutPicks[1].filter(p => p.item !== evenItem).slice(0, 2)];

  for (let k = 0; k < TODAY_SALES; k++) {
    const storeId = k % 3 === 2 ? stores.b.id : stores.a.id;
    const lines = makeLines(checkoutPicks[k]);
    const totalCents = lines.reduce((s, l) => s + l.netCents + l.taxCents, 0);
    const payments = makePayments(totalCents);
    const dto = await call<{ id: string; number: string; transactionDateTime: string; lines: { id: string; sku: string }[] }>(
      api, 'post', 'pos/checkout', {
        storeId,
        lines: lines.map(l => ({ variantId: l.item.variantId, quantity: l.qty })),
        payments: payments.map(p => ({ method: p.method, amount: dollars(p.cents) })),
      });
    for (const line of lines) line.lineId = dto.lines.find(d => d.sku === line.item.sku)!.id;
    sales.push({ id: dto.id, storeId, at: Date.parse(dto.transactionDateTime), lines, totalCents, payments, voided: false, number: dto.number, source: 'checkout' });
  }
  const today = sales.filter(s => s.source === 'checkout');
  for (const k of VOIDED_TODAY) {
    await call(api, 'post', `pos/orders/${today[k].id}/void`, { reason: 'report test' });
    today[k].voided = true;
  }

  // ---- returns, all today ----
  const lineIdsOf = async (sale: Sale) => {
    const dto = await call<{ lines: { id: string; sku: string }[] }>(api, 'get', `pos/orders/${sale.id}`);
    for (const line of sale.lines) line.lineId = dto.lines.find(d => d.sku === line.item.sku)!.id;
  };
  await lineIdsOf(tenDaysAgo);
  const returns: Return[] = [];
  const takeBack = async (sale: Sale, storeId: string, method: Method, parts: { line: SaleLine; qty: number; restock: boolean }[]) => {
    const dto = await call<{ returnDateTime: string; refundTotal: number; lines: { sku: string; quantity: number; refundAmount: number }[] }>(
      api, 'post', 'returns', {
        orderId: sale.id, storeId, reason: 'changedMind', refundMethod: method,
        lines: parts.map(p => ({ orderLineId: p.line.lineId, quantity: p.qty, condition: p.restock ? 'good' : 'damaged', restock: p.restock })),
      });
    const lines = parts.map(p => {
      const earlier = returns.flatMap(x => x.lines).filter(l => l.line === p.line);
      const left = p.line.qty - earlier.reduce((s, l) => s + l.qty, 0);
      const lineTotal = p.line.netCents + p.line.taxCents;
      const refundCents = p.qty === left
        ? lineTotal - earlier.reduce((s, l) => s + l.refundCents, 0)
        : roundCents((lineTotal * p.qty) / p.line.qty);
      return { sale, line: p.line, qty: p.qty, refundCents, restock: p.restock };
    });
    const refundCents = lines.reduce((s, l) => s + l.refundCents, 0);
    if (Math.round(dto.refundTotal * 100) !== refundCents) {
      throw new Error(`refund mismatch: server ${dto.refundTotal}, expected ${refundCents / 100}`);
    }
    returns.push({ at: Date.parse(dto.returnDateTime), storeId, method, lines, refundCents });
  };
  await takeBack(today[0], stores.a.id, 'cash', [{ line: today[0].lines[0], qty: today[0].lines[0].qty, restock: true }]);
  await takeBack(today[1], stores.b.id, 'card', [{ line: today[1].lines[0], qty: 2, restock: false }]);
  await takeBack(tenDaysAgo, stores.a.id, 'wallet', [{ line: tenDaysAgo.lines[0], qty: 3, restock: true }]);
  await takeBack(today[1], stores.a.id, 'cash', [{ line: today[1].lines[0], qty: 2, restock: true }]);

  // ---- a receipt raises the cost of three items that already sold ----
  const supplier = await call<{ id: string }>(api, 'post', 'suppliers', { name: 'Report Supplier' });
  const recosted = [selling[0], selling[1], selling[2]];
  const po = await call<{ id: string }>(api, 'post', 'purchase-orders', {
    supplierId: supplier.id, storeId: stores.a.id,
    lines: recosted.map(i => ({ variantId: i.variantId, quantity: RECEIVED_QTY, unitCost: dollars(i.costCents) })),
  });
  const ordered = await call<{ lines: { id: string; variantId: string }[] }>(api, 'post', `purchase-orders/${po.id}/submit`);
  await call(api, 'post', `purchase-orders/${po.id}/receipts`, {
    id: randomUUID(), note: 'new supplier price',
    lines: recosted.map(i => ({
      lineId: ordered.lines.find(l => l.variantId === i.variantId)!.id, quantity: RECEIVED_QTY,
      unitCost: dollars(Math.round(i.costCents * 1.5)),
    })),
  });
  // The cost becomes the weighted average of the units on hand in every store (in − sold, voids
  // put back, + restocked returns; all at the old cost) and the units received at the new one,
  // rounded to 4 decimal places of money: 2 decimals of a cent.
  const onHandEverywhere = (item: Item) => {
    let qty = 0;
    for (const [key, n] of stockIn) if (key.startsWith(`${item.variantId}|`)) qty += n;
    for (const s of sales) if (!s.voided) for (const l of s.lines) if (l.item === item) qty -= l.qty;
    for (const x of returns) for (const l of x.lines) if (l.restock && l.line.item === item) qty += l.qty;
    return qty;
  };
  for (const item of recosted) {
    const before = onHandEverywhere(item);
    const newCents = Math.round(item.costCents * 1.5);
    item.currentCostCents = before <= 0 ? newCents
      : Math.round((100 * (before * item.costCents + RECEIVED_QTY * newCents)) / (before + RECEIVED_QTY)) / 100;
    const key = `${item.variantId}|${stores.a.id}`;
    stockIn.set(key, (stockIn.get(key) ?? 0) + RECEIVED_QTY);
  }

  await api.dispose();
  return { session, stores, items, sales, returns, stockIn, baseNow, now: Date.now(), recosted };
}

// ---------------------------------------------------------------- oracle

export interface Range { from: number; to: number; storeId?: string }

export type Period = 'today' | 'week' | 'month' | 'thisMonth';

/** The local-day range a period pill covers, as the browser (in Tokyo) works it out. */
export function periodRange(period: Period, now: number, storeId?: string): Range {
  const afterToday = startOfLocalDay(now) + DAY;
  if (period === 'thisMonth') {
    const local = new Date(now + TZ_OFFSET);
    return { from: Date.UTC(local.getUTCFullYear(), local.getUTCMonth(), 1) - TZ_OFFSET, to: afterToday, storeId };
  }
  const days = { today: 1, week: 7, month: 30 }[period];
  return { from: afterToday - days * DAY, to: afterToday, storeId };
}

export const lastDaysRange = (days: number, now: number, storeId?: string): Range =>
  ({ from: startOfLocalDay(now) + DAY - days * DAY, to: startOfLocalDay(now) + DAY, storeId });

export const previous = (range: Range): Range => ({ from: range.from - (range.to - range.from), to: range.from, storeId: range.storeId });

const inRange = (at: number, range: Range) => at >= range.from && at < range.to;

export interface Totals {
  saleCount: number; itemsSold: number; itemsReturned: number; grossCents: number; taxCents: number;
  returnCount: number; refundTotalCents: number; refundNetCents: number; netCents: number; averageCents: number;
  costCents: number; profitCents: number; marginPercent: number | null;
}

/** A sold line (+) or a returned line (−), tax excluded, cost at the time of sale. */
interface Fact { item: Item; storeId: string; qty: number; net: number; cost: number }

export class Oracle {
  constructor(private ds: Dataset) {}

  sold(range: Range): Sale[] {
    return this.ds.sales.filter(s => !s.voided && inRange(s.at, range) && (!range.storeId || s.storeId === range.storeId));
  }

  returned(range: Range): Return[] {
    return this.ds.returns.filter(r => inRange(r.at, range) && (!range.storeId || r.storeId === range.storeId));
  }

  facts(range: Range): Fact[] {
    const sold = this.sold(range).flatMap(s => s.lines.map(l => ({ item: l.item, storeId: s.storeId, qty: l.qty, net: l.netCents, cost: l.costCents * l.qty })));
    const back = this.returned(range).flatMap(r => r.lines.map(l => ({
      item: l.line.item, storeId: r.storeId, qty: -l.qty, net: -(l.qty * l.line.netCents) / l.line.qty, cost: -(l.qty * l.line.costCents),
    })));
    return [...sold, ...back];
  }

  totals(range: Range): Totals {
    const sales = this.sold(range);
    const returns = this.returned(range);
    const grossCents = sales.reduce((s, x) => s + x.lines.reduce((t, l) => t + l.netCents, 0), 0);
    const refundNetCents = roundCents(returns.reduce((s, r) => s + r.lines.reduce((t, l) => t + (l.qty * l.line.netCents) / l.line.qty, 0), 0));
    const costSold = sales.reduce((s, x) => s + x.lines.reduce((t, l) => t + l.costCents * l.qty, 0), 0);
    const costBack = returns.reduce((s, r) => s + r.lines.reduce((t, l) => t + l.qty * l.line.costCents, 0), 0);
    const netCents = grossCents - refundNetCents;
    const costCents = roundCents(costSold - costBack);
    const profitCents = netCents - costCents;
    return {
      saleCount: sales.length,
      itemsSold: sales.reduce((s, x) => s + x.lines.reduce((t, l) => t + l.qty, 0), 0),
      itemsReturned: returns.reduce((s, r) => s + r.lines.reduce((t, l) => t + l.qty, 0), 0),
      grossCents,
      taxCents: sales.reduce((s, x) => s + x.lines.reduce((t, l) => t + l.taxCents, 0), 0),
      returnCount: returns.length,
      refundTotalCents: returns.reduce((s, r) => s + r.refundCents, 0),
      refundNetCents, netCents,
      averageCents: sales.length ? roundCents(grossCents / sales.length) : 0,
      costCents, profitCents,
      marginPercent: netCents === 0 ? null : (profitCents / netCents) * 100,
    };
  }

  paymentMix(range: Range): Record<Method, { received: number; refunded: number; net: number }> {
    const mix = Object.fromEntries(METHODS.map(m => [m, { received: 0, refunded: 0, net: 0 }])) as Record<Method, { received: number; refunded: number; net: number }>;
    for (const s of this.sold(range)) for (const p of s.payments) mix[p.method].received += p.cents;
    for (const r of this.returned(range)) mix[r.method].refunded += r.refundCents;
    for (const m of METHODS) mix[m].net = mix[m].received - mix[m].refunded;
    return mix;
  }

  /** Net sales per local day, oldest first, every day of the range. */
  trend(range: Range): { date: string; netCents: number; count: number }[] {
    const days: { date: string; netCents: number; count: number }[] = [];
    for (let d = range.from; d < range.to; d += DAY) {
      const day = { from: d, to: d + DAY, storeId: range.storeId };
      const sales = this.sold(day);
      const gross = sales.reduce((s, x) => s + x.lines.reduce((t, l) => t + l.netCents, 0), 0);
      const refundNet = roundCents(this.returned(day).reduce((s, r) => s + r.lines.reduce((t, l) => t + (l.qty * l.line.netCents) / l.line.qty, 0), 0));
      days.push({ date: localDate(d), netCents: gross - refundNet, count: sales.length });
    }
    return days;
  }

  categories(range: Range) {
    const groups = new Map<string, { categoryId: string; category: string; qty: number; net: number; cost: number }>();
    for (const f of this.facts(range)) {
      const g = groups.get(f.item.categoryId) ?? { categoryId: f.item.categoryId, category: f.item.category, qty: 0, net: 0, cost: 0 };
      g.qty += f.qty; g.net += f.net; g.cost += f.cost;
      groups.set(f.item.categoryId, g);
    }
    return [...groups.values()]
      .sort((x, y) => y.net - x.net || (x.categoryId < y.categoryId ? -1 : 1))
      .map(g => ({ ...g, netCents: roundCents(g.net), profitCents: roundCents(g.net) - roundCents(g.cost) }));
  }

  stores(range: Range) {
    const groups = new Map<string, { storeId: string; count: number; gross: number; refundNet: number }>();
    const get = (id: string) => groups.get(id) ?? groups.set(id, { storeId: id, count: 0, gross: 0, refundNet: 0 }).get(id)!;
    for (const s of this.sold(range)) { const g = get(s.storeId); g.count++; g.gross += s.lines.reduce((t, l) => t + l.netCents, 0); }
    for (const r of this.returned(range)) get(r.storeId).refundNet += r.lines.reduce((t, l) => t + (l.qty * l.line.netCents) / l.line.qty, 0);
    return [...groups.values()]
      .sort((x, y) => (y.gross - y.refundNet) - (x.gross - x.refundNet) || (x.storeId < y.storeId ? -1 : 1))
      .map(g => ({ ...g, refundNetCents: roundCents(g.refundNet), netCents: g.gross - roundCents(g.refundNet) }));
  }

  products(range: Range, sort: 'netSales' | 'quantity' | 'profit' | 'margin') {
    const groups = new Map<string, { item: Item; qty: number; net: number; cost: number }>();
    for (const f of this.facts(range)) {
      const g = groups.get(f.item.variantId) ?? { item: f.item, qty: 0, net: 0, cost: 0 };
      g.qty += f.qty; g.net += f.net; g.cost += f.cost;
      groups.set(f.item.variantId, g);
    }
    const key = (g: { qty: number; net: number; cost: number }) => ({
      netSales: g.net, quantity: g.qty, profit: g.net - g.cost, margin: g.net === 0 ? 0 : (g.net - g.cost) / g.net,
    })[sort];
    return [...groups.values()]
      .sort((x, y) => key(y) - key(x) || (x.item.variantId < y.item.variantId ? -1 : 1))
      .map(g => {
        const netCents = roundCents(g.net);
        const costCents = roundCents(g.cost);
        return { ...g, netCents, costCents, profitCents: netCents - costCents, marginPercent: netCents === 0 ? null : ((netCents - costCents) / netCents) * 100 };
      });
  }

  /** Units on hand per item at a store (or summed over all stores): in − sold (voids put back) + restocked returns. */
  onHand(item: Item, storeId: string): number {
    let qty = this.ds.stockIn.get(`${item.variantId}|${storeId}`) ?? 0;
    for (const s of this.ds.sales) if (!s.voided && s.storeId === storeId) for (const l of s.lines) if (l.item === item) qty -= l.qty;
    for (const r of this.ds.returns) if (r.storeId === storeId) for (const l of r.lines) if (l.restock && l.line.item === item) qty += l.qty;
    return qty;
  }

  /** Stock rows that hold something: what the valuation counts. */
  stockRows(storeId?: string) {
    const storeIds = storeId ? [storeId] : [this.ds.stores.a.id, this.ds.stores.b.id, this.ds.stores.c.id];
    return this.ds.items.flatMap(item => storeIds
      .filter(id => this.ds.stockIn.has(`${item.variantId}|${id}`))
      .map(id => ({ item, storeId: id, onHand: this.onHand(item, id) }))
      .filter(row => row.onHand > 0));
  }

  valuation(storeId?: string) {
    const groups = new Map<string, { item: Item; onHand: number }>();
    for (const row of this.stockRows(storeId)) {
      const g = groups.get(row.item.variantId) ?? { item: row.item, onHand: 0 };
      g.onHand += row.onHand;
      groups.set(row.item.variantId, g);
    }
    return [...groups.values()]
      // Unrounded, as the server sums it; a figure on screen is this rounded to the cent.
      .map(g => ({ ...g, costCents: g.onHand * g.item.currentCostCents, retailCents: g.onHand * g.item.priceCents }))
      .sort((x, y) => y.costCents - x.costCents || (x.item.variantId < y.item.variantId ? -1 : 1));
  }

  valuationTotals(storeId?: string) {
    const rows = this.valuation(storeId);
    return {
      itemCount: rows.length,
      units: rows.reduce((s, r) => s + r.onHand, 0),
      costCents: rows.reduce((s, r) => s + r.costCents, 0),
      retailCents: rows.reduce((s, r) => s + r.retailCents, 0),
    };
  }

  /** In stock (store filter), no non-voided sale in the last `days` days. */
  slowMovers(days: number, storeId?: string) {
    const since = this.ds.baseNow - days * DAY;
    const lastSold = (item: Item) => Math.max(-Infinity, ...this.ds.sales
      .filter(s => !s.voided && (!storeId || s.storeId === storeId) && s.lines.some(l => l.item === item))
      .map(s => s.at));
    return this.valuation(storeId)
      .filter(g => lastSold(g.item) < since)
      .map(g => ({ ...g, lastSoldAt: Number.isFinite(lastSold(g.item)) ? lastSold(g.item) : null }));
  }

  /** Stock rows at or below their reorder point (default 15), or out. */
  /** Every item at every store, an item never stocked at a store counting there at 0 (out of stock). */
  lowStockRows(): number {
    const storeIds = [this.ds.stores.a.id, this.ds.stores.b.id, this.ds.stores.c.id];
    return this.ds.items.flatMap(item => storeIds.map(id => this.onHand(item, id)))
      .filter(qty => qty <= 15).length;
  }
}
