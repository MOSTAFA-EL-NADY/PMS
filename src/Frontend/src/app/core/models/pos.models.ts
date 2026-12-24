import { ApiError } from '../api/api.service';
import { ManualDiscountRequest, OfflineLineDiscountRequest, SaleDiscount } from './pricing.models';

/** Mirrors PMS.SharedKernel PosDtos/SalesDtos. Codes (stockStatus, status, method) are translated by the UI. */

export type StockStatus = 'in-stock' | 'low' | 'out';
export type PaymentMethodCode = 'cash' | 'card' | 'wallet' | 'points';

/** Tenders money can be paid or refunded in; points are spent online only and go back by themselves. */
export const MONEY_METHODS: readonly PaymentMethodCode[] = ['cash', 'card', 'wallet'];

/**
 * The money methods the business takes (Settings → Payment methods), in the till's order. Cash is
 * always on; without settings (not loaded yet, an old offline snapshot) every method is offered and
 * the server decides. Mirrors `PosSettings.Accepts`.
 */
export function acceptedMoneyMethods(settings?: { cardEnabled?: boolean; walletEnabled?: boolean } | null): PaymentMethodCode[] {
  return MONEY_METHODS.filter(m =>
    m === 'card' ? settings?.cardEnabled !== false
    : m === 'wallet' ? settings?.walletEnabled !== false
    : true);
}

export interface PosItem {
  variantId: string;
  productId: string;
  name: string;
  sku: string;
  barcode?: string | null;
  category: string;
  /** What category-scoped promotions match. */
  categoryId: string;
  price: number;
  /** Cost, only for a user with `catalog.cost.view` (owner, manager): the cashier never gets it. */
  cost?: number | null;
  /** On hand at the selected store. */
  onHand: number;
  stockStatus: StockStatus;
  /** The store's reorder point for this item (the default when it was never stocked there). */
  reorderPoint: number;
  attributeValues: Record<string, string>;
  imageUrl?: string | null;
}

/** One page of the till's offline copy (`GET /api/pos/items/snapshot`). */
export interface PosItemsSnapshotPage {
  items: PosItem[];
  /** Items that no longer sell (a refresh only). */
  removedIds: string[];
  next: string | null;
  /** The server's time the page was read: the next refresh asks for changes since the first page's. */
  asOf: string;
}

/**
 * The status the server would give `onHand` — mirrors `StockStatusCodes.For` (out at or below 0,
 * low at or below the reorder point). Only for the offline catalog, which estimates stock while the
 * server can't be asked; online, the status always comes from the API. A snapshot saved before
 * reorder points were sent keeps its own status unless the item ran out.
 */
export function estimateStockStatus(onHand: number, reorderPoint: number | undefined, current: StockStatus): StockStatus {
  if (onHand <= 0) return 'out';
  if (reorderPoint === undefined || reorderPoint === null) return current;
  return onHand <= reorderPoint ? 'low' : 'in-stock';
}

export interface CheckoutPaymentRequest {
  method: PaymentMethodCode;
  amount: number;
  tenderedAmount?: number;
  reference?: string;
  /** Points spent (points only); `amount` is what they are worth. */
  points?: number;
}

export interface CheckoutRequest {
  /** Client-generated; resending the same id never sells twice. */
  id: string;
  storeId: string;
  customerId?: string;
  /** The server applies running promotions itself; only the cashier's own discounts are sent. */
  lines: { variantId: string; quantity: number; discount?: ManualDiscountRequest }[];
  orderDiscount?: ManualDiscountRequest;
  payments: CheckoutPaymentRequest[];
  /** The customer pays part now and owes the rest: payments may add up to less than the total; needs `customerId`. */
  payLater?: boolean;
}

export interface SalesOrderLine {
  /** What a return names (`CreateReturnLineRequest.orderLineId`). */
  id: string;
  variantId: string;
  productName: string;
  sku: string;
  quantity: number;
  unitPrice: number;
  taxRatePercent: number;
  taxAmount: number;
  /** Everything taken off the line (its own discounts plus its share of the order discount). */
  discountAmount: number;
  /** What the line was paid: net after discounts, plus tax. */
  lineTotal: number;
  /** Units already handed back. */
  returnedQuantity: number;
}

export interface Payment {
  method: PaymentMethodCode;
  amount: number;
  tenderedAmount?: number | null;
  change: number;
  reference?: string | null;
  paidAt: string;
  /** Points spent (points tender only). */
  points?: number | null;
}

/** Order status code from the API, translated as `sales.status.<code>`. */
export type OrderStatusCode = 'Completed' | 'PendingSync' | 'Returned' | 'PartiallyReturned' | 'Voided';

/** Payment status code from the API (`sales.paymentStatus.<code>`); none for a voided sale. */
export type PaymentStatusCode = 'Paid' | 'PartiallyPaid';

/** Takes the rest of a sale paid in part (`POST /api/pos/orders/{id}/collect`). */
export interface CollectBalanceRequest {
  method: Exclude<PaymentMethodCode, 'points'>;
  /** Cash handed over (cash only); change = tendered − amount due. */
  tenderedAmount?: number;
  reference?: string;
}

