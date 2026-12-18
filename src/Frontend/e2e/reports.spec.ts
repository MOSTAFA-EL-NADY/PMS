import { Browser, Locator, Page, expect, test } from '@playwright/test';
import { readFile } from 'node:fs/promises';
import { apiContext, registerTenant, signInWithStorage } from './support/api';
import { Lang, tr } from './support/i18n';
import {
  DAY, Dataset, HISTORY_SALES, METHODS, Oracle, Period, Range, TIME_ZONE, lastDaysRange, localDate, periodRange,
  previous, seedReportData,
} from './support/report-data';
import { findUntranslated, watchConsole } from './support/scanner';
import { XlsxSheet, readXlsx } from './support/read-xlsx';

/**
 * Reports and dashboard under a heavy, known data set (see support/report-data.ts): ~1,200 sales
 * over 90 days across two selling stores, 20 checkout sales today (3 voided), 4 returns (one of a
 * 10-day-old sale, one at another store), a cost change after selling, never-sold and slow items.
 * Every figure on screen is compared with what the test itself works out from that data. The
 * browser runs in Asia/Tokyo so local days never line up with UTC days.
 *
 * Tagged @heavy: seeding takes a minute or two. Skip with `npm run e2e -- --grep-invert @heavy`.
 */

const en = (key: string, params?: Record<string, string | number>) => tr('en', key, params);
const SORTS = ['netSales', 'quantity', 'profit', 'margin'] as const;
const PAGE = 25;                     // mirrors Paging.ReportPageSize
const MAX_TREND_LABELS = 15;         // mirrors REPORTS.maxTrendLabels
const MAX_RANGE_DAYS = 367;          // mirrors ReportLimits.MaxRangeDays
const SPEED_BUDGET_MS = 2_000;

/** The number in a piece of text ("-$1,234.50 vs …" → -1234.5); Western digits in both languages. */
function parseNumber(text: string): number {
  const cleaned = text.replace(/[−–]/g, '-').replace(/[^\d.\-]/g, '');
  const value = Number(cleaned);
  if (cleaned === '' || Number.isNaN(value)) throw new Error(`no number in "${text}"`);
  return value;
}
const numberIn = async (locator: Locator) => parseNumber(await locator.innerText());

/** `cents` may carry fractions of a cent (a weighted-average cost has 4 decimals); the screen shows it rounded. */
async function expectMoney(locator: Locator, cents: number) {
  await expect.poll(() => numberIn(locator), { message: `money in ${locator}` }).toBeCloseTo(Math.round(cents) / 100, 2);
}
async function expectCount(locator: Locator, count: number) {
  await expect.poll(() => numberIn(locator), { message: `count in ${locator}` }).toBe(count);
}
/** A percent shown with `decimals` decimals is within half a step of the exact value. */
async function expectPercent(locator: Locator, value: number, decimals: number) {
  await expect.poll(async () => Math.abs((await numberIn(locator)) - value) <= 0.5 * 10 ** -decimals + 1e-6,
    { message: `percent ${value} in ${locator}` }).toBe(true);
}

const change = (current: number, prev: number) => (prev ? ((current - prev) / Math.abs(prev)) * 100 : null);

// ------------------------------------------------------------------ export helpers

/** How long an export may take before the test stops waiting and says why no file came. */
const EXPORT_TIMEOUT_MS = 30_000;
/** How much of each failed response or browser error the export failure message quotes. */
const EXPORT_DIAGNOSTIC_CHARS = 1_500;

/** Clicks Export → Excel and opens the downloaded workbook. */
async function exportExcel(p: Page, lang: Lang = 'en') {
  // A reload of the page while exporting (e.g. the dev server re-bundling a lazy dependency) loses the click.
  let reloads = 0;
  const onNavigate = (frame: { parentFrame(): unknown }) => { if (!frame.parentFrame()) reloads++; };
  p.on('framenavigated', onNavigate);
  // What went wrong behind the generic message: failed API calls and browser errors seen while exporting.
  const problems: string[] = [];
  const onResponse = async (r: { status(): number; url(): string; text(): Promise<string> }) => {
    if (r.status() < 400) return;
    const body = await r.text().catch(() => '');
    problems.push(`HTTP ${r.status()} ${r.url()} ${body.slice(0, EXPORT_DIAGNOSTIC_CHARS)}`);
  };
  const onConsole = (m: { type(): string; text(): string }) => {
    if (m.type() === 'error' || m.type() === 'warning') problems.push(`console.${m.type()}: ${m.text().slice(0, EXPORT_DIAGNOSTIC_CHARS)}`);
  };
  const onPageError = (e: Error) => problems.push(`page error: ${(e.stack ?? String(e)).slice(0, EXPORT_DIAGNOSTIC_CHARS)}`);
  p.on('response', onResponse);
  p.on('console', onConsole);
  const onRequestFailed = (r: { url(): string; failure(): { errorText: string } | null }) =>
    problems.push(`request failed ${r.url()} ${r.failure()?.errorText ?? ''}`);
  p.on('pageerror', onPageError);
  p.on('requestfailed', onRequestFailed);
  const download = p.waitForEvent('download', { timeout: EXPORT_TIMEOUT_MS });
  await p.locator('.export-toggle').click();
  await p.getByRole('menuitem', { name: tr(lang, 'reports.export.excel') }).click();
  const file = await download.catch(async (error: unknown) => {
    const shown = await p.locator('.report-message.error').textContent({ timeout: 1_000 }).catch(() => null);
    throw new Error(
      `Excel export produced no file within ${EXPORT_TIMEOUT_MS} ms. ` +
      (shown ? `The screen shows the export error "${shown.trim()}". ` : 'The screen shows no export error. ') +
      `Page reloads while exporting: ${reloads}. URL: ${p.url()}. ` +
      `Problems seen: ${problems.length ? problems.join(' | ') : 'none'}. Cause: ${String(error)}`);
  }).finally(() => {
    p.off('framenavigated', onNavigate);
    p.off('response', onResponse);
    p.off('console', onConsole);
    p.off('pageerror', onPageError);
    p.off('requestfailed', onRequestFailed);
  });
  const workbook = readXlsx(new Uint8Array(await readFile((await file.path())!)));
  return { workbook, fileName: file.suggestedFilename() };
}

