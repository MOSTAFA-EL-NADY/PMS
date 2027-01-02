/** UI languages; must match the backend's SupportedLanguages. */
export type AppLanguage = 'en' | 'ar';

/** Where the shop's subscription stands (web edition; missing on the desktop). Mirrors `SubscriptionStatusDto`. */
export interface SubscriptionStatus {
  /** trial, active, grace, expired or suspended (`subscription.state.*`). */
  state: 'trial' | 'active' | 'grace' | 'expired' | 'suspended';
  planCode?: string | null;
  /** monthly, yearly or none (`subscription.cycle.*`). */
  cycle?: string | null;
  endsAt?: string | null;
  graceEndsAt?: string | null;
  daysLeft: number;
  /** The server decided the end is near (or passed): the app shows its warning bar. */
  showWarning: boolean;
}

export interface AuthUser {
  id: string;
  username: string;
  email: string;
  /** Role code (Admin / Manager / Cashier), translated under `roles.*`. */
  role: string;
  /**
   * What this user may do (permission keys from the API), for showing and hiding screens and
   * buttons. The API checks every request itself. Missing on sessions cached before it was added.
   */
  permissions?: string[];
  /** Someone else chose the password; the app asks for a new one before anything else. */
  mustChangePassword?: boolean;
  tenantId: string;
  tenantName: string;
  storeId?: string | null;
  preferredLanguage: AppLanguage;
  /** Tenant currency (ISO 4217). Missing on sessions cached before it was added. */
  currencyCode?: string;
  /** The business's main IANA time zone. Missing on sessions cached before it was added. */
  timeZone?: string;
  /** The shop's subscription (web edition). Filled by `/me`; missing right after sign-in and on the desktop. */
  subscription?: SubscriptionStatus | null;
}

export interface AuthResult {
  token: string;
  expiresAt: string;
  user: AuthUser;
}

export interface ChangePasswordPayload {
  currentPassword: string;
  newPassword: string;
}

export interface LoginPayload {
  email: string;
  password: string;
  tenantSlug?: string;
}

export interface RegisterPayload {
  organizationName: string;
  email: string;
  password: string;
  fullName?: string;
  storeName?: string;
  contactPhone?: string;
  currencyCode: string;
  preferredLanguage?: AppLanguage;
  /** The browser's IANA zone, proposed as the business's main zone (editable in Settings). */
  timeZone?: string;
  /** Web edition: the cycle picked on the landing page, kept on the trial. */
  billingCycle?: 'monthly' | 'yearly';
}
