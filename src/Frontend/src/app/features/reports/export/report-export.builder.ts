import { EXPORT } from '../../../core/config/app-constants';
import {
  AGING_BUCKETS, CashierFigures, CashierReportRow, CashierReportTotals, CategorySales, CostChange, InventoryValuationRow, OwedAging, SupplierAgingRow, SupplierReportRow, SupplierReportTotals, InventoryValuationTotals, PeriodTotals, ProductPerformance, ProductSort,
  SalesSummary, SalesTrendPoint, SlowMover, StoreSales,
} from '../../../core/models/report.models';
import { ProfitReport, ProfitTotals } from '../../../core/models/expense.models';
import { ExportColumn, ExportDocument, ExportSection, TypedCell } from './report-export.model';

/**
 * Turns report data into an {@link ExportDocument} in the user's language. Pure functions: the
 * caller passes the translate function and the already-formatted header values, so this file has
 * no Angular dependency and is tested in Node.
 */

export type Translate = (key: string, params?: Record<string, unknown>) => string;

/** What every export's header needs, already in the user's language. */
export interface ExportContext {
  t: Translate;
  lang: string;
  dir: 'ltr' | 'rtl';
  currency: string;
  organization: string;
  /** "All stores" or the chosen store's name. */
  store: string;
  /** Formatted creation time. */
  createdAt: string;
  /** Zone the export's times are written in: the branch's, or the business's main zone. */
  timeZone?: string;
}

/** A sales period: formatted for people, ISO dates (`yyyy-MM-dd`, last day included) for the file name. */
export interface ExportPeriod {
  label: string;
  firstDay: string;
  lastDay: string;
}

const col = (header: string, kind: ExportColumn['kind'], width: number = EXPORT.columnWidth.number): ExportColumn => ({ header, kind, width });
const money = (value: number | null): TypedCell => ({ value, kind: 'money' });
const count = (value: number | null): TypedCell => ({ value, kind: 'count' });
const percent = (value: number | null): TypedCell => ({ value, kind: 'percent' });

function header(ctx: ExportContext, tabKey: string, fileName: string, period?: ExportPeriod): Pick<ExportDocument,
  'fileName' | 'title' | 'meta' | 'lang' | 'dir' | 'currency' | 'emptyText' | 'timeZone'> {
  const { t } = ctx;
  const meta = [
    { label: t('reports.export.organization'), value: ctx.organization },
    ...(period ? [{ label: t('reports.export.period'), value: period.label }] : []),
    { label: t('reports.export.store'), value: ctx.store },
    { label: t('reports.export.createdAt'), value: ctx.createdAt },
  ];
  return {
    fileName, meta,
    title: `${t('reports.title')} — ${t(`reports.tabs.${tabKey}`)}`,
    lang: ctx.lang, dir: ctx.dir, currency: ctx.currency, timeZone: ctx.timeZone,
    emptyText: t('reports.export.noData'),
  };
}

// ------------------------------------------------------------------ sales

export interface SalesExportData {
  summary: SalesSummary;
  trend: SalesTrendPoint[];
  categories: CategorySales[];
  stores: StoreSales[];
}

/** Summary rows: label, this period, previous period. */
function summaryRows(t: Translate, c: PeriodTotals, p: PeriodTotals) {
  const row = (key: string, cell: (x: PeriodTotals) => TypedCell) => [t(key), cell(c), cell(p)];
  return [
    row('reports.kpi.netSales', x => money(x.netSales)),
    row('reports.stats.grossSales', x => money(x.grossSales)),
    row('reports.stats.discounts', x => money(x.discounts)),
    row('reports.stats.refundNet', x => money(x.refundNet)),
    row('reports.stats.tax', x => money(x.taxCollected)),
    row('reports.kpi.orders', x => count(x.saleCount)),
    row('reports.stats.averageSale', x => money(x.averageSale)),
    row('reports.stats.itemsSold', x => count(x.itemsSold)),
    row('reports.stats.itemsReturned', x => count(x.itemsReturned)),
    row('reports.export.returnCount', x => count(x.returnCount)),
    row('reports.kpi.refunds', x => money(x.refundTotal)),
    row('reports.stats.costOfGoods', x => money(x.costOfGoods)),
    row('reports.kpi.grossProfit', x => money(x.grossProfit)),
    row('sales.margin', x => percent(x.marginPercent)),
  ];
}

