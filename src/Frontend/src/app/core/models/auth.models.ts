/** UI languages; must match the backend's SupportedLanguages. */
export type AppLanguage = 'en' | 'ar';

export interface AuthUser {
  id: string;
  username: string;
  email: string;
  role: string;
  tenantId: string;
  tenantName: string;
  storeId?: string | null;
  preferredLanguage: AppLanguage;
  /** Tenant currency (ISO 4217). Missing on sessions cached before it was added. */
  currencyCode?: string;
}

export interface AuthResult {
  token: string;
  expiresAt: string;
  user: AuthUser;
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
}
