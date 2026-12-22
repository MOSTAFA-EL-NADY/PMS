export interface InventoryItem {
  /** The stock row's id; the empty GUID when `stocked` is false. Rows are keyed by `positionKey()`. */
  id: string;
  /** False for an item never stocked at this store: listed at zero (out of stock), no row yet. */
  stocked: boolean;
  variantId: string;
  productName: string;
  sku: string;
  category: string;
  onHand: number;
  reserved: number;
  available: number;
  reorderPoint: number;
  storeId: string;
  store: string;
  lastUpdated: string | null;
  status: 'in-stock' | 'low' | 'out';
  attributeValues: Record<string, string>;
}

/**
 * Numbers about all the stock (`GET /api/inventory/overview`), totals worked out by the server
 * over every row — never over the page of the list on screen. Cost figures are null when hidden.
 */
export interface InventoryOverview {
  itemCount: number;
  productCount: number;
  units: number;
  inStockCount: number;
  lowCount: number;
  outCount: number;
  negativeCount: number;
  slowMoverCount: number;
  salesWindowDays: number;
  value: InventoryValueSummary | null;
  categories: InventoryBreakdown[];
  stores: InventoryBreakdown[];
}

export interface InventoryValueSummary {
  costValue: number;
  retailValue: number;
  potentialProfit: number;
  marginPercent: number | null;
  slowMoverCostValue: number;
  zeroCostCount: number;
  topByValue: TopValueItem[];
}

export interface TopValueItem {
  variantId: string;
  productName: string;
  sku: string;
  onHand: number;
  costValue: number;
  retailValue: number;
}

/** One category or one store of the overview. */
export interface InventoryBreakdown {
  id: string;
  name: string;
  itemCount: number;
  units: number;
  lowCount: number;
  outCount: number;
  costValue: number | null;
  retailValue: number;
}

export interface Store {
  id: string;
  name: string;
  address?: string;
  isWarehouse: boolean;
  isActive: boolean;
  /** The branch's IANA time zone: its calendar day for reports, receipts and "today". */
  timeZone: string;
}

/** The stores screen's cards, counted by the server over every branch (`GET /api/store/totals`). */
export interface StoreTotals {
  total: number;
  active: number;
  activeWarehouses: number;
}

export interface SaveStoreRequest {
  name: string;
  address?: string;
  isWarehouse: boolean;
  isActive: boolean;
  /** Left out on create = the business's main zone. */
  timeZone?: string;
}

export interface StockableVariant {
  variantId: string;
  productName: string;
  sku: string;
}

export interface AdjustStockRequest {
  variantId: string;
  storeId: string;
  quantityChange: number;
  reason?: string;
}

export interface TransferLineRequest {
  variantId: string;
  quantity: number;
}

export interface CreateTransferRequest {
  sourceStoreId: string;
  destinationStoreId: string;
  notes?: string;
  items: TransferLineRequest[];
}

export interface SetReorderPointRequest {
  variantId: string;
  storeId: string;
  reorderPoint: number;
}

export interface StockTransferLine {
  variantId: string;
  productName: string;
  sku: string;
  quantityRequested: number;
  quantityReceived: number;
}

export interface StockTransfer {
  id: string;
  sourceStoreId: string;
  sourceStore: string;
  destinationStoreId: string;
  destinationStore: string;
  transferDate: string;
  status: string;
  notes?: string;
  totalQuantity: number;
  lines: StockTransferLine[];
}

/** One item at one store: unique per list row, also for items not stocked there yet (no row id). */
export const positionKey = (i: Pick<InventoryItem, 'variantId' | 'storeId'>) => `${i.variantId}|${i.storeId}`;
