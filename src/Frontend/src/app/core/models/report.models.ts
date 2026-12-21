import { PaymentMethodCode } from './pos.models';

// Mirrors PMS.SharedKernel.Dtos.ReportDtos. Money is tax-exclusive unless named otherwise
// (`refundTotal` / payment `received` / `refunded` include tax). Dates are ISO strings.

export interface PeriodTotals {
  saleCount: number;
  itemsSold: number;
  itemsReturned: number;
  /** Sales after discounts, before returns. */
  grossSales: number;
  /** Promotions and typed discounts given on the period's sales (already off grossSales). */
  discounts: number;
  taxCollected: number;
  returnCount: number;
  refundTotal: number;
  refundNet: number;
  netSales: number;
  averageSale: number;
  /** Cost of goods, gross profit and margin are null for a user without catalog.cost.view. */
  costOfGoods: number | null;
  grossProfit: number | null;
  /** Null when there were no net sales. */
  marginPercent: number | null;
}

export interface PaymentMix {
  method: PaymentMethodCode;
  received: number;
  refunded: number;
  net: number;
  /** Share of everything received in the period, in percent (from the server). */
  sharePercent: number;
}

/** Percent change on the previous period, from the server; null when the previous value was 0. */
export interface SalesChanges {
  netSales: number | null;
  saleCount: number | null;
  averageSale: number | null;
  grossProfit: number | null;
  refundTotal: number | null;
}

export interface SalesSummary {
  from: string;
  to: string;
  current: PeriodTotals;
  previous: PeriodTotals;
  paymentMix: PaymentMix[];
  /** What customers still owe on the period's sales paid in part (tax included). */
  outstandingBalance: number;
  /** How many of the period's sales are still paid in part. */
  partiallyPaidCount: number;
  changes: SalesChanges;
  hasEstimatedCost: boolean;
}

export interface SalesTrendPoint {
  /** Local calendar day, `yyyy-MM-dd`. */
  date: string;
  saleCount: number;
  netSales: number;
}

export interface SalesTrend {
  timeZone: string;
  days: SalesTrendPoint[];
  /** Net sales over the whole range, from the server (the same figure as the summary's net sales). */
  total: number;
}

export interface CategorySales {
  categoryId: string;
  category: string;
  quantity: number;
  netSales: number;
  /** Null for a user without catalog.cost.view. */
  grossProfit: number | null;
}

export interface StoreSales {
  storeId: string;
  store: string;
  saleCount: number;
  grossSales: number;
  refundNet: number;
  netSales: number;
}

/**
 * What one cashier (or every cashier together) did in a period — mirrors `CashierFiguresDto`. Sales for
 * whoever rang them up, returns for whoever took them back, money for whoever took it, on the day it was
 * taken. Voids out of sales. Money is tax-exclusive except the money taken and refunded. No cost.
 */
export interface CashierFigures {
  saleCount: number;
  grossSales: number;
  discounts: number;
  manualDiscounts: number;
  averageSale: number;
  returnCount: number;
  refundTotal: number;
  refundNet: number;
  netSales: number;
  cashReceived: number;
  cardReceived: number;
  walletReceived: number;
  pointsReceived: number;
  collected: number;
  collectionCount: number;
  cashRefunded: number;
  expectedCash: number;
  outstandingBalance: number;
  partiallyPaidCount: number;
  voidCount: number;
  voidTotal: number;
  needsReviewCount: number;
}

export interface CashierReportRow extends CashierFigures {
  userId: string;
  /** The user's name, as typed. */
  cashier: string;
}

export interface CashierReportTotals extends CashierFigures {
  cashierCount: number;
}

/** Sort codes of the product report — mirror `ProductSortCodes`; labels `reports.sort.*`. */
export const PRODUCT_SORTS = ['netSales', 'quantity', 'profit', 'margin'] as const;
export type ProductSort = typeof PRODUCT_SORTS[number];

export interface ProductPerformance {
  variantId: string;
  productName: string;
  sku: string;
  quantity: number;
  netSales: number;
  /** Cost, profit and margin are null for a user without catalog.cost.view. */
  cost: number | null;
  grossProfit: number | null;
  marginPercent: number | null;
  costEstimated: boolean;
}

export interface InventoryValuationRow {
  variantId: string;
  productName: string;
  sku: string;
  onHand: number;
  unitCost: number;
  sellingPrice: number;
  costValue: number;
  retailValue: number;
}

export interface InventoryValuationTotals {
  itemCount: number;
  units: number;
  costValue: number;
  retailValue: number;
}

export interface SlowMover {
  variantId: string;
  productName: string;
  sku: string;
  onHand: number;
  /** Null for a user without catalog.cost.view. */
  costValue: number | null;
  lastSoldAt: string | null;
}

/** [from, to) as UTC instants worked out from the user's local dates; no store = every store. */
export interface ReportRange {
  from: string;
  to: string;
  storeId?: string;
}

// ---- suppliers ----

export interface SupplierReportRow {
  supplierId: string;
  supplier: string;
  deliveries: number;
  unitsReceived: number;
  receivedValue: number;
  paid: number;
  /** Owed now (not the period); negative = credit. */
  owedNow: number;
  averageDeliveryDays: number | null;
  onTimePercent: number | null;
}

/** Unpaid amounts by days since the goods arrived. */
export interface OwedAging {
  notDelivered: number;
  days0To30: number;
  days31To60: number;
  days61To90: number;
  over90: number;
  total: number;
}

export const AGING_BUCKETS = ['notDelivered', 'days0To30', 'days31To60', 'days61To90', 'over90'] as const;

export interface SupplierAgingRow {
  supplierId: string;
  supplier: string;
  owed: OwedAging;
}

export interface SupplierReportTotals {
  receivedValue: number;
  paid: number;
  owedNow: number;
  suppliersWithDeliveries: number;
  aging: OwedAging;
}

export interface CostChange {
  variantId: string;
  productName: string;
  sku: string;
  supplier: string;
  receivedAt: string;
  previousCost: number;
  newCost: number;
  /** Null when the previous cost was 0. */
  changePercent: number | null;
}
