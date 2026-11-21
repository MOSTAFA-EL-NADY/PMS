import { PaymentMethodCode } from './pos.models';

// Mirrors PMS.SharedKernel.Dtos.ReportDtos. Money is tax-exclusive unless named otherwise
// (`refundTotal` / payment `received` / `refunded` include tax). Dates are ISO strings.

export interface PeriodTotals {
  saleCount: number;
  itemsSold: number;
  itemsReturned: number;
  grossSales: number;
  taxCollected: number;
  returnCount: number;
  refundTotal: number;
  refundNet: number;
  netSales: number;
  averageSale: number;
  costOfGoods: number;
  grossProfit: number;
  /** Null when there were no net sales. */
  marginPercent: number | null;
}

export interface PaymentMix {
  method: PaymentMethodCode;
  received: number;
  refunded: number;
  net: number;
}

export interface SalesSummary {
  from: string;
  to: string;
  current: PeriodTotals;
  previous: PeriodTotals;
  paymentMix: PaymentMix[];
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
}

export interface CategorySales {
  categoryId: string;
  category: string;
  quantity: number;
  netSales: number;
  grossProfit: number;
}

export interface StoreSales {
  storeId: string;
  store: string;
  saleCount: number;
  grossSales: number;
  refundNet: number;
  netSales: number;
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
  cost: number;
  grossProfit: number;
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
  costValue: number;
  lastSoldAt: string | null;
}

/** [from, to) as UTC instants worked out from the user's local dates; no store = every store. */
export interface ReportRange {
  from: string;
  to: string;
  storeId?: string;
}