/** The data rows of a sheet: everything under its frozen header row, whose first cell must be `firstHeader`. */
function dataRows(sheet: XlsxSheet, firstHeader: string): unknown[][] {
  const header = sheet.frozenRows;
  expect(header, `frozen header row in sheet ${sheet.name}`).toBeGreaterThan(0);
  expect(sheet.cell(header, 1).value).toBe(firstHeader);
  const rows: unknown[][] = [];
  for (let n = header + 1; n <= sheet.rowCount; n++) {
    rows.push(Array.from({ length: sheet.columnCount }, (_, i) => sheet.cell(n, i + 1).value));
  }
  return rows;
}

const metaValue = (sheet: XlsxSheet, label: string) => {
  for (let n = 1; n <= sheet.rowCount; n++) if (sheet.cell(n, 1).value === label) return sheet.cell(n, 2).value;
  return undefined;
};

test.describe.serial('@heavy reports and dashboard under a heavy data set', () => {
  test.setTimeout(240_000);

  let browser: Browser;
  let page: Page;
  let ds: Dataset;
  let oracle: Oracle;
  let consoleProblems: string[];
  let storeName: Record<string, string>;

  test.beforeAll(async ({ browser: b }) => {
    test.setTimeout(600_000);
    browser = b;
    ds = await seedReportData();
    oracle = new Oracle(ds);
    storeName = { [ds.stores.a.id]: 'Store A', [ds.stores.b.id]: 'Store B', [ds.stores.c.id]: 'Store C' };
    const context = await browser.newContext({ timezoneId: TIME_ZONE, viewport: { width: 1440, height: 900 }, ignoreHTTPSErrors: true });
    page = await context.newPage();
    consoleProblems = watchConsole(page);
    await signInWithStorage(page, ds.session);
  });

  test.afterAll(async () => {
    expect(consoleProblems ?? []).toEqual([]);
    await page?.context().close();
  });

  // ------------------------------------------------------------------ helpers

  const pill = (labelKey: string) => page.getByRole('button', { name: en(labelKey), exact: true });
  const storeSelect = () => page.getByRole('combobox', { name: en('pos.store') });

  async function openReports(tab: 'sales' | 'products' | 'inventory' = 'sales') {
    await page.goto('/reports');
    await expect(page.getByRole('heading', { name: en('reports.title') })).toBeVisible();
    if (tab !== 'sales') await page.getByRole('tab', { name: en(`reports.tabs.${tab}`) }).click();
  }

  /** Custom range of whole local days, both included. */
  async function customRange(firstDay: string, lastDay: string) {
    await pill('reports.periods.custom').click();
    const from = page.getByLabel(en('reports.from'), { exact: true });
    const to = page.getByLabel(en('reports.to'), { exact: true });
    await from.fill(firstDay);
    await from.dispatchEvent('change');
    await to.fill(lastDay);
    await to.dispatchEvent('change');
  }

  async function expectSalesKpis(range: Range) {
    const t = oracle.totals(range);
    const p = oracle.totals(previous(range));
    await expectCount(page.getByTestId('report-sale-count'), t.saleCount);
    await expectMoney(page.getByTestId('report-net-sales'), t.netCents);
    await expectMoney(page.getByTestId('report-net-sales-previous'), p.netCents);
    await expectMoney(page.getByTestId('report-gross-profit'), t.profitCents);
    await expectMoney(page.getByTestId('report-refunds'), t.refundTotalCents);
    if (t.marginPercent !== null) await expectPercent(page.getByTestId('report-margin'), t.marginPercent, 1);
    await expectMoney(page.getByTestId('stat-gross-sales'), t.grossCents);
    await expectMoney(page.getByTestId('stat-refund-net'), t.refundNetCents);
    await expectMoney(page.getByTestId('stat-tax'), t.taxCents);
    await expectMoney(page.getByTestId('stat-average-sale'), t.averageCents);
    await expectCount(page.getByTestId('stat-items-sold'), t.itemsSold);
    await expectCount(page.getByTestId('stat-items-returned'), t.itemsReturned);
    await expectMoney(page.getByTestId('stat-cost-of-goods'), t.costCents);

    const mix = oracle.paymentMix(range);
    for (const method of METHODS) {
      const cells = page.getByTestId('payment-methods').locator(`tr[data-method="${method}"] td`);
      await expectMoney(cells.nth(1), mix[method].received);
      await expectMoney(cells.nth(2), mix[method].refunded);
      await expectMoney(cells.nth(3), mix[method].net);
    }
  }

  /** Opens the page of a paged report card that holds `sku`, once its first page shows `skus`. */
  async function pageTo(card: Locator, skus: string[], sku: string) {
    const rows = card.locator('tbody tr');
    await expect.poll(() => rows.evaluateAll(rs => rs.map(r => r.getAttribute('data-sku')))).toEqual(skus.slice(0, PAGE));
    const target = Math.floor(skus.indexOf(sku) / PAGE) + 1;
    for (let p = 2; p <= target; p++) {
      await card.getByRole('button', { name: en('sales.history.next') }).click();
      await expect(card.getByTestId('pager-text')).toContainText(en('reports.pageOf', { page: p, pages: Math.ceil(skus.length / PAGE), total: skus.length }));
    }
    return card.locator(`tr[data-sku="${sku}"] td`);
  }

  /** Bars and which days are empty, as drawn. */
  async function barsOf(container: Locator) {
    return container.locator('.chart-bar').evaluateAll(bars => bars.map(b => !b.classList.contains('zero')));
  }

  // ------------------------------------------------------------------ dashboard

  test('the data set landed: every synced sale, today\'s sales, voids and returns', async () => {
    expect(ds.sales.filter(s => s.source === 'sync').length).toBeGreaterThanOrEqual(HISTORY_SALES);
    expect(ds.sales.filter(s => s.source === 'checkout').length).toBe(20);
    expect(ds.sales.filter(s => s.voided).length).toBe(3);
    expect(ds.returns.length).toBe(4);
    expect(ds.sales.every(s => s.number !== '')).toBe(true);
    // Heavy enough to matter: thousands of units over 1,200+ receipts.
    expect(ds.sales.reduce((s, x) => s + x.lines.reduce((t, l) => t + l.qty, 0), 0)).toBeGreaterThan(3_000);
  });

  for (const period of ['today', 'week', 'month'] as const) {
    test(`dashboard (${period}): cards, change, trend, top products, payment mix`, async () => {
      await page.goto('/dashboard');
      await pill(`reports.periods.${period}`).click();
      const range = periodRange(period, ds.now);
      const t = oracle.totals(range);
      const p = oracle.totals(previous(range));

      await expectCount(page.getByTestId('kpi-sale-count'), t.saleCount);
      await expectMoney(page.getByTestId('kpi-net-sales'), t.netCents);
      await expectMoney(page.getByTestId('kpi-avg-sale'), t.averageCents);
      await expectMoney(page.getByTestId('kpi-refunds'), t.refundTotalCents);
      await expectCount(page.getByTestId('kpi-return-count'), t.returnCount);
      await expectMoney(page.getByTestId('kpi-net-sales-previous'), p.netCents);
      await expectCount(page.getByTestId('kpi-sale-count-previous'), p.saleCount);

      const netChange = change(t.netCents, p.netCents);
      if (netChange === null) {
        await expect(page.getByTestId('kpi-net-sales-change')).toHaveCount(0);
      } else {
        await expectPercent(page.getByTestId('kpi-net-sales-change'), netChange, 1);
        await expect(page.getByTestId('kpi-net-sales-change')).toHaveClass(netChange > 0 ? /up/ : netChange < 0 ? /down/ : /kpi-trend/);
      }
      const refundChange = change(t.refundTotalCents, p.refundTotalCents);
      if (refundChange !== null && refundChange !== 0) {
        // More refunds is bad news: shown as "down".
        await expect(page.getByTestId('kpi-refunds-change')).toHaveClass(refundChange > 0 ? /down/ : /up/);
      }

      // Today has no chart of its own: the dashboard shows the last week instead.
      const trendRange = period === 'today' ? lastDaysRange(7, ds.now) : range;
      const expected = oracle.trend(trendRange);
      await expect.poll(() => barsOf(page.getByTestId('dashboard-trend'))).toEqual(expected.map(d => d.netCents > 0));

      const top = oracle.products(range, 'netSales').slice(0, 5);
      await expect.poll(() => page.getByTestId('top-product').evaluateAll(rows => rows.map(r => r.getAttribute('data-sku'))))
        .toEqual(top.map(r => r.item.sku));
      await expectMoney(page.getByTestId('top-product').first().locator('td').nth(3), top[0].netCents);

      const mix = oracle.paymentMix(range);
      const received = METHODS.reduce((s, m) => s + Math.max(0, mix[m].received), 0);
      for (const method of METHODS) {
        const legend = page.locator(`.donut-legend-item[data-method="${method}"]`);
        await expectMoney(legend.locator('.donut-amount'), mix[method].received);
        await expectPercent(legend.locator('.donut-pct'), received ? (mix[method].received / received) * 100 : 0, 0);
      }
    });
  }

  test('dashboard: low stock, and recent sales newest first including a voided one', async () => {
    await page.goto('/dashboard');
    await expectCount(page.getByTestId('low-stock-count'), oracle.lowStockRows());
    const listed = await page.locator('.alert-item').evaluateAll(rows => rows.map(r => r.getAttribute('data-sku')));
    expect(listed).toHaveLength(5);
    expect(listed.every(sku => sku!.startsWith('NEVER-'))).toBe(true);

    const newest = [...ds.sales].sort((x, y) => y.at - x.at).slice(0, 5);
    const rows = page.getByTestId('recent-sale');
    await expect(rows).toHaveCount(5);
    for (let i = 0; i < 5; i++) {
      await expect(rows.nth(i)).toContainText(`#${newest[i].number}`);
      await expectMoney(rows.nth(i).locator('td').nth(4), newest[i].totalCents);
      if (newest[i].voided) await expect(rows.nth(i)).toContainText(en('sales.status.Voided'));
    }
  });

  test('dashboard: one store at a time; the stock-only store shows nothing', async () => {
    await page.goto('/dashboard');
    await pill('reports.periods.month').click();
    for (const store of [ds.stores.b, ds.stores.a, ds.stores.c]) {
      await storeSelect().selectOption({ label: store.name });
      const t = oracle.totals(periodRange('month', ds.now, store.id));
      await expectCount(page.getByTestId('kpi-sale-count'), t.saleCount);
      await expectMoney(page.getByTestId('kpi-net-sales'), t.netCents);
      await expectMoney(page.getByTestId('kpi-refunds'), t.refundTotalCents);
    }
    expect(oracle.totals(periodRange('month', ds.now, ds.stores.c.id)).saleCount).toBe(0);
  });

  // ------------------------------------------------------------------ sales tab

  for (const period of ['today', 'week', 'month', 'thisMonth'] as Period[]) {
    test(`reports › sales (${period}): every card, the totals strip and payment methods`, async () => {
      await openReports();
      await pill(`reports.periods.${period}`).click();
      await expectSalesKpis(periodRange(period, ds.now));
    });
  }

  test('reports › sales: today at store B counts the return it took for a store-A sale', async () => {
    await openReports();
    await pill('reports.periods.today').click();
    await storeSelect().selectOption({ label: 'Store B' });
    const range = periodRange('today', ds.now, ds.stores.b.id);
    expect(oracle.returned(range)).toHaveLength(1);
    await expectSalesKpis(range);
  });

  test('reports › sales: a 90-day custom range — 90 bars, thinned labels, 30 categories over two pages, both selling stores', async () => {
    await openReports();
    await customRange(localDate(ds.now - 89 * DAY), localDate(ds.now));
    const range = lastDaysRange(90, ds.now);
    await expectSalesKpis(range);

    const days = oracle.trend(range);
    await expect.poll(() => barsOf(page.getByTestId('report-trend'))).toEqual(days.map(d => d.netCents > 0));
    const labels = await page.getByTestId('report-trend').locator('.chart-label').evaluateAll(ls => ls.filter(l => l.textContent!.trim()).length);
    expect(labels).toBeLessThanOrEqual(MAX_TREND_LABELS);
    expect(labels).toBeGreaterThan(1);

    const categories = oracle.categories(range);
    expect(categories).toHaveLength(30);
    const card = page.getByTestId('category-sales');
    const rows = card.getByTestId('category-row');
    await expect(card.getByTestId('pager-text')).toHaveText(en('reports.pageOf', { page: 1, pages: 2, total: 30 }));
    await expect(rows).toHaveCount(PAGE);
    for (let i = 0; i < PAGE; i++) {
      await expect(rows.nth(i).locator('.cat-name')).toHaveText(categories[i].category);
      await expectMoney(rows.nth(i).locator('.cat-amount'), categories[i].netCents);
    }
    await card.getByRole('button', { name: en('sales.history.next') }).click();
    await expect(rows).toHaveCount(5);
    await expect(rows.nth(4).locator('.cat-name')).toHaveText(categories[29].category);
    await expectMoney(rows.nth(4).locator('.cat-amount'), categories[29].netCents);

    const stores = oracle.stores(range);
    const storeRows = page.getByTestId('store-sales').locator('tbody tr');
    await expect(storeRows).toHaveCount(stores.length);
    expect(stores.map(s => storeName[s.storeId]).sort()).toEqual(['Store A', 'Store B']);
    for (const [i, s] of stores.entries()) {
      const cells = storeRows.nth(i).locator('td');
      await expect(cells.nth(0)).toHaveText(storeName[s.storeId]);
      await expectCount(cells.nth(1), s.count);
      await expectMoney(cells.nth(2), s.gross);
      await expectMoney(cells.nth(3), s.refundNetCents);
      await expectMoney(cells.nth(4), s.netCents);
    }
  });

  test('reports: a reversed or over-long range is refused in the browser and never reaches the server', async () => {
    await openReports();
    await pill('reports.periods.week').click();
    await expect(page.getByTestId('report-sale-count')).toBeVisible();

    // Custom starts as "today – today" (valid, so it loads). Move the end before the start…
    await pill('reports.periods.custom').click();
    const from = page.getByLabel(en('reports.from'), { exact: true });
    const to = page.getByLabel(en('reports.to'), { exact: true });
    const set = async (input: Locator, day: string) => { await input.fill(day); await input.dispatchEvent('change'); };
    await set(to, localDate(ds.now - 3 * DAY));
    await expect(page.locator('.report-message')).toHaveText(en('reports.invalidRange'));

    // …and from here on every state is invalid: nothing may reach the server.
    let reportRequests = 0;
    const count = (url: string) => { if (url.includes('/api/report/')) reportRequests++; };
    page.on('request', r => count(r.url()));
    try {
      await set(to, localDate(ds.now - 10 * DAY));
      await expect(page.locator('.report-message')).toHaveText(en('reports.invalidRange'));
      await set(from, localDate(ds.now - (MAX_RANGE_DAYS + 30) * DAY));
      await expect(page.locator('.report-message')).toHaveText(en('reports.rangeTooLong', { maxDays: MAX_RANGE_DAYS }));
      await set(to, localDate(ds.now));
      await expect(page.locator('.report-message')).toHaveText(en('reports.rangeTooLong', { maxDays: MAX_RANGE_DAYS }));
      for (const tab of ['products', 'sales'] as const) {
        await page.getByRole('tab', { name: en(`reports.tabs.${tab}`) }).click();
        await expect(page.locator('.report-message')).toBeVisible();
      }
      await expect(page.getByTestId('report-sale-count')).toHaveCount(0);
      await page.waitForTimeout(500);
      expect(reportRequests).toBe(0);
    } finally {
      page.removeAllListeners('request');
    }

    // The longest allowed range still works.
    await customRange(localDate(ds.now - (MAX_RANGE_DAYS - 1) * DAY), localDate(ds.now));
    await expect(page.locator('.report-message')).toHaveCount(0);
    await expectCount(page.getByTestId('report-sale-count'), oracle.totals(lastDaysRange(MAX_RANGE_DAYS, ds.now)).saleCount);
  });

  // ------------------------------------------------------------------ products tab

  test('reports › products: every item sold in 90 days, over three pages, in each sort order', async () => {
    await openReports('products');
    await customRange(localDate(ds.now - 89 * DAY), localDate(ds.now));
    const range = lastDaysRange(90, ds.now);
    const card = page.getByTestId('product-performance');
    const rows = card.locator('tbody tr');

    for (const sort of SORTS) {
      const expected = oracle.products(range, sort);
      expect(expected.length).toBe(62);   // 60 selling + 2 slow items; never-sold ones stay out
      await card.getByRole('combobox').selectOption(sort);
      await expect(card.getByTestId('pager-text')).toHaveText(en('reports.pageOf', { page: 1, pages: 3, total: expected.length }));
      await expect.poll(() => rows.evaluateAll(rs => rs.map(r => r.getAttribute('data-sku'))), { message: `order by ${sort}` })
        .toEqual(expected.slice(0, PAGE).map(r => r.item.sku));
      const first = rows.first().locator('td');
      await expectCount(first.nth(2), expected[0].qty);
      await expectMoney(first.nth(3), expected[0].netCents);
      await expectMoney(first.nth(4), expected[0].costCents);
      await expectMoney(first.nth(5), expected[0].profitCents);
      await expectPercent(first.nth(6), expected[0].marginPercent!, 1);
    }

    // Walk to the last page and back.
    const next = card.getByRole('button', { name: en('sales.history.next') });
    await next.click();
    await expect(card.getByTestId('pager-text')).toHaveText(en('reports.pageOf', { page: 2, pages: 3, total: 62 }));
    await next.click();
    await expect(rows).toHaveCount(62 - 2 * PAGE);
    await expect(next).toBeDisabled();
    await card.getByRole('button', { name: en('sales.history.previous') }).click();
    await expect(rows).toHaveCount(PAGE);
    await expect(card.locator('.estimate-mark')).toHaveCount(0);    // every line here carries its own cost
  });

  test('reports › products: today nets the returned units and leaves the voided sales out', async () => {
    await openReports('products');
    await pill('reports.periods.today').click();
    const expected = oracle.products(periodRange('today', ds.now), 'netSales');
    const rows = page.getByTestId('product-performance').locator('tbody tr');
    await expect.poll(() => rows.evaluateAll(rs => rs.map(r => r.getAttribute('data-sku'))))
      .toEqual(expected.slice(0, PAGE).map(r => r.item.sku));
    // The 4-unit line returned 2 + 2 is netted to nothing for that sale.
    const returnedLine = ds.returns[1].lines[0].line;
    const row = expected.find(r => r.item === returnedLine.item)!;
    const cells = await pageTo(page.getByTestId('product-performance'), expected.map(r => r.item.sku), returnedLine.item.sku);
    await expectCount(cells.nth(2), row.qty);
    await expectMoney(cells.nth(3), row.netCents);
  });

  test('a cost raised after selling keeps past margins but revalues the stock', async () => {
    const item = ds.recosted[0];
    await openReports('products');
    await customRange(localDate(ds.now - 89 * DAY), localDate(ds.now));
    const sold = oracle.products(lastDaysRange(90, ds.now), 'netSales').find(r => r.item === item)!;
    // Cost of what sold is at the old price, though the item now costs 50% more.
    expect(sold.costCents).toBe(sold.qty * item.costCents);
    const cells = await pageTo(page.getByTestId('product-performance'),
      oracle.products(lastDaysRange(90, ds.now), 'netSales').map(r => r.item.sku), item.sku);
    await expectMoney(cells.nth(4), sold.costCents);
    await expectMoney(cells.nth(5), sold.profitCents);

    await page.getByRole('tab', { name: en('reports.tabs.inventory') }).click();
    await storeSelect().selectOption({ label: 'Store A' });
    const row = oracle.valuation(ds.stores.a.id).find(r => r.item === item)!;
    const stock = await pageTo(page.getByTestId('stock-valuation'), oracle.valuation(ds.stores.a.id).map(r => r.item.sku), item.sku);
    await expectCount(stock.nth(2), row.onHand);
    // The new delivery is averaged with what was on hand, so the cost moved, but by less than 50%.
    expect(item.currentCostCents).toBeGreaterThan(item.costCents);
    expect(item.currentCostCents).toBeLessThan(Math.round(item.costCents * 1.5));
    await expect.poll(() => numberIn(stock.nth(3)), { message: 'unit cost' }).toBeCloseTo(item.currentCostCents / 100, 4);
    await expectMoney(stock.nth(4), row.costCents);
  });

  // ------------------------------------------------------------------ stock tab

  test('reports › stock: totals and the valuation table for all stores and each store', async () => {
    await openReports('inventory');
    for (const store of [undefined, ds.stores.a, ds.stores.b, ds.stores.c]) {
      await storeSelect().selectOption(store ? { label: store.name } : { index: 0 });
      const totals = oracle.valuationTotals(store?.id);
      await expectMoney(page.getByTestId('stock-cost-value'), totals.costCents);
      await expectMoney(page.getByTestId('stock-retail-value'), totals.retailCents);
      await expectCount(page.getByTestId('stock-units'), totals.units);
      await expectCount(page.getByTestId('stock-items'), totals.itemCount);

      const rows = oracle.valuation(store?.id);
      const card = page.getByTestId('stock-valuation');
      await expect.poll(() => card.locator('tbody tr').evaluateAll(rs => rs.map(r => r.getAttribute('data-sku'))))
        .toEqual(rows.slice(0, PAGE).map(r => r.item.sku));
      if (rows.length > PAGE) {
        await expect(card.getByTestId('pager-text'))
          .toHaveText(en('reports.pageOf', { page: 1, pages: Math.ceil(rows.length / PAGE), total: rows.length }));
      }
      const first = card.locator('tbody tr').first().locator('td');
      await expectCount(first.nth(2), rows[0].onHand);
      await expectMoney(first.nth(4), rows[0].costCents);
      await expectMoney(first.nth(5), rows[0].retailCents);
    }
  });

  test('reports › stock: slow movers for 30, 60, 90 and 180 days', async () => {
    await openReports('inventory');
    const card = page.getByTestId('slow-movers');
    for (const days of [30, 60, 90, 180]) {
      await card.getByRole('combobox').selectOption({ label: en('reports.stock.days', { count: days }) });
      const expected = oracle.slowMovers(days);
      await expect.poll(() => card.locator('tbody tr').evaluateAll(rs => rs.map(r => r.getAttribute('data-sku'))),
        { message: `slow movers, ${days} days` }).toEqual(expected.slice(0, PAGE).map(r => r.item.sku));
      const skus = expected.map(r => r.item.sku);
      // Never sold: always slow. Last sold 45 days ago: slow for 30 days, not for 60 or more.
      for (const never of ds.items.filter(i => i.kind === 'never')) expect(skus).toContain(never.sku);
      for (const slow of ds.items.filter(i => i.kind === 'slow')) {
        if (days < 45) expect(skus).toContain(slow.sku); else expect(skus).not.toContain(slow.sku);
      }
    }
    const neverRow = card.locator('tr[data-sku="NEVER-01"]');
    await card.getByRole('combobox').selectOption({ label: en('reports.stock.days', { count: 180 }) });
    await expect(neverRow.locator('td').nth(4)).toHaveText(en('reports.stock.neverSold'));
  });

  // ------------------------------------------------------------------ export

  test('export › Excel: the products tab, every row in the current sort, real numbers', async () => {
    await openReports('products');
    await customRange(localDate(ds.now - 89 * DAY), localDate(ds.now));
    const card = page.getByTestId('product-performance');
    await card.getByRole('combobox').selectOption('quantity');
    const expected = oracle.products(lastDaysRange(90, ds.now), 'quantity');
    await expect.poll(() => card.locator('tbody tr').first().getAttribute('data-sku')).toBe(expected[0].item.sku);

    const { workbook, fileName } = await exportExcel(page);
    expect(fileName).toBe(`report-products-${localDate(ds.now - 89 * DAY)}_${localDate(ds.now)}.xlsx`);
    expect(workbook.worksheets.map(w => w.name)).toEqual([en('reports.export.sheets.products')]);
    const sheet = workbook.worksheets[0];
    expect(metaValue(sheet, en('reports.export.store'))).toBe(en('sales.history.allStores'));
    expect(metaValue(sheet, en('reports.sortBy'))).toBe(en('reports.sort.quantity'));
    expect(metaValue(sheet, en('reports.export.organization'))).toBe(ds.session.user.tenantName);

    const rows = dataRows(sheet, en('inventory.columns.product'));
    expect(rows).toHaveLength(expected.length);   // all 62, not one page
    expect(rows.map(r => r[1])).toEqual(expected.map(e => e.item.sku));
    for (const [i, e] of expected.entries()) {
      expect(rows[i][0]).toBe(e.item.name);
      expect(rows[i][2]).toBe(e.qty);
      expect(rows[i][3] as number).toBeCloseTo(e.netCents / 100, 2);
      expect(rows[i][4] as number).toBeCloseTo(e.costCents / 100, 2);
      expect(rows[i][5] as number).toBeCloseTo(e.profitCents / 100, 2);
      expect(rows[i][6] as number).toBeCloseTo(e.marginPercent! / 100, 3);
    }
    expect(sheet.cell(sheet.frozenRows + 1, 4).numFmt).toContain('USD');
    expect(sheet).toMatchObject({ state: 'frozen', rightToLeft: false });
  });

  test('export › Excel: sales this month — summary, every day, every category, payments, stores', async () => {
    await openReports();
    await pill('reports.periods.thisMonth').click();
    await expect(page.getByTestId('report-sale-count')).toBeVisible();
    const range = periodRange('thisMonth', ds.now);
    const { workbook } = await exportExcel(page);
    expect(workbook.worksheets.map(w => w.name)).toEqual(
      ['summary', 'trend', 'categories', 'payments', 'stores'].map(k => en(`reports.export.sheets.${k}`)));

    const t = oracle.totals(range);
    const p = oracle.totals(previous(range));
    const summary = dataRows(workbook.worksheets[0], en('reports.export.columns.figure'));
    const line = (key: string) => summary.find(r => r[0] === en(key))!;
    expect(line('reports.kpi.netSales')[1] as number).toBeCloseTo(t.netCents / 100, 2);
    expect(line('reports.kpi.netSales')[2] as number).toBeCloseTo(p.netCents / 100, 2);
    expect(line('reports.kpi.orders')[1]).toBe(t.saleCount);
    expect(line('reports.stats.tax')[1] as number).toBeCloseTo(t.taxCents / 100, 2);
    expect(line('reports.kpi.refunds')[1] as number).toBeCloseTo(t.refundTotalCents / 100, 2);
    expect(line('reports.stats.costOfGoods')[1] as number).toBeCloseTo(t.costCents / 100, 2);

    const days = oracle.trend(range);
    const trend = dataRows(workbook.worksheets[1], en('reports.export.columns.date'));
    expect(trend).toHaveLength(days.length);
    expect(trend.map(r => (r[0] as Date).toISOString().slice(0, 10))).toEqual(days.map(d => d.date));
    expect(trend.map(r => r[1])).toEqual(days.map(d => d.count));

    const categories = dataRows(workbook.worksheets[2], en('reports.export.columns.category'));
    expect(categories.map(r => r[0])).toEqual(oracle.categories(range).map(c => c.category));

    const mix = oracle.paymentMix(range);
    const payments = dataRows(workbook.worksheets[3], en('sales.paymentMethod'));
    expect(payments.map(r => r[0])).toEqual(METHODS.map(m => en(`sales.payment.${m}`)));
    for (const [i, m] of METHODS.entries()) expect(payments[i][3] as number).toBeCloseTo(mix[m].net / 100, 2);

    const stores = dataRows(workbook.worksheets[4], en('pos.store'));
    expect(stores.map(r => r[0])).toEqual(oracle.stores(range).map(s => storeName[s.storeId]));
  });

  test('export › Excel: stock at store A with 60-day slow movers', async () => {
    await openReports('inventory');
    await storeSelect().selectOption({ label: 'Store A' });
    await page.getByTestId('slow-movers').getByRole('combobox').selectOption({ label: en('reports.stock.days', { count: 60 }) });
    await expectCount(page.getByTestId('stock-units'), oracle.valuationTotals(ds.stores.a.id).units);

    const { workbook, fileName } = await exportExcel(page);
    expect(fileName).toMatch(/^report-stock-\d{4}-\d{2}-\d{2}\.xlsx$/);
    expect(workbook.worksheets[2].name).toBe(en('reports.export.sheets.slowMovers', { days: 60 }));
    expect(metaValue(workbook.worksheets[0], en('reports.export.store'))).toBe('Store A');

    const totals = oracle.valuationTotals(ds.stores.a.id);
    const totalRows = dataRows(workbook.worksheets[0], en('reports.export.columns.figure'));
    expect(totalRows.find(r => r[0] === en('reports.stock.units'))![1]).toBe(totals.units);
    expect(totalRows.find(r => r[0] === en('reports.stock.costValue'))![1] as number).toBeCloseTo(totals.costCents / 100, 2);

    const valuation = dataRows(workbook.worksheets[1], en('inventory.columns.product'));
    expect(valuation.map(r => r[1])).toEqual(oracle.valuation(ds.stores.a.id).map(v => v.item.sku));

    const slow = oracle.slowMovers(60, ds.stores.a.id);
    const slowRows = dataRows(workbook.worksheets[2], en('inventory.columns.product'));
    expect(slowRows.map(r => r[1])).toEqual(slow.map(s => s.item.sku));
    const never = slowRows.find(r => r[1] === 'NEVER-01')!;
    expect(never[4]).toBe(en('reports.stock.neverSold'));
  });

  test('profit: gross profit of the heavy data minus expenses, on screen and in the Excel export', async () => {
    // Two business-wide expenses and one for store A inside the last 30 days, one before it.
    const api = await apiContext(ds.session.token);
    const add = async (daysAgo: number, amount: number, category: string, storeId?: string) =>
      expect((await api.post('expenses', { data: { date: localDate(ds.now - daysAgo * DAY), amount, category, storeId } })).ok()).toBe(true);
    await add(2, 1200, 'Rent');
    await add(10, 800.5, 'Salaries');
    await add(5, 300, 'Rent', ds.stores.a.id);
    await add(45, 999, 'Old');
    await api.dispose();

    const range = periodRange('month', ds.now);
    const gross = oracle.totals(range).profitCents;
    await openReports();
    await page.getByRole('tab', { name: en('reports.tabs.profit') }).click();
    await pill('reports.periods.month').click();
    await expectMoney(page.getByTestId('profit-gross'), gross);
    await expectMoney(page.getByTestId('profit-expenses'), 230050);
    await expectMoney(page.getByTestId('profit-net'), gross - 230050);
    const lines = page.getByTestId('profit-statement').locator('.pl-expense');
    await expect(lines).toHaveCount(2);
    await expect(lines.first()).toHaveAttribute('data-category', 'Rent');            // 1,500 > 800.50
    await expectMoney(lines.first().locator('td').nth(1), 150000);

    await storeSelect().selectOption({ label: 'Store A' });
    await expect(page.getByText(en('reports.profit.storeExpensesOnly'))).toBeVisible();
    await expectMoney(page.getByTestId('profit-expenses'), 30000);
    await expectMoney(page.getByTestId('profit-net'), oracle.totals(periodRange('month', ds.now, ds.stores.a.id)).profitCents - 30000);
    await storeSelect().selectOption({ index: 0 });
    await expectMoney(page.getByTestId('profit-expenses'), 230050);

    const { workbook, fileName } = await exportExcel(page);
    expect(fileName).toBe(`report-profit-${localDate(range.from)}_${localDate(range.to - DAY)}.xlsx`);
    const rows = dataRows(workbook.worksheets[0], en('reports.export.columns.figure'));
    const value = (label: string) => rows.find(r => r[0] === label)![1] as number;
    expect(value(en('reports.profit.lines.grossProfit'))).toBeCloseTo(gross / 100, 2);
    expect(value('Rent')).toBeCloseTo(1500, 2);
    expect(value(en('reports.profit.lines.expenses'))).toBeCloseTo(2300.5, 2);
    expect(value(en('reports.profit.lines.netProfit'))).toBeCloseTo((gross - 230050) / 100, 2);
  });

  test('export › PDF: a printable copy with every row, in the user\'s language', async () => {
    await openReports('products');
    await customRange(localDate(ds.now - 89 * DAY), localDate(ds.now));
    const expected = oracle.products(lastDaysRange(90, ds.now), 'netSales');
    await expect.poll(() => page.getByTestId('product-performance').locator('tbody tr').first().getAttribute('data-sku'))
      .toBe(expected[0].item.sku);
    // The export prints from its own iframe; a real print() would block headless Chrome, so stub it
    // on the frame as it is attached and keep what it would have printed (same as the receipt tests).
    await page.evaluate(() => {
      const append = Node.prototype.appendChild;
      Node.prototype.appendChild = function <T extends Node>(this: Node, child: T): T {
        const result = append.call(this, child) as T;
        if (child instanceof HTMLIFrameElement && child.classList.contains('report-print-frame') && child.contentWindow) {
          const frame = child;
          child.contentWindow.print = () => {
            (window as unknown as { __printed: string }).__printed = frame.contentDocument!.documentElement.outerHTML;
          };
        }
        return result;
      };
    });
    await page.locator('.export-toggle').click();
    await page.getByRole('menuitem', { name: en('reports.export.pdf') }).click();
    const html = await page.waitForFunction(() => (window as unknown as { __printed?: string }).__printed).then(h => h.jsonValue() as Promise<string>);
    expect(html).toContain('lang="en" dir="ltr"');
    expect(html).toContain(en('reports.export.sheets.products'));
    expect(html.match(/<tbody>[\s\S]*<\/tbody>/)![0].match(/<tr>/g)).toHaveLength(expected.length);
    expect(html).toContain(`>${expected[0].item.name}<`);
  });

  // ------------------------------------------------------------------ speed, Arabic, isolation

  test(`speed: with ${HISTORY_SALES}+ sales every report answers within ${SPEED_BUDGET_MS} ms over a full year`, async () => {
    const api = await apiContext(ds.session.token);
    const to = new Date(ds.now).toISOString();
    const from = new Date(ds.now - (MAX_RANGE_DAYS - 1) * DAY).toISOString();
    const q = `from=${encodeURIComponent(from)}&to=${encodeURIComponent(to)}`;
    const urls = [
      `report/summary?${q}`, `report/sales-trend?${q}&timeZone=${encodeURIComponent(TIME_ZONE)}`,
      `report/categories?${q}`, `report/stores?${q}`,
      ...SORTS.map(s => `report/products?${q}&sort=${s}`),
      'report/inventory-valuation', 'report/inventory-valuation/totals', 'report/slow-movers?days=30',
    ];
    const timings: Record<string, number> = {};
    for (const url of urls) {
      await api.get(url);   // warm up (first query plan)
      const started = Date.now();
      const response = await api.get(url);
      timings[url.split('?')[0] + (url.includes('sort=') ? `:${url.split('sort=')[1]}` : '')] = Date.now() - started;
      expect(response.ok(), url).toBe(true);
    }
    console.log('report timings (ms):', JSON.stringify(timings));
    for (const [url, ms] of Object.entries(timings)) expect(ms, url).toBeLessThan(SPEED_BUDGET_MS);

    const summary = (await (await api.get(`report/summary?${q}`)).json()).data;
    expect(summary.current.saleCount).toBe(oracle.totals(lastDaysRange(MAX_RANGE_DAYS, ds.now)).saleCount);
    await api.dispose();
  });

  test('Arabic, right to left, with the same heavy data: sales and products tabs fully translated', async () => {
    const api = await apiContext(ds.session.token);
    expect((await api.put('auth/me/preferences', { data: { preferredLanguage: 'ar' } })).ok()).toBe(true);
    await api.dispose();

    const context = await browser.newContext({ timezoneId: TIME_ZONE, viewport: { width: 1440, height: 900 }, ignoreHTTPSErrors: true });
    const arPage = await context.newPage();
    const problems = watchConsole(arPage);
    await signInWithStorage(arPage, { ...ds.session, user: { ...ds.session.user, preferredLanguage: 'ar' as Lang } });
    const ar = (key: string, params?: Record<string, string | number>) => tr('ar', key, params);
    const data = [...ds.items.flatMap(i => [i.name, i.sku, i.category]), 'Store A', 'Store B', 'Store C', 'VAT', ds.session.user.tenantName, ds.session.user.username];

    await arPage.goto('/reports');
    await expect(arPage.locator('html')).toHaveAttribute('dir', 'rtl');
    await arPage.getByRole('button', { name: ar('reports.periods.month'), exact: true }).click();
    const range = periodRange('month', ds.now);
    await expectMoney(arPage.getByTestId('report-net-sales'), oracle.totals(range).netCents);
    await expectCount(arPage.getByTestId('stat-items-sold'), oracle.totals(range).itemsSold);
    await expect(arPage.getByTestId('category-sales').getByTestId('pager-text'))
      .toHaveText(ar('reports.pageOf', { page: 1, pages: Math.ceil(oracle.categories(range).length / PAGE), total: oracle.categories(range).length }));
    expect(await findUntranslated(arPage, 'ar', { data })).toEqual([]);

    await arPage.getByRole('tab', { name: ar('reports.tabs.products') }).click();
    await expect(arPage.getByTestId('product-performance').locator('tbody tr')).toHaveCount(PAGE);
    expect(await findUntranslated(arPage, 'ar', { data })).toEqual([]);
    await arPage.getByRole('tab', { name: ar('reports.tabs.inventory') }).click();
    await expectCount(arPage.getByTestId('stock-units'), oracle.valuationTotals().units);
    expect(await findUntranslated(arPage, 'ar', { data })).toEqual([]);

    // The Excel export follows the user's language: Arabic sheet names and headers, right to left.
    await arPage.getByRole('tab', { name: ar('reports.tabs.products') }).click();
    await arPage.locator('.export-toggle').click();
    expect(await findUntranslated(arPage, 'ar', { data })).toEqual([]);
    await arPage.keyboard.press('Escape');
    await expect(arPage.getByRole('menuitem')).toHaveCount(0);
    const { workbook } = await exportExcel(arPage, 'ar');
    const sheet = workbook.worksheets[0];
    expect(sheet.name).toBe(ar('reports.export.sheets.products'));
    expect(sheet.rightToLeft).toBe(true);
    expect(dataRows(sheet, ar('inventory.columns.product')).length).toBe(oracle.products(range, 'netSales').length);
    expect(problems).toEqual([]);
    await context.close();
  });

  test('another tenant sees none of it', async () => {
    const other = await registerTenant({ lang: 'en' });
    const context = await browser.newContext({ timezoneId: TIME_ZONE, ignoreHTTPSErrors: true });
    const otherPage = await context.newPage();
    await signInWithStorage(otherPage, other);
    await otherPage.goto('/dashboard');
    await otherPage.getByRole('button', { name: en('reports.periods.month'), exact: true }).click();
    await expectCount(otherPage.getByTestId('kpi-sale-count'), 0);
    await expectMoney(otherPage.getByTestId('kpi-net-sales'), 0);
    await expect(otherPage.getByTestId('top-product')).toHaveCount(0);
    await otherPage.goto('/reports');
    await otherPage.getByRole('tab', { name: en('reports.tabs.inventory') }).click();
    await expectCount(otherPage.getByTestId('stock-units'), 0);
    await context.close();
  });
});
