import { SubscriptionStatus } from '../models/auth.models';

/** A plan's names and prices (mirrors `PlanPriceDto`). Prices are in the platform's currency, not the shop's. */
export interface PlanPrice {
  code: string;
  nameAr: string;
  nameEn: string;
  priceMonthly?: number | null;
  priceYearly?: number | null;
  currencyCode: string;
  /** Worked out by the server. */
  yearlySavingPercent?: number | null;
}

/** The public landing page (anonymous): the plans on offer, the trial's and grace days, PMS support. */
export interface PublicPlans {
  trialDays: number;
  graceDays: number;
  plans: { items: PlanPrice[]; totalCount: number; page: number; pageSize: number };
  support: SupportInfo;
}

export interface SupportInfo {
  phone?: string | null;
  whatsApp?: string | null;
  email?: string | null;
}

/** Where to send money: only for users who may manage settings. */
export interface PaymentAccounts {
  instaPay?: string | null;
  vodafoneCash?: string | null;
  accountName?: string | null;
}

/** `GET /api/subscription` (mirrors `MySubscriptionDto`). */
export interface MySubscription {
  status: SubscriptionStatus;
  plan?: PlanPrice | null;
  support: SupportInfo;
  paymentAccounts?: PaymentAccounts | null;
}

export type SubscriptionPaymentMethod = 'instapay' | 'vodafoneCash';
export type SubscriptionPaymentStatus = 'pending' | 'confirmed' | 'rejected';
export type PaidCycle = 'monthly' | 'yearly';

/** A payment the shop sent PMS (mirrors `SubscriptionPaymentDto`). */
export interface SubscriptionPayment {
  id: string;
  method: SubscriptionPaymentMethod;
  amount: number;
  currencyCode: string;
  cycle: PaidCycle;
  reference: string;
  payerNumber?: string | null;
  status: SubscriptionPaymentStatus;
  reportedAt: string;
  decidedAt?: string | null;
  periodTo?: string | null;
  /** As PMS typed it: shown as data. */
  rejectReason?: string | null;
  recordedByPms: boolean;
}

/** The "I paid" form (`POST /api/subscription/payments`). */
export interface ReportSubscriptionPayment {
  clientRequestId: string;
  method: SubscriptionPaymentMethod;
  cycle: PaidCycle;
  amount: number;
  reference: string;
  payerNumber: string;
}

/** The address of the renewal and support page: the only one open once a subscription has expired. */
export const RENEW_ROUTE = '/subscription/renew';
/** The API's refusal once a subscription has expired. */
export const SUBSCRIPTION_EXPIRED = 'SUBSCRIPTION.EXPIRED';
