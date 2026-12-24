/** Mirrors PMS.SharedKernel CustomerDtos. Tier and ledger types are codes the UI translates. */

/** Mirrors the `CustomerTier` enum — translated as `customers.tier.<code>`. */
export type CustomerTierCode = 'Bronze' | 'Silver' | 'Gold' | 'Platinum';
export const CUSTOMER_TIERS: readonly CustomerTierCode[] = ['Bronze', 'Silver', 'Gold', 'Platinum'];

export const TIER_BADGE: Record<CustomerTierCode, string> = {
  Bronze: 'badge-primary',
  Silver: 'badge-info',
  Gold: 'badge-warning',
  Platinum: 'badge-success',
};

/** Mirrors `LoyaltyTransactionType` (camelCase) — translated as `customers.ledger.type.<code>`. */
export type LoyaltyTransactionTypeCode = 'earn' | 'returnReversal' | 'voidReversal' | 'adjustment' | 'redeem' | 'redeemReversal';

export interface Customer {
  id: string;
  name: string;
  phone?: string | null;
  email?: string | null;
  notes?: string | null;
  isActive: boolean;
  /** Current balance; may be negative. */
  loyaltyPoints: number;
  lifetimePoints: number;
  tier: CustomerTierCode;
  orderCount: number;
  totalSpent: number;
  lastPurchaseAt?: string | null;
  createdAt: string;
}

export interface SaveCustomerRequest {
  /** Create only: a client id makes a retried create safe. */
  id?: string;
  name: string;
  phone?: string;
  email?: string;
  notes?: string;
}

export interface CustomerFilter {
  /** A column's sort code, "-" first for descending; none = the list's own order. */
  sort?: string;
  search?: string;
  tier?: CustomerTierCode;
  isActive?: boolean;
  page?: number;
  pageSize?: number;
}

export interface CustomerTotals {
  totalCustomers: number;
  activeCustomers: number;
  byTier: Record<CustomerTierCode, number>;
  pointsOutstanding: number;
  averageSpend: number;
}

export interface LoyaltyTransaction {
  id: string;
  type: LoyaltyTransactionTypeCode;
  points: number;
  createdAt: string;
  user: string;
  orderId?: string | null;
  orderNumber?: string | null;
  returnId?: string | null;
  returnNumber?: string | null;
  note?: string | null;
}

export interface AdjustLoyaltyPointsRequest {
  id?: string;
  points: number;
  note: string;
}

export interface LoyaltySettings {
  isEnabled: boolean;
  amountPerPoint: number;
  silverThreshold: number;
  goldThreshold: number;
  platinumThreshold: number;
  /** Customers may pay with points (with `isEnabled`). */
  redemptionEnabled: boolean;
  /** Money one point pays for. */
  pointValue: number;
  /** Fewest points per sale. */
  minRedeemPoints: number;
}