export function buildSalesExport(ctx: ExportContext, period: ExportPeriod, data: SalesExportData): ExportDocument {
  const { t } = ctx;
  const { summary } = data;
  const sections: ExportSection[] = [
    {
      title: t('reports.export.sheets.summary'),
      columns: [
        col(t('reports.export.columns.figure'), 'label', EXPORT.columnWidth.label),
        col(t('reports.export.columns.current'), 'money'),
        col(t('reports.export.columns.previous'), 'money'),
      ],
      rows: summaryRows(t, summary.current, summary.previous),
    },
    {
      title: t('reports.export.sheets.trend'),
      columns: [
        col(t('reports.export.columns.date'), 'date', EXPORT.columnWidth.date),
        col(t('reports.kpi.orders'), 'count'),
        col(t('reports.columns.netSales'), 'money'),
      ],
      rows: data.trend.map(d => [d.date, d.saleCount, d.netSales]),
    },
    {
      title: t('reports.export.sheets.categories'),
      columns: [
        col(t('reports.export.columns.category'), 'data', EXPORT.columnWidth.name),
        col(t('reports.export.columns.quantity'), 'count'),
        col(t('reports.columns.netSales'), 'money'),
        col(t('reports.columns.profit'), 'money'),
      ],
      rows: data.categories.map(c => [c.category, c.quantity, c.netSales, c.grossProfit]),
    },
    {
      title: t('reports.export.sheets.payments'),
      columns: [
        col(t('sales.paymentMethod'), 'label', EXPORT.columnWidth.label),
        col(t('reports.columns.received'), 'money'),
        col(t('reports.columns.refunded'), 'money'),
        col(t('reports.columns.net'), 'money'),
      ],
      rows: summary.paymentMix.map(m => [t(`sales.payment.${m.method}`), m.received, m.refunded, m.net]),
    },
    {
      title: t('reports.export.sheets.stores'),
      columns: [
        col(t('pos.store'), 'data', EXPORT.columnWidth.name),
        col(t('reports.kpi.orders'), 'count'),
        col(t('reports.stats.grossSales'), 'money'),
        col(t('reports.stats.refundNet'), 'money'),
        col(t('reports.columns.netSales'), 'money'),
      ],
      rows: data.stores.map(s => [s.store, s.saleCount, s.grossSales, s.refundNet, s.netSales]),
    },
  ];
  const notes = [t('reports.export.taxNote')];
  if (summary.hasEstimatedCost) notes.push(t('reports.estimatedCostNote'));
  return {
    ...header(ctx, 'sales', `report-sales-${period.firstDay}_${period.lastDay}`, period),
    notes, sections,
  };
}

// ------------------------------------------------------------------ products

export function buildProductsExport(ctx: ExportContext, period: ExportPeriod, sort: ProductSort, rows: ProductPerformance[]): ExportDocument {
  const { t } = ctx;
  const doc = header(ctx, 'products', `report-products-${period.firstDay}_${period.lastDay}`, period);
  doc.meta.splice(doc.meta.length - 1, 0, { label: t('reports.sortBy'), value: t(`reports.sort.${sort}`) });
  const notes = [t('reports.export.taxNote')];
  if (rows.some(r => r.costEstimated)) notes.push(t('reports.estimatedCostNote'));
  return {
    ...doc, notes,
    sections: [{
      title: t('reports.export.sheets.products'),
      columns: [
        col(t('inventory.columns.product'), 'data', EXPORT.columnWidth.name),
        col(t('fields.sku'), 'data', EXPORT.columnWidth.code),
        col(t('reports.export.columns.quantity'), 'count'),
        col(t('reports.columns.netSales'), 'money'),
        col(t('reports.columns.cost'), 'money'),
        col(t('reports.columns.profit'), 'money'),
        col(t('sales.margin'), 'percent'),
        col(t('reports.export.columns.costEstimated'), 'label', EXPORT.columnWidth.label),
      ],
      rows: rows.map(r => [
        r.productName, r.sku, r.quantity, r.netSales, r.cost, r.grossProfit, r.marginPercent,
        r.costEstimated ? t('reports.export.estimated') : '',
      ]),
    }],
  };
}

// ------------------------------------------------------------------ stock

