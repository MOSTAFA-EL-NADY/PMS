/** The admin panel's list sizes and input limits, each written once. */

/** Rows per page of the shops, users, timeline and notes lists (AdminLimits.DefaultPageSize on the server). */
export const ADMIN_PAGE_SIZE = 25;

/** The shortest email search across every shop (AdminLimits.MinUserSearchLength on the server). */
export const MIN_USER_SEARCH = 3;

/** The longest search (AdminLimits.MaxSearchLength on the server). */
export const MAX_SEARCH = 256;

/** The longest admin note, or reason note (FieldLengths.AdminNote on the server). */
export const MAX_ADMIN_NOTE = 1000;

/** How long a password link works (PasswordResetRules.TokenLifetimeMinutes on the server). */
export const PASSWORD_LINK_MINUTES = 30;

/** Pause after typing before a search runs. */
export const SEARCH_DEBOUNCE_MS = 300;

/** The longest trial an admin can give (mirrors SubscriptionRules.MaxDays). */
export const MAX_SUBSCRIPTION_DAYS = 365;
/** The "a month more" and "a year more" choices when extending a subscription, in months. */
export const EXTEND_MONTH_CHOICES = { month: 1, year: 12 } as const;
/** Text lengths the admin's forms allow (mirror PMS.Domain/Common/FieldLengths: PlanName, Phone, Email, PaymentAccount, PaymentAccountName). */
export const MAX_PLAN_NAME = 100;
export const MAX_PHONE = 40;
export const MAX_EMAIL = 256;
export const MAX_PAYMENT_ACCOUNT = 100;
export const MAX_PAYMENT_ACCOUNT_NAME = 150;

/** Mirror `FieldLengths.PaymentReference` / `PaymentNote` (a rejection's reason, which the shop sees). */
export const MAX_PAYMENT_REFERENCE = 100;
export const MAX_REJECT_REASON = 500;

/** The periods the statistics can cover, in days (mirror StatsRules.MinDays..MaxDays on the server). */
export const STATS_DAY_CHOICES = [30, 90, 365] as const;
export const TENANT_STATS_DAY_CHOICES = [30, 90] as const;
/** Rows of the busiest-shops table (StatsRules.TopTenantsPageSize on the server). */
export const TOP_TENANTS_PAGE_SIZE = 10;
