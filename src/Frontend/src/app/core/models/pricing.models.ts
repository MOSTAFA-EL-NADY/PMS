import { DiscountKindCode, PromotionScopeCode, PromotionTypeCode } from '../../features/pos/state/pricing-engine';

export type { DiscountKindCode, PromotionScopeCode, PromotionTypeCode };

/** Mirrors PMS.SharedKernel PricingDtos. Type, scope and status are codes the UI translates; names are data. */

export type PromotionStatusCode = 'active' | 'scheduled' | 'expired' | 'inactive';
export const PROMOTION_STATUSES: PromotionStatusCode[] = ['active', 'scheduled', 'expired', 'inactive'];
export const PROMOTION_TYPES: PromotionTypeCode[] = ['percentage', 'fixed', 'buyXGetY'];
export const PROMOTION_SCOPES: PromotionScopeCode[] = ['all', 'categories', 'products'];

export interface PromotionTarget { id: string; name: string }

export interface Promotion {
  id: string;
  name: string;
  type: PromotionTypeCode;
  value: number;
  buyQuantity: number;
  getQuantity: number;
  scope: PromotionScopeCode;
  categories: PromotionTarget[];
  products: PromotionTarget[];
  /** UTC ISO; the end is exclusive and optional. */
  startsAt: string;
  endsAt?: string | null;
  isActive: boolean;
  status: PromotionStatusCode;
  /** Sales (not voided) it took something off. */
  timesUsed: number;
}

export interface SavePromotionRequest {
  name: string;
  type: PromotionTypeCode;
  value: number;
  buyQuantity: number;
  getQuantity: number;
  scope: PromotionScopeCode;
  categoryIds: string[];
  productIds: string[];
  startsAt: string;
  endsAt?: string | null;
  isActive: boolean;
}

export interface PromotionTotals { active: number; scheduled: number; expired: number; inactive: number }

export interface PromotionFilter { search?: string; status?: PromotionStatusCode; page?: number; pageSize?: number }

/** A promotion the till can apply (switched on, not over). The till checks the dates at sale time. */
export interface PosPromotion {
  id: string;
  name: string;
  type: PromotionTypeCode;
  value: number;
  buyQuantity: number;
  getQuantity: number;
  scope: PromotionScopeCode;
  categoryIds: string[];
  productIds: string[];
  startsAt: string;
  endsAt?: string | null;
}

export interface ManualDiscountRequest { kind: DiscountKindCode; value: number; reason?: string | null }

/** `source`: `promotion` | `line` | `order` (translated as `sales.discount.<source>`). */
export type DiscountSourceCode = 'promotion' | 'line' | 'order';

export interface SaleDiscount {
  lineId?: string | null;
  source: DiscountSourceCode;
  promotionId?: string | null;
  name?: string | null;
  kind?: DiscountKindCode | null;
  value?: number | null;
  amount: number;
  reason?: string | null;
}

/** A line discount as an offline till charged it. */
export interface OfflineLineDiscountRequest {
  source: 'promotion' | 'line';
  promotionId?: string | null;
  name?: string | null;
  kind?: DiscountKindCode | null;
  value?: number | null;
  amount: number;
  reason?: string | null;
}