export interface StockExportData {
  totals: InventoryValuationTotals;
  valuation: InventoryValuationRow[];
  slowMovers: SlowMover[];
  slowMoverDays: number;
  /** ISO date of today, for the file name. */
  today: string;
}

export function buildStockExport(ctx: ExportContext, data: StockExportData): ExportDocument {
  const { t } = ctx;
  const { totals } = data;
  return {
    ...header(ctx, 'inventory', `report-stock-${data.today}`),
    notes: [t('reports.stock.valuationHint')],
    sections: [
      {
        title: t('reports.export.sheets.stockTotals'),
        columns: [
          col(t('reports.export.columns.figure'), 'label', EXPORT.columnWidth.label),
          col(t('reports.export.columns.value'), 'money'),
        ],
        rows: [
          [t('reports.stock.costValue'), money(totals.costValue)],
          [t('reports.stock.retailValue'), money(totals.retailValue)],
          [t('reports.stock.units'), count(totals.units)],
          [t('reports.stock.items'), count(totals.itemCount)],
        ],
      },
      {
        title: t('reports.export.sheets.valuation'),
        columns: [
          col(t('inventory.columns.product'), 'data', EXPORT.columnWidth.name),
          col(t('fields.sku'), 'data', EXPORT.columnWidth.code),
          col(t('reports.stock.onHand'), 'count'),
          col(t('reports.stock.unitCost'), 'unitMoney'),
          col(t('reports.export.columns.sellingPrice'), 'unitMoney'),
          col(t('reports.stock.costValue'), 'money'),
          col(t('reports.stock.retailValue'), 'money'),
        ],
        rows: data.valuation.map(r => [r.productName, r.sku, r.onHand, r.unitCost, r.sellingPrice, r.costValue, r.retailValue]),
      },
      {
        title: t('reports.export.sheets.slowMovers', { days: data.slowMoverDays }),
        columns: [
          col(t('inventory.columns.product'), 'data', EXPORT.columnWidth.name),
          col(t('fields.sku'), 'data', EXPORT.columnWidth.code),
          col(t('reports.stock.onHand'), 'count'),
          col(t('reports.stock.costValue'), 'money'),
          col(t('reports.stock.lastSold'), 'dateTime', EXPORT.columnWidth.date),
        ],
        rows: data.slowMovers.map(s => [
          s.productName, s.sku, s.onHand, s.costValue,
          s.lastSoldAt ?? { value: t('reports.stock.neverSold'), kind: 'label' },
        ]),
      },
    ],
  };
}

// ------------------------------------------------------------------ profit

/** The P&L statement: one row per line, this period and the previous one (expense categories of either). */
export function buildProfitExport(ctx: ExportContext, period: ExportPeriod, report: ProfitReport): ExportDocument {
  const { t } = ctx;
  const { current: c, previous: p } = report;
  const line = (key: string, pick: (x: ProfitTotals) => number | null, kind: 'money' | 'percent' = 'money') =>
    [t(key), { value: pick(c), kind }, { value: pick(p), kind }];
  const categories = [...new Set([...c.expensesByCategory, ...p.expensesByCategory].map(x => x.category))];
  const amountOf = (x: ProfitTotals, category: string) => x.expensesByCategory.find(e => e.category === category)?.amount ?? 0;
  const notes = [t('reports.export.taxNote'), t('reports.profit.purchasesNote')];
  if (report.storeExpensesOnly) notes.push(t('reports.profit.storeExpensesOnly'));
  if (report.hasEstimatedCost) notes.push(t('reports.estimatedCostNote'));
  return {
    ...header(ctx, 'profit', `report-profit-${period.firstDay}_${period.lastDay}`, period),
    notes,
    sections: [{
      title: t('reports.export.sheets.profit'),
      columns: [
        col(t('reports.export.columns.figure'), 'label', EXPORT.columnWidth.label),
        col(t('reports.export.columns.current'), 'money'),
        col(t('reports.export.columns.previous'), 'money'),
      ],
      rows: [
        line('reports.profit.lines.netSales', x => x.netSales),
        line('reports.profit.lines.costOfGoods', x => x.costOfGoods),
        line('reports.profit.lines.grossProfit', x => x.grossProfit),
        line('reports.profit.lines.grossMargin', x => x.grossMarginPercent, 'percent'),
        ...categories.map(category => [
          { value: category, kind: 'data' as const },
          { value: amountOf(c, category), kind: 'money' as const },
          { value: amountOf(p, category), kind: 'money' as const },
        ]),
        line('reports.profit.lines.expenses', x => x.expenses),
        line('reports.profit.lines.netProfit', x => x.netProfit),
        line('reports.profit.lines.netMargin', x => x.netMarginPercent, 'percent'),
      ],
    }],
  };
}

