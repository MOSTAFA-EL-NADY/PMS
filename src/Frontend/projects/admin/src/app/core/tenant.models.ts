/** What the admin API sends about shops and their users (PMS.Admin.Application/Features/Tenants, Users). */

export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
}

/** TenantStates on the server. */
export type TenantState = 'active' | 'suspended';
export const TENANT_STATES: readonly TenantState[] = ['active', 'suspended'];

/** TenantSuspendReasons on the server. */
export const SUSPEND_REASONS = ['nonPayment', 'ownerRequest', 'abuse', 'other'] as const;
export type SuspendReason = typeof SUSPEND_REASONS[number];

/** SubscriptionStates on the server: where a shop's subscription stands right now. */
export type SubscriptionState = 'trial' | 'active' | 'grace' | 'expired' | 'suspended';
/** The states the shops list filters by (suspended has its own filter). */
export const SUBSCRIPTION_FILTERS: readonly SubscriptionState[] = ['trial', 'active', 'grace', 'expired'];
/** BillingCycles on the server. */
export type BillingCycle = 'monthly' | 'yearly' | 'none';
export const BILLING_CYCLES: readonly BillingCycle[] = ['monthly', 'yearly', 'none'];

/** A shop's subscription (TenantSubscriptionDto). `status` is the stored one; `state` is worked out now. */
export interface TenantSubscription {
  planId: string | null;
  planCode: string | null;
  planNameAr: string | null;
  planNameEn: string | null;
  status: 'trial' | 'active' | null;
  cycle: BillingCycle | null;
  trialEndsAt: string | null;
  currentPeriodEnd: string | null;
  state: SubscriptionState;
  endsAt: string | null;
  graceEndsAt: string | null;
  daysLeft: number;
}

/** A plan (PlanDto). Prices in the platform's currency. */
export interface Plan {
  id: string;
  code: string;
  nameAr: string;
  nameEn: string;
  priceMonthly: number | null;
  priceYearly: number | null;
  currencyCode: string;
  isPublic: boolean;
  isActive: boolean;
  sortOrder: number;
  shops: number;
  yearlySavingPercent: number | null;
}

/** The platform's settings (PlatformSettingsDto). */
export interface PlatformSettings {
  trialDays: number;
  graceDays: number;
  instaPayAccount: string | null;
  vodafoneCashNumber: string | null;
  paymentAccountName: string | null;
  supportPhone: string | null;
  supportWhatsApp: string | null;
  supportEmail: string | null;
}

export interface TenantListItem {
  id: string;
  name: string;
  slug: string;
  state: TenantState;
  createdAt: string;
  ownerName: string | null;
  ownerEmail: string | null;
  branches: number;
  users: number;
  products: number;
  lastSignInAt: string | null;
  subscriptionState: SubscriptionState;
  cycle: BillingCycle | null;
  endsAt: string | null;
}

export interface TenantDetail {
  id: string;
  name: string;
  slug: string;
  state: TenantState;
  createdAt: string;
  currencyCode: string;
  timeZone: string;
  contactEmail: string | null;
  contactPhone: string | null;
  suspendedAt: string | null;
  suspendReasonCode: SuspendReason | null;
  ownerName: string | null;
  ownerEmail: string | null;
  branches: number;
  users: number;
  activeUsers: number;
  products: number;
  lastSignInAt: string | null;
  lastSaleAt: string | null;
  subscription: TenantSubscription;
}

/** A PlatformAuditActions code. */
export interface TenantEvent {
  id: string;
  action: string;
  at: string;
  adminName: string | null;
  userId: string | null;
  userName: string | null;
  reasonCode: SuspendReason | null;
  note: string | null;
  /** A subscription change's before and after: `plan|cycle` codes, ISO instants, or a trial's days. */
  from: string | null;
  to: string | null;
}

export interface TenantNote {
  id: string;
  text: string;
  at: string;
  adminName: string;
}

/** RoleCodes on the server. */
export type RoleCode = 'Admin' | 'Manager' | 'Cashier';

export interface TenantUser {
  id: string;
  username: string;
  email: string;
  roleCode: RoleCode;
  storeName: string | null;
  isActive: boolean;
  lastLoginAt: string | null;
  createdAt: string;
}

export interface FoundUser {
  id: string;
  username: string;
  email: string;
  roleCode: RoleCode;
  isActive: boolean;
  tenantId: string;
  tenantName: string;
  tenantState: TenantState;
}

export type PaymentMethod = 'instapay' | 'vodafoneCash';
export const PAYMENT_METHODS: readonly PaymentMethod[] = ['instapay', 'vodafoneCash'];
export type PaymentStatus = 'pending' | 'confirmed' | 'rejected';
export const PAYMENT_STATUSES: readonly PaymentStatus[] = ['pending', 'confirmed', 'rejected'];
export type PaidCycle = 'monthly' | 'yearly';
export const PAID_CYCLES: readonly PaidCycle[] = ['monthly', 'yearly'];

/** A shop's subscription payment (PlatformPaymentDto). `source` is `shop` (reported) or `pms` (recorded from the panel). */
export interface PlatformPayment {
  id: string;
  tenantId: string;
  tenantName: string;
  method: PaymentMethod;
  amount: number;
  currencyCode: string;
  cycle: PaidCycle;
  reference: string;
  payerNumber: string | null;
  status: PaymentStatus;
  source: 'shop' | 'pms';
  reportedByName: string | null;
  reportedAt: string;
  decidedAt: string | null;
  periodFrom: string | null;
  periodTo: string | null;
  rejectReason: string | null;
  /** The shop's plan price for the cycle now; the panel marks an amount that differs. */
  expectedAmount: number | null;
  amountDiffers: boolean;
}

/** The payments screen's figures, over every shop (PaymentsSummaryDto). */
export interface PaymentsSummary {
  pendingCount: number;
  recentDays: number;
  confirmedRecentCount: number;
  confirmedRecentTotals: { currencyCode: string; amount: number }[];
}

export interface RecordPayment {
  tenantId: string;
  method: PaymentMethod;
  cycle: PaidCycle;
  amount: number;
  reference: string;
  payerNumber: string | null;
  note: string | null;
}
