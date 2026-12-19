import { expect, test } from '@playwright/test';
import writeXlsxFile from 'write-excel-file/universal-single-thread';
import { meta } from 'write-excel-file/features';
import { MetaFeature, XlsxWriter, buildSheets, excelValue, workbookProperties, writeWorkbook } from '../src/app/features/reports/export/excel-export';
import { buildPrintHtml, PrintFormatter } from '../src/app/features/reports/export/pdf-export';
import {
  ExportContext, buildCashiersExport, buildProductsExport, buildProfitExport, buildSalesExport, buildStockExport, buildSuppliersExport, sheetName,
} from '../src/app/features/reports/export/report-export.builder';
import { CashierFigures, PeriodTotals, SalesSummary } from '../src/app/core/models/report.models';
import { readXlsx } from './support/read-xlsx';

/**
 * Unit tests for the report export builders and writers — plain TypeScript, run by the Playwright
 * runner in Node (no browser). The translate function echoes keys, so the tests see which
 * translation each label uses.
 */

const writeXlsx = writeXlsxFile as unknown as XlsxWriter;
const t = (key: string, params?: Record<string, unknown>) => (params ? `${key}${JSON.stringify(params)}` : key);
const ctx = (dir: 'ltr' | 'rtl' = 'ltr'): ExportContext => ({
  t, lang: dir === 'rtl' ? 'ar' : 'en', dir, currency: 'EGP', organization: 'متجر <النخبة>', store: 'Store A', createdAt: 'now',
});
const period = { label: '1 Nov 2026 – 21 Nov 2026', firstDay: '2026-11-01', lastDay: '2026-11-21' };

const totals = (n: number): PeriodTotals => ({
  saleCount: n, itemsSold: 3 * n, itemsReturned: 1, grossSales: 100 * n, discounts: 5 * n, taxCollected: 14 * n, returnCount: 1,
  refundTotal: 11.4, refundNet: 10, netSales: 100 * n - 10, averageSale: 100, costOfGoods: 40 * n,
  grossProfit: 60 * n - 10, marginPercent: n ? 59.6 : null,
});
const summary: SalesSummary = {
  from: '', to: '', current: totals(5), previous: totals(0), hasEstimatedCost: true,
  paymentMix: [
    { method: 'cash', received: 300, refunded: 11.4, net: 288.6 },
    { method: 'card', received: 270, refunded: 0, net: 270 },
    { method: 'wallet', received: 0, refunded: 0, net: 0 },
  ],
};
const fmt: PrintFormatter = {
  money: v => `$${v.toFixed(2)}`, unitMoney: v => `$${v}`, count: v => String(v), percent: v => `${v}%`,
  date: d => d.toISOString().slice(0, 10), dateTime: v => `at ${v}`,
};