// ------------------------------------------------------------------ suppliers

export interface SuppliersExportData {
  totals: SupplierReportTotals;
  rows: SupplierReportRow[];
  aging: SupplierAgingRow[];
  costChanges: CostChange[];
}

export function buildSuppliersExport(ctx: ExportContext, period: ExportPeriod, data: SuppliersExportData): ExportDocument {
  const { t } = ctx;
  const { totals } = data;
  const agingCells = (a: OwedAging) => [...AGING_BUCKETS.map(b => a[b]), a.total];
  const agingColumns = () => [
    ...AGING_BUCKETS.map(b => col(t(`reports.suppliers.aging.${b}`), 'money')),
    col(t('common.total'), 'money'),
  ];
  return {
    ...header(ctx, 'suppliers', `report-suppliers-${period.firstDay}_${period.lastDay}`, period),
    notes: [t('reports.suppliers.owedIsNow'), t('reports.suppliers.aging.hint')],
    sections: [
      {
        title: t('reports.export.sheets.summary'),
        columns: [col(t('reports.export.columns.figure'), 'label', EXPORT.columnWidth.label), col(t('reports.export.columns.value'), 'money')],
        rows: [
          [t('reports.suppliers.kpi.received'), money(totals.receivedValue)],
          [t('reports.suppliers.kpi.paid'), money(totals.paid)],
          [t('reports.suppliers.kpi.owedNow'), money(totals.owedNow)],
          [t('reports.suppliers.columns.suppliersWithDeliveries'), count(totals.suppliersWithDeliveries)],
          ...AGING_BUCKETS.map(b => [t(`reports.suppliers.aging.${b}`), money(totals.aging[b])]),
        ],
      },
      {
        title: t('reports.export.sheets.suppliers'),
        columns: [
          col(t('reports.suppliers.columns.supplier'), 'data', EXPORT.columnWidth.name),
          col(t('reports.suppliers.columns.deliveries'), 'count'),
          col(t('reports.suppliers.columns.units'), 'count'),
          col(t('reports.suppliers.columns.received'), 'money'),
          col(t('reports.suppliers.columns.paid'), 'money'),
          col(t('reports.suppliers.columns.owedNow'), 'money'),
          col(t('reports.suppliers.columns.deliveryDays'), 'count'),
          col(t('reports.suppliers.columns.onTime'), 'percent'),
        ],
        rows: data.rows.map(r => [r.supplier, r.deliveries, r.unitsReceived, r.receivedValue, r.paid, r.owedNow,
          r.averageDeliveryDays, r.onTimePercent]),
      },
      {
        title: t('reports.export.sheets.aging'),
        columns: [col(t('reports.suppliers.columns.supplier'), 'data', EXPORT.columnWidth.name), ...agingColumns()],
        rows: [
          ...data.aging.map(a => [a.supplier, ...agingCells(a.owed)]),
          [{ value: t('common.total'), kind: 'label' as const }, ...agingCells(totals.aging)],
        ],
      },
      {
        title: t('reports.export.sheets.costChanges'),
        columns: [
          col(t('inventory.columns.product'), 'data', EXPORT.columnWidth.name),
          col(t('fields.sku'), 'data', EXPORT.columnWidth.code),
          col(t('reports.suppliers.columns.supplier'), 'data', EXPORT.columnWidth.name),
          col(t('reports.suppliers.costChanges.date'), 'dateTime', EXPORT.columnWidth.date),
          col(t('reports.suppliers.costChanges.previous'), 'unitMoney'),
          col(t('reports.suppliers.costChanges.new'), 'unitMoney'),
          col(t('reports.suppliers.costChanges.change'), 'percent'),
        ],
        rows: data.costChanges.map(c => [c.productName, c.sku, c.supplier, c.receivedAt, c.previousCost, c.newCost, c.changePercent]),
      },
    ],
  };
}

