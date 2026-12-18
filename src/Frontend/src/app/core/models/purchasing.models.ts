/** Mirrors PMS.SharedKernel PurchasingDtos. Statuses are codes the UI translates (`purchases.status.<code>`). */

/** Mirrors the `PurchaseOrderStatus` enum. */
export type PurchaseOrderStatusCode = 'Draft' | 'Ordered' | 'PartiallyReceived' | 'Received' | 'Closed' | 'Cancelled';
export const PURCHASE_ORDER_STATUSES: readonly PurchaseOrderStatusCode[] =
  ['Draft', 'Ordered', 'PartiallyReceived', 'Received', 'Closed', 'Cancelled'];

/** Mirrors `PurchasePaymentStatus`. Translated as `purchases.paymentStatus.<code>`. */
export type PurchasePaymentStatusCode = 'Unpaid' | 'PartiallyPaid' | 'Paid' | 'Overpaid';
export const PURCHASE_PAYMENT_STATUSES: readonly PurchasePaymentStatusCode[] = ['Unpaid', 'PartiallyPaid', 'Paid', 'Overpaid'];

export const PAYMENT_STATUS_BADGE: Record<PurchasePaymentStatusCode, string> = {
  Unpaid: 'badge-error',
  PartiallyPaid: 'badge-warning',
  Paid: 'badge-success',
  Overpaid: 'badge-info',
};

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
  /** Still to pay over every sent, not cancelled order; negative when the supplier owes money back. */
  owed: number;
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
  owedOnly?: boolean;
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

/**
 * A supplier's invoice for goods already in hand: the order is created and received in full in one
 * step (stock in, cost updated, owed to the supplier). Resending the same `id` records it once.
 */
export interface RecordPurchaseInvoiceRequest {
  id: string;
  supplierId: string;
  storeId: string;
  /** The number printed on the supplier's invoice; unique per supplier. */
  supplierInvoiceNumber?: string;
  notes?: string;
  lines: PurchaseOrderLineRequest[];
  /** New selling prices chosen on the invoice, applied with it. */
  priceUpdates?: PriceUpdateRequest[];
  /** Codes this supplier prints for items on the invoice, learned with it (from an import). */
  supplierItemCodes?: SupplierItemCodeRequest[];
}

export interface SupplierItemCodeRequest {
  variantId: string;
  code: string;
}

/** The codes one imported row carries (at least one). */
export interface ImportRowCodes {
  supplierCode?: string;
  barcode?: string;
  sku?: string;
}

/** `Matched`, `NotFound` or `Inactive` (the code names an item no longer sold). */
export type ImportMatchStatus = 'Matched' | 'NotFound' | 'Inactive';
export type ImportMatchedBy = 'SupplierCode' | 'Barcode' | 'Sku';

/** How one imported row matched, in request order. */
export interface ImportRowMatch {
  status: ImportMatchStatus;
  matchedBy?: ImportMatchedBy | null;
  item?: PurchasableVariant | null;
}

/** A new selling price for one item on the invoice (tax-exclusive). */
export interface PriceUpdateRequest {
  variantId: string;
  sellingPrice: number;
}

export interface RecordPurchasePaymentRequest {
  /** Client-generated; resending the same id never records the payment twice. */
  id: string;
  amount: number;
  /** `yyyy-MM-dd`; the server uses today when omitted. */
  paidOn?: string;
  note?: string;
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
  /** The order total until it is Received/Closed, then what was received. */
  amountToPay: number;
  paidTotal: number;
  /** amountToPay − paidTotal; negative when overpaid. */
  remaining: number;
  /** Null for drafts and cancelled orders. */
  paymentStatus: PurchasePaymentStatusCode | null;
}

export interface PurchasePayment {
  id: string;
  amount: number;
  /** `yyyy-MM-dd`. */
  paidOn: string;
  note?: string | null;
  user: string;
  createdAt: string;
  removedAt?: string | null;
  removedBy?: string | null;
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
  /** The item's barcode in the catalog now (for shelf labels). */
  barcode?: string | null;
  /** The item's selling price in the catalog now (for shelf labels). */
  sellingPrice: number;
  /** Attribute values (size, colour…), user data in any language. */
  attributes: string[];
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
  /** The supplier's invoice number, when the purchase was recorded from their invoice. */
  supplierInvoiceNumber?: string | null;
  closedAt?: string | null;
  closeReason?: string | null;
  lines: PurchaseOrderLine[];
  receipts: GoodsReceipt[];
  /** Oldest first, removed ones included. */
  payments: PurchasePayment[];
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
  paymentStatus?: PurchasePaymentStatusCode;
  /** Only orders with money still to pay. */
  owedOnly?: boolean;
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
  /** Selling price now — the base of the suggested new price when the cost changes. */
  sellingPrice: number;
}

/** Today in the user's time zone as `yyyy-MM-dd` (for date inputs and payment dates). */
export function todayIso(): string {
  const d = new Date();
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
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
