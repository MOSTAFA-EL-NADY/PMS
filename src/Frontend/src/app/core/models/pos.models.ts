/** Mirrors PMS.SharedKernel PosDtos/SalesDtos. Codes (stockStatus, status, method) are translated by the UI. */

export type StockStatus = 'in-stock' | 'low' | 'out';
export type PaymentMethodCode = 'cash' | 'card' | 'wallet';

export interface PosItem {
  variantId: string;
  productId: string;
  name: string;
  sku: string;
  barcode?: string | null;
  category: string;
  price: number;
  /** On hand at the selected store. */
  onHand: number;
  stockStatus: StockStatus;
  attributeValues: Record<string, string>;
  imageUrl?: string | null;
}

export interface CheckoutPaymentRequest {
  method: PaymentMethodCode;
  amount: number;
  tenderedAmount?: number;
  reference?: string;
}

export interface CheckoutRequest {
  /** Client-generated; resending the same id never sells twice. */
  id: string;
  storeId: string;
  customerId?: string;
  lines: { variantId: string; quantity: number }[];
  payments: CheckoutPaymentRequest[];
}

export interface SalesOrderLine {
  variantId: string;
  productName: string;
  sku: string;
  quantity: number;
  unitPrice: number;
  taxRatePercent: number;
  taxAmount: number;
  lineTotal: number;
}

export interface Payment {
  method: PaymentMethodCode;
  amount: number;
  tenderedAmount?: number | null;
  change: number;
  reference?: string | null;
  paidAt: string;
}

/** Order status code from the API, translated as `sales.status.<code>`. */
export type OrderStatusCode = 'Completed' | 'PendingSync' | 'Returned' | 'PartiallyReturned' | 'Voided';

export interface SalesOrder {
  id: string;
  number: string;
  storeId: string;
  store: string;
  cashier: string;
  transactionDateTime: string;
  status: OrderStatusCode;
  subTotal: number;
  discountTotal: number;
  taxTotal: number;
  totalAmount: number;
  changeDue: number;
  /** Last moment it can still be voided; null once it can't. */
  voidableUntil?: string | null;
  voidedAt?: string | null;
  voidedBy?: string | null;
  voidReason?: string | null;
  lines: SalesOrderLine[];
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
  paymentMethods: PaymentMethodCode[];
  voidableUntil?: string | null;
}

export interface SalesOrderFilter {
  storeId?: string;
  status?: OrderStatusCode;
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