// ------------------------------------------------------------------ cashiers

export interface CashiersExportData {
  totals: CashierReportTotals;
  rows: CashierReportRow[];
}

/** Every cashier figure, in screen order: translation key and its column kind. */
const CASHIER_FIGURES: readonly [string, keyof CashierFigures, 'money' | 'count'][] = [
  ['reports.cashiers.columns.sales', 'saleCount', 'count'],
  ['reports.cashiers.figures.grossSales', 'grossSales', 'money'],
  ['reports.cashiers.figures.averageSale', 'averageSale', 'money'],
  ['reports.cashiers.figures.discounts', 'discounts', 'money'],
  ['reports.cashiers.figures.manualDiscounts', 'manualDiscounts', 'money'],
  ['reports.export.returnCount', 'returnCount', 'count'],
  ['reports.cashiers.columns.returns', 'refundTotal', 'money'],
  ['reports.cashiers.figures.refundNet', 'refundNet', 'money'],
  ['reports.cashiers.columns.netSales', 'netSales', 'money'],
  ['reports.cashiers.figures.cashReceived', 'cashReceived', 'money'],
  ['reports.cashiers.figures.cardReceived', 'cardReceived', 'money'],
  ['reports.cashiers.figures.walletReceived', 'walletReceived', 'money'],
  ['reports.cashiers.figures.pointsReceived', 'pointsReceived', 'money'],
  ['reports.cashiers.figures.collected', 'collected', 'money'],
  ['reports.cashiers.kpi.collected', 'collectionCount', 'count'],
  ['reports.cashiers.figures.cashRefunded', 'cashRefunded', 'money'],
  ['reports.cashiers.figures.expectedCash', 'expectedCash', 'money'],
  ['reports.cashiers.figures.outstanding', 'outstandingBalance', 'money'],
  ['reports.cashiers.export.partiallyPaid', 'partiallyPaidCount', 'count'],
  ['reports.cashiers.figures.voids', 'voidCount', 'count'],
  ['reports.cashiers.export.voidTotal', 'voidTotal', 'money'],
  ['reports.cashiers.figures.needsReview', 'needsReviewCount', 'count'],
];

export function buildCashiersExport(ctx: ExportContext, period: ExportPeriod, data: CashiersExportData): ExportDocument {
  const { t } = ctx;
  const { totals } = data;
  const typed = (kind: 'money' | 'count', value: number): TypedCell => (kind === 'money' ? money(value) : count(value));
  return {
    ...header(ctx, 'cashiers', `report-cashiers-${period.firstDay}_${period.lastDay}`, period),
    notes: [t('reports.cashiers.hint')],
    sections: [
      {
        title: t('reports.export.sheets.summary'),
        columns: [col(t('reports.export.columns.figure'), 'label', EXPORT.columnWidth.label), col(t('reports.export.columns.value'), 'money')],
        rows: [
          [t('reports.cashiers.export.cashierCount'), count(totals.cashierCount)],
          ...CASHIER_FIGURES.map(([key, field, kind]) => [t(key), typed(kind, totals[field])]),
        ],
      },
      {
        title: t('reports.export.sheets.cashiers'),
        columns: [
          col(t('reports.cashiers.columns.cashier'), 'data', EXPORT.columnWidth.name),
          ...CASHIER_FIGURES.map(([key, , kind]) => col(t(key), kind)),
        ],
        rows: data.rows.map(r => [r.cashier, ...CASHIER_FIGURES.map(([, field]) => r[field])]),
      },
    ],
  };
}

// ------------------------------------------------------------------ helpers

/**
 * A worksheet name Excel accepts: none of `[]:*?/\`, not blank, at most 31 characters, unique
 * within the workbook (a counter is appended to repeats).
 */
export function sheetName(title: string, used: Set<string>): string {
  const base = title.replace(/[[\]:*?/\\]/g, ' ').replace(/\s+/g, ' ').trim().slice(0, EXPORT.sheetNameMax) || 'Sheet';
  let name = base;
  for (let i = 2; used.has(name.toLowerCase()); i++) {
    const suffix = ` (${i})`;
    name = base.slice(0, EXPORT.sheetNameMax - suffix.length) + suffix;
  }
  used.add(name.toLowerCase());
  return name;
}
