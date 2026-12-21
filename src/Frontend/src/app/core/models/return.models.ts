import { PaymentMethodCode } from './pos.models';

/** Mirrors PMS.SharedKernel ReturnDtos. Reasons, conditions and methods are codes the UI translates. */

/** Translated as `returns.reasons.<code>`. Mirrors the `ReturnReason` enum. */
export type ReturnReasonCode = 'wrongSize' | 'defective' | 'changedMind' | 'wrongItem' | 'notAsDescribed';
export const RETURN_REASONS: readonly ReturnReasonCode[] = ['wrongSize', 'defective', 'changedMind', 'wrongItem', 'notAsDescribed'];

/** Translated as `returns.conditions.<code>`. Mirrors the `ReturnCondition` enum. */
export type ReturnConditionCode = 'good' | 'likeNew' | 'damaged' | 'poor';
export const RETURN_CONDITIONS: readonly ReturnConditionCode[] = ['good', 'likeNew', 'damaged', 'poor'];

/** Conditions whose items go back on the shelf unless the cashier says otherwise. */
export const RESTOCKABLE_CONDITIONS: readonly ReturnConditionCode[] = ['good', 'likeNew'];

export interface CreateReturnLineRequest {
  orderLineId: string;
  quantity: number;
  condition: ReturnConditionCode;
  restock: boolean;
}

export interface CreateReturnRequest {
  /** Client-generated; resending the same id never refunds twice. */
  id: string;
  orderId: string;
  /** Where the items come back (and where restocked items go). */
  storeId: string;
  reason: ReturnReasonCode;
  note?: string;
  refundMethod: PaymentMethodCode;
  lines: CreateReturnLineRequest[];
}

export interface ReturnLine {
  orderLineId: string;
  variantId: string;
  productName: string;
  sku: string;
  quantity: number;
  refundAmount: number;
  condition: ReturnConditionCode;
  restock: boolean;
}

export interface SalesReturn {
  id: string;
  number: string;
  orderId: string;
  orderNumber: string;
  orderStore: string;
  /** The original sale's branch (its time zone). */
  orderStoreId: string;
  orderDateTime: string;
  storeId: string;
  store: string;
  /** The returning branch's address (data); printed when Settings → Receipts asks for it. */
  storeAddress?: string | null;
  user: string;
  returnDateTime: string;
  reason: ReturnReasonCode;
  note?: string | null;
  refundMethod: PaymentMethodCode;
  refundTotal: number;
  /** Loyalty points taken back from the sale's customer (0 when none). */
  pointsReversed: number;
  /** Spent points given back (part of the sale was paid in points). */
  pointsRefunded: number;
  /** What they are worth. */
  pointsRefundValue: number;
  /** Taken off what the customer still owed on a sale paid in part, instead of paid back. */
  creditedToBalance: number;
  /** Money handed back: refundTotal − pointsRefundValue − creditedToBalance. */
  cashRefund: number;
  lines: ReturnLine[];
}

export interface ReturnSummary {
  id: string;
  number: string;
  orderId: string;
  orderNumber: string;
  storeId: string;
  store: string;
  user: string;
  returnDateTime: string;
  reason: ReturnReasonCode;
  refundMethod: PaymentMethodCode;
  itemCount: number;
  refundTotal: number;
}

export interface ReturnTotals {
  returnCount: number;
  itemCount: number;
  refundTotal: number;
}

export interface ReturnFilter {
  storeId?: string;
  /** UTC ISO instants. */
  from?: string;
  to?: string;
  /** "R-12" (return), "#42" (original receipt), product or SKU. */
  search?: string;
  page?: number;
  pageSize?: number;
}
