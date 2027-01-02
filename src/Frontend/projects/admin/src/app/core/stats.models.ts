import { SubscriptionState } from './tenant.models';

/** Amounts never mix currencies: one line per currency (CurrencyAmountDto, CurrencySalesDto). */
export interface CurrencyAmount { currencyCode: string; amount: number; }
export interface CurrencySales { currencyCode: string; orders: number; amount: number; }

/** The home page's figures over every shop (OverviewStatsDto). Revenue and sales cover the last `days`. */
export interface OverviewStats {
  days: number;
  shops: { state: SubscriptionState; count: number }[];
  signups: number;
  signupsBefore: number;
  signupsChangePercent: number | null;
  endingSoon: number;
  endingSoonDays: number;
  pendingPayments: number;
  revenue: CurrencyAmount[];
  monthlyRecurring: CurrencyAmount[];
  activeUsers: number;
  /** The sales of every currency together, counted on the server. */
  salesCount: number;
  sales: CurrencySales[];
}

/** A calendar day (yyyy-MM-dd) in the platform's zone, with every day listed, zeros too (SignupTrendDto). */
export interface SignupTrend { timeZone: string; days: { date: string; count: number }[]; total: number; }

/** One row of the busiest shops (TopTenantDto). */
export interface TopTenant { tenantId: string; name: string; state: SubscriptionState; orders: number; amount: number; currencyCode: string; }

/** One shop's sales, its days in its own zone (TenantStatsDto). */
export interface TenantStats {
  days: number;
  timeZone: string;
  currencyCode: string;
  orders: number;
  amount: number;
  averageSale: number | null;
  ordersBefore: number;
  amountBefore: number;
  ordersChangePercent: number | null;
  amountChangePercent: number | null;
  lastSaleAt: string | null;
  daily: { date: string; orders: number; amount: number }[];
}