test.describe('report export builders', () => {
  test('sheet names: forbidden characters, 31-character limit, unique', () => {
    const used = new Set<string>();
    expect(sheetName('Sales: by [store] / day?', used)).toBe('Sales by store day');
    const long = 'A'.repeat(40);
    expect(sheetName(long, used)).toHaveLength(31);
    expect(sheetName(long, used)).toBe(`${'A'.repeat(27)} (2)`);
    expect(sheetName('   ', used)).toBe('Sheet');
    expect(sheetName('الأصناف بطيئة الحركة (30 يومًا)', used)).toBe('الأصناف بطيئة الحركة (30 يومًا)');
  });

  test('sales: five sections, translated labels, typed numbers, estimate note', () => {
    const doc = buildSalesExport(ctx(), period, {
      summary,
      trend: [{ date: '2026-11-01', saleCount: 2, netSales: 50 }],
      categories: [{ categoryId: 'c', category: 'ملابس', quantity: 4, netSales: 90, grossProfit: 30 }],
      stores: [],
    });
    expect(doc.fileName).toBe('report-sales-2026-11-01_2026-11-21');
    expect(doc.title).toBe('reports.title — reports.tabs.sales');
    expect(doc.sections.map(s => s.title)).toEqual([
      'reports.export.sheets.summary', 'reports.export.sheets.trend', 'reports.export.sheets.categories',
      'reports.export.sheets.payments', 'reports.export.sheets.stores',
    ]);
    const summaryRows = doc.sections[0].rows;
    expect(summaryRows[0]).toEqual(['reports.kpi.netSales', { value: 490, kind: 'money' }, { value: -10, kind: 'money' }]);
    expect(summaryRows.at(-1)).toEqual(['sales.margin', { value: 59.6, kind: 'percent' }, { value: null, kind: 'percent' }]);
    expect(doc.sections[3].rows[0]).toEqual(['sales.payment.cash', 300, 11.4, 288.6]);
    expect(doc.sections[2].rows[0][0]).toBe('ملابس');                 // data stays as typed
    expect(doc.notes).toEqual(['reports.export.taxNote', 'reports.estimatedCostNote']);
    expect(doc.meta.map(m => m.label)).toEqual([
      'reports.export.organization', 'reports.export.period', 'reports.export.store', 'reports.export.createdAt',
    ]);
  });

  test('products: sort in the header, null margin stays empty, estimate flag', () => {
    const doc = buildProductsExport(ctx(), period, 'margin', [
      { variantId: 'v', productName: 'Tee', sku: 'T-1', quantity: 0, netSales: 0, cost: 0, grossProfit: 0, marginPercent: null, costEstimated: true },
    ]);
    expect(doc.meta.find(m => m.label === 'reports.sortBy')?.value).toBe('reports.sort.margin');
    expect(doc.sections[0].rows[0]).toEqual(['Tee', 'T-1', 0, 0, 0, 0, null, 'reports.export.estimated']);
    expect(doc.notes).toContain('reports.estimatedCostNote');
  });

  test('stock: no period, never-sold is a translated label, slow-mover days in the title', () => {
    const doc = buildStockExport(ctx(), {
      totals: { itemCount: 1, units: 5, costValue: 50, retailValue: 80 },
      valuation: [],
      slowMovers: [{ variantId: 'v', productName: 'Old', sku: 'O', onHand: 5, costValue: 50, lastSoldAt: null }],
      slowMoverDays: 60, today: '2026-11-21',
    });
    expect(doc.fileName).toBe('report-stock-2026-11-21');
    expect(doc.meta.some(m => m.label === 'reports.export.period')).toBe(false);
    expect(doc.sections[2].title).toBe('reports.export.sheets.slowMovers{"days":60}');
    expect(doc.sections[2].rows[0][4]).toEqual({ value: 'reports.stock.neverSold', kind: 'label' });
  });

  test('profit: the P&L as rows, expense categories of either period, notes for store-only and estimates', () => {
    const totals = (expenses: { category: string; amount: number }[], gross: number) => ({
      discounts: 0, netSales: 1000, costOfGoods: 1000 - gross, grossProfit: gross, grossMarginPercent: gross / 10,
      expenses: expenses.reduce((s, e) => s + e.amount, 0), expensesByCategory: expenses,
      netProfit: gross - expenses.reduce((s, e) => s + e.amount, 0), netMarginPercent: null,
    });
    const doc = buildProfitExport(ctx(), period, {
      from: '', to: '', hasEstimatedCost: false, storeExpensesOnly: true,
      current: totals([{ category: 'إيجار', amount: 300 }], 600),
      previous: totals([{ category: 'Marketing', amount: 50 }], 400),
    });
    expect(doc.fileName).toBe('report-profit-2026-11-01_2026-11-21');
    const rows = doc.sections[0].rows;
    expect(rows.map(r => typeof r[0] === 'string' ? r[0] : (r[0] as { value: string }).value)).toEqual([
      'reports.profit.lines.netSales', 'reports.profit.lines.costOfGoods', 'reports.profit.lines.grossProfit',
      'reports.profit.lines.grossMargin', 'إيجار', 'Marketing', 'reports.profit.lines.expenses',
      'reports.profit.lines.netProfit', 'reports.profit.lines.netMargin',
    ]);
    expect(rows[4]).toEqual([{ value: 'إيجار', kind: 'data' }, { value: 300, kind: 'money' }, { value: 0, kind: 'money' }]);
    expect(rows[7]).toEqual(['reports.profit.lines.netProfit', { value: 300, kind: 'money' }, { value: 350, kind: 'money' }]);
    expect(rows[8][1]).toEqual({ value: null, kind: 'percent' });
    expect(doc.notes).toContain('reports.profit.storeExpensesOnly');
    expect(doc.notes).toContain('reports.profit.purchasesNote');
  });

  test('suppliers: four sheets, aging buckets and a total row, supplier names as data', () => {
    const aging = { notDelivered: 200, days0To30: 48, days31To60: 110, days61To90: 0, over90: 0, total: 358 };
    const doc = buildSuppliersExport(ctx('rtl'), period, {
      totals: { receivedValue: 258, paid: 100, owedNow: 358, suppliersWithDeliveries: 2, aging },
      rows: [{ supplierId: 's', supplier: 'شركة النيل', deliveries: 1, unitsReceived: 15, receivedValue: 210, paid: 100,
        owedNow: 110, averageDeliveryDays: 5, onTimePercent: null }],
      aging: [{ supplierId: 's', supplier: 'شركة النيل', owed: { ...aging, notDelivered: 0, days0To30: 0, total: 110 } }],
      costChanges: [{ variantId: 'v', productName: 'صابون', sku: 'A', supplier: 'Delta Co', receivedAt: '2026-11-20T10:00:00Z',
        previousCost: 10, newCost: 12, changePercent: 20 }],
    });
    expect(doc.fileName).toBe('report-suppliers-2026-11-01_2026-11-21');
    expect(doc.sections.map(s => s.title)).toEqual([
      'reports.export.sheets.summary', 'reports.export.sheets.suppliers', 'reports.export.sheets.aging', 'reports.export.sheets.costChanges',
    ]);
    expect(doc.sections[1].rows[0]).toEqual(['شركة النيل', 1, 15, 210, 100, 110, 5, null]);
    expect(doc.sections[2].rows).toEqual([
      ['شركة النيل', 0, 0, 110, 0, 0, 110],
      [{ value: 'common.total', kind: 'label' }, 200, 48, 110, 0, 0, 358],
    ]);
    expect(doc.sections[3].rows[0]).toEqual(['صابون', 'A', 'Delta Co', '2026-11-20T10:00:00Z', 10, 12, 20]);
    expect(doc.notes).toContain('reports.suppliers.owedIsNow');
  });

  test('excel values: percent as a fraction, dates without a time-zone shift', () => {
    expect(excelValue(34.5, 'percent')).toBeCloseTo(0.345, 6);
    expect(excelValue('2026-11-21', 'date')).toEqual(new Date(Date.UTC(2026, 10, 21)));
    const local = new Date('2026-11-21T08:30:00Z');
    expect(excelValue(local.toISOString(), 'dateTime')).toEqual(new Date(Date.UTC(
      local.getFullYear(), local.getMonth(), local.getDate(), local.getHours(), local.getMinutes())));
    expect(excelValue(null, 'money')).toBeNull();
    expect(excelValue('label', 'dateTime')).toBe('label');
  });

  test('workbook: a sheet per section, frozen header, RTL for Arabic, currency formats, empty sections say so', async () => {
    const doc = buildSalesExport(ctx('rtl'), period, { summary, trend: [], categories: [], stores: [] });
    expect(buildSheets(doc)).toHaveLength(5);

    // Read back from a real .xlsx file, as Excel would see it.
    const workbook = readXlsx(new Uint8Array(await writeWorkbook(doc, writeXlsx, meta as MetaFeature)));
    expect(workbook.worksheets).toHaveLength(5);
    const sheet = workbook.worksheets[0];
    expect(sheet).toMatchObject({ state: 'frozen', rightToLeft: true });
    const headerRow = sheet.frozenRows;
    expect(sheet.cell(headerRow, 1).value).toBe('reports.export.columns.figure');
    expect(sheet.autoFilter).toMatch(new RegExp(`^A${headerRow}:`));
    const netSales = sheet.cell(headerRow + 1, 2);
    expect(netSales.value).toBe(490);
    expect(netSales.numFmt).toBe('#,##0.00 "EGP"');
    expect(sheet.cell(headerRow + 14, 2).numFmt).toBe('0.0%');
    const empty = workbook.worksheets[1];
    expect(empty.cell(empty.frozenRows + 1, 1).value).toBe('reports.export.noData');
    expect(empty.autoFilter).toBeUndefined();
    expect(workbook.worksheets.map(w => w.name)).toEqual(buildSheets(doc).map(s => s.sheet));
    expect(workbook.properties).toMatchObject({ title: doc.title, creator: 'PMS', language: 'ar' });
  });

  test('workbook: dates keep their day, left-to-right for English', async () => {
    const doc = buildSalesExport(ctx(), period, {
      summary, categories: [], stores: [], trend: [{ date: '2026-11-21', saleCount: 2, netSales: 50 }],
    });
    const workbook = readXlsx(new Uint8Array(await writeWorkbook(doc, writeXlsx, meta as MetaFeature)));
    const trend = workbook.worksheets[1];
    expect(trend.rightToLeft).toBe(false);
    const day = trend.cell(trend.frozenRows + 1, 1);
    expect(day.value).toEqual(new Date(Date.UTC(2026, 10, 21)));
    expect(day.numFmt).toBe('yyyy-mm-dd');
  });

  test('workbook properties name the report, the app and the language', () => {
    const doc = buildSalesExport(ctx(), period, { summary, trend: [], categories: [], stores: [] });
    const created = new Date(Date.UTC(2026, 10, 21));
    expect(workbookProperties(doc, created)).toEqual({ title: doc.title, creator: 'PMS', language: 'en', created });
  });

  test('print view: language and direction, numbers formatted, user data escaped', () => {
    const doc = buildProductsExport(ctx('rtl'), period, 'netSales', [
      { variantId: 'v', productName: '<b>Tee</b>', sku: 'T-1', quantity: 3, netSales: 12.5, cost: 5, grossProfit: 7.5, marginPercent: 60, costEstimated: false },
    ]);
    const html = buildPrintHtml(doc, fmt);
    expect(html).toContain('<html lang="ar" dir="rtl">');
    expect(html).toContain('&lt;b&gt;Tee&lt;/b&gt;');
    expect(html).not.toContain('<b>Tee</b>');
    expect(html).toContain('متجر &lt;النخبة&gt;');
    expect(html).toContain('<td class="num">$12.50</td>');
    expect(html).toContain('<td class="num">60%</td>');
  });
});