export interface SalesOrder {
  id: string;
  number: string;
  storeId: string;
  store: string;
  /** The branch's address (data); printed when Settings → Receipts asks for it. */
  storeAddress?: string | null;
  cashier: string;
  transactionDateTime: string;
  status: OrderStatusCode;
  subTotal: number;
  discountTotal: number;
  taxTotal: number;
  totalAmount: number;
  /** Paid so far (every tender). */
  paidTotal: number;
  /** What the customer still owes (0 when paid). */
  balanceDue: number;
  paymentStatus?: PaymentStatusCode | null;
  changeDue: number;
  /** Last moment it can still be voided; null once it can't. */
  voidableUntil?: string | null;
  voidedAt?: string | null;
  voidedBy?: string | null;
  voidReason?: string | null;
  /** Last moment items can still be returned; null once they can't. */
  returnableUntil?: string | null;
  /** Money refunded so far, across every return of the sale. */
  refundedTotal: number;
  customerId?: string | null;
  /** Customer name (user data, any language). */
  customer?: string | null;
  /** Points the sale earned (0 when none). */
  pointsEarned: number;
  /** The customer's balance now; null without a customer. */
  customerPointsBalance?: number | null;
  /** An offline sale with something its cashier wasn't allowed to do, still waiting for a manager. */
  needsReview?: boolean;
  /** Why (`SaleReviewReason` codes); kept after the review. */
  reviewReasons?: SaleReviewReason[];
  reviewedAt?: string | null;
  reviewedBy?: string | null;
  lines: SalesOrderLine[];
  /** Promotions, line and order discounts (an order discount has no `lineId`). */
  discounts: SaleDiscount[];
  payments: Payment[];
}

export interface SalesOrderSummary {
  id: string;
  number: string;
  storeId: string;
  store: string;
  cashier: string;
  transactionDateTime: string;
  status: OrderStatusCode;
  itemCount: number;
  totalAmount: number;
  balanceDue: number;
  paymentStatus?: PaymentStatusCode | null;
  paymentMethods: PaymentMethodCode[];
  voidableUntil?: string | null;
  customerId?: string | null;
  customer?: string | null;
  needsReview?: boolean;
}

/** Mirrors `SaleReviewReasons` (SharedKernel/Dtos/SalesDtos.cs); translated under `sales.review.reasons.*`. */
export const SALE_REVIEW_REASONS = ['cannot-sell', 'discount-not-allowed', 'discount-above-limit', 'store-not-allowed', 'partial-without-customer', 'payment-method-disabled', 'warehouse-sale'] as const;
export type SaleReviewReason = typeof SALE_REVIEW_REASONS[number];

/** The tenant's till rules (Settings → Discounts and Payment methods). */
export interface PosSettings {
  /** Largest manual discount, in percent of what it is taken off, without `pos.discount.unlimited`. */
  maxManualDiscountPercent: number;
  /** The till takes card payments (absent from a discount-only save: left as it is). */
  cardEnabled?: boolean;
  /** The till takes e-wallet payments. */
  walletEnabled?: boolean;
}

export interface SalesOrderFilter {
  /** A column's sort code, "-" first for descending; none = the list's own order. */
  sort?: string;
  storeId?: string;
  customerId?: string;
  status?: OrderStatusCode;
  /** true: only offline sales still waiting for a manager. */
  needsReview?: boolean;
  paymentStatus?: PaymentStatusCode;
  /** UTC ISO instants. */
  from?: string;
  to?: string;
  search?: string;
  page?: number;
  pageSize?: number;
}

export interface TaxRate {
  id: string;
  name: string;
  ratePercent: number;
}

// ---- Offline sync (mirrors SalesDtos "Offline sync") ----

/** One line as charged at the till; the server keeps these prices and tax. */
export interface OfflineSaleLineRequest {
  variantId: string;
  quantity: number;
  unitPrice: number;
  taxRatePercent: number;
  taxRateId?: string | null;
  /** The line's promotion or manual discount, as charged. */
  discounts: OfflineLineDiscountRequest[];
}

export interface OfflineSaleRequest {
  /** The device order id — resending it is safe. */
  id: string;
  storeId: string;
  cashierUserId?: string;
  /** A customer the server doesn't know is dropped from the sale (see `customerWarning`). */
  customerId?: string;
  /** Device clock, UTC ISO. */
  transactionDateTime: string;
  lines: OfflineSaleLineRequest[];
  /** The cashier's discount on the whole sale; the server re-splits it over the lines. */
  orderDiscount?: ManualDiscountRequest | null;
  payments: CheckoutPaymentRequest[];
  /** Paid in part, the rest owed (as `CheckoutRequest.payLater`). */
  payLater?: boolean;
}

/** `synced` / `duplicate` (already recorded — drop it) / `rejected` (keep it, show `error`). */
export type OfflineSaleStatus = 'synced' | 'duplicate' | 'rejected';

export interface OfflineSaleResult {
  id: string;
  status: OfflineSaleStatus;
  /** Receipt number the server gave the sale. */
  number?: string | null;
  /** SKUs this sale took below zero — stock to count and correct. */
  stockShortfalls: string[];
  /** `CUSTOMER.NOT_FOUND` when the sale was kept without its customer. */
  customerWarning?: string | null;
  /** Recorded but flagged for a manager: what the cashier wasn't allowed to do. */
  reviewReasons?: SaleReviewReason[];
  error?: ApiError | null;
}
