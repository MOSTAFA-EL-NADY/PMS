/** Mirrors PMS.SharedKernel PurchasingDtos. Statuses are codes the UI translates (`purchases.status.<code>`). */

/** Mirrors the `PurchaseOrderStatus` enum. */
export type PurchaseOrderStatusCode = 'Draft' | 'Ordered' | 'PartiallyReceived' | 'Received' | 'Closed' | 'Cancelled';
export const PURCHASE_ORDER_STATUSES: readonly PurchaseOrderStatusCode[] =
  ['Draft', 'Ordered', 'PartiallyReceived', 'Received', 'Closed', 'Cancelled'];

export interface Supplier {
  id: string;
  name: string;
  contactName?: string | null;
  email?: string | null;
  phone?: string | null;
  address?: string | null;
  notes?: string | null;
  isActive: boolean;
  /** Orders placed (drafts and cancelled ones excluded). */
  orderCount: number;
  /** Cost of everything received from this supplier. */
  receivedTotal: number;
}

export interface SaveSupplierRequest {
  name: string;
  contactName?: string;
  email?: string;
  phone?: string;
  address?: string;
  notes?: string;
}

export interface SupplierFilter {
  search?: string;
  isActive?: boolean;
  page?: number;
  pageSize?: number;
}

export interface PurchaseOrderLineRequest {
  variantId: string;
  quantity: number;
  unitCost: number;
}

export interface SavePurchaseOrderRequest {
  supplierId: string;
  storeId: string;
  /** `yyyy-MM-dd` (a calendar date, no time zone). */
  expectedDate?: string | null;
  notes?: string;
  lines: PurchaseOrderLineRequest[];
}

export interface ReceiveLineRequest {
  lineId: string;
  quantity: number;
  unitCost: number;
}

export interface ReceivePurchaseOrderRequest {
  /** Client-generated; resending the same id never receives the goods twice. */
  id: string;
  note?: string;
  lines: ReceiveLineRequest[];
}

export interface PurchaseOrderSummary {
  id: string;
  /** Shown as `PO-<number>` (`purchases.number`). */
  number: string;
  supplierId: string;
  supplier: string;
  storeId: string;
  store: string;
  status: PurchaseOrderStatusCode;
  createdAt: string;
  orderedAt?: string | null;
  /** `yyyy-MM-dd`. */
  expectedDate?: string | null;
  lineCount: number;
  unitCount: number;
  orderedTotal: number;
  receivedTotal: number;
}

export interface PurchaseOrderLine {
  id: string;
  variantId: string;
  productName: string;
  sku: string;
  quantityOrdered: number;
  quantityReceived: number;
  unitCost: number;
  lineTotal: number;
}

export interface GoodsReceiptLine {
  lineId: string;
  productName: string;
  sku: string;
  quantity: number;
  unitCost: number;
  lineTotal: number;
}

export interface GoodsReceipt {
  id: string;
  receivedAt: string;
  user: string;
  note?: string | null;
  total: number;
  lines: GoodsReceiptLine[];
}

export interface PurchaseOrder extends PurchaseOrderSummary {
  createdBy: string;
  notes?: string | null;
  closedAt?: string | null;
  closeReason?: string | null;
  lines: PurchaseOrderLine[];
  receipts: GoodsReceipt[];
}

/** Keys are status codes, camel-cased by the API (`draft`, `partiallyReceived`…). */
export interface PurchaseOrderTotals {
  draft: number;
  ordered: number;
  partiallyReceived: number;
  received: number;
  closed: number;
  cancelled: number;
}

/** The totals entry of a status code. */
export function totalOf(totals: PurchaseOrderTotals, status: PurchaseOrderStatusCode): number {
  const key = (status.charAt(0).toLowerCase() + status.slice(1)) as keyof PurchaseOrderTotals;
  return totals[key] ?? 0;
}

export interface PurchaseOrderFilter {
  search?: string;
  status?: PurchaseOrderStatusCode;
  supplierId?: string;
  storeId?: string;
  page?: number;
  pageSize?: number;
}

export interface PurchasableVariant {
  variantId: string;
  productName: string;
  sku: string;
  barcode?: string | null;
  costPrice: number;
}

/** A calendar date (`yyyy-MM-dd`) as a local Date, so it never shifts a day across time zones. */
export function localDate(date: string | null | undefined): Date | null {
  if (!date) return null;
  const [y, m, d] = date.split('-').map(Number);
  return new Date(y, m - 1, d);
}

/** A status's badge style. */
export const PURCHASE_STATUS_BADGE: Record<PurchaseOrderStatusCode, string> = {
  Draft: '',
  Ordered: 'badge-info',
  PartiallyReceived: 'badge-primary',
  Received: 'badge-success',
  Closed: 'badge-warning',
  Cancelled: 'badge-error',
};