test.describe('cashier report export', () => {
  const figures = (n: number): CashierFigures => ({
    saleCount: 3 * n, grossSales: 390 * n, discounts: 10 * n, manualDiscounts: 10 * n, averageSale: 130, returnCount: n,
    refundTotal: 100 * n, refundNet: 100 * n, netSales: 290 * n, cashReceived: 140 * n, cardReceived: 250 * n, walletReceived: 0,
    pointsReceived: 0, collected: 60 * n, collectionCount: n, cashRefunded: 100 * n, expectedCash: 40 * n, outstandingBalance: 0,
    partiallyPaidCount: 0, voidCount: n, voidTotal: 100 * n, needsReviewCount: 0,
  });

  test('a summary of every cashier, then one row per cashier with every figure', () => {
    const doc = buildCashiersExport(ctx('rtl'), period, {
      totals: { ...figures(1), cashierCount: 2 },
      rows: [{ ...figures(1), userId: 'u1', cashier: 'كريم حسن' }, { ...figures(0), userId: 'u2', cashier: 'Shop Owner' }],
    });
    expect(doc.fileName).toBe('report-cashiers-2026-11-01_2026-11-21');
    expect(doc.title).toBe('reports.title — reports.tabs.cashiers');
    expect(doc.sections.map(s => s.title)).toEqual(['reports.export.sheets.summary', 'reports.export.sheets.cashiers']);

    const [summarySheet, rowsSheet] = doc.sections;
    expect(summarySheet.rows[0]).toEqual(['reports.cashiers.export.cashierCount', { value: 2, kind: 'count' }]);
    const expected = summarySheet.rows.find(r => r[0] === 'reports.cashiers.figures.expectedCash');
    expect(expected?.[1]).toEqual({ value: 40, kind: 'money' });

    // Every figure has a column, in the same order as the summary.
    expect(rowsSheet.columns.length).toBe(summarySheet.rows.length);
    expect(rowsSheet.columns[0]).toMatchObject({ header: 'reports.cashiers.columns.cashier', kind: 'data' });
    expect(rowsSheet.rows.map(r => r[0])).toEqual(['كريم حسن', 'Shop Owner']);
    const expectedCol = rowsSheet.columns.findIndex(c => c.header === 'reports.cashiers.figures.expectedCash');
    expect(rowsSheet.rows[0][expectedCol]).toBe(40);
    expect(rowsSheet.columns[expectedCol].kind).toBe('money');
    expect(rowsSheet.columns.find(c => c.header === 'reports.cashiers.columns.sales')?.kind).toBe('count');
  });
});
