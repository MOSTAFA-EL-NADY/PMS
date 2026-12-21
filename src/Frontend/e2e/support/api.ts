import { APIRequestContext, Page, request } from '@playwright/test';
import { randomBytes } from 'node:crypto';
import { Lang } from './i18n';

export const API_URL = 'https://localhost:5002/api';

export interface Session {
  token: string;
  user: { id: string; username: string; email: string; role: string; tenantId: string; tenantName: string; preferredLanguage: Lang; currencyCode: string; timeZone?: string; permissions?: string[] };
  email: string;
  password: string;
}

// crypto, not Math.random: these build test passwords too (CodeQL js/insecure-randomness).
const unique = () => `${Date.now().toString(36)}${randomBytes(3).toString('hex')}`;

/** A throwaway test password — generated per run, never a real credential. */
export const testPassword = () => `E2e-${unique()}!`;

export async function apiContext(token?: string): Promise<APIRequestContext> {
  return request.newContext({
    baseURL: API_URL + '/',
    ignoreHTTPSErrors: true,
    extraHTTPHeaders: token ? { Authorization: `Bearer ${token}` } : {},
  });
}

/**
 * Registers a fresh tenant through the API (each test gets isolated data). Its main time zone —
 * and its first branch's — is `timeZone`, UTC unless a test names another: the app counts days
 * and shows times in the business's zone, not the browser's.
 */
export async function registerTenant(opts: {
  lang: Lang; organizationName?: string; fullName?: string; storeName?: string; currencyCode?: string; timeZone?: string;
}): Promise<Session> {
  const id = unique();
  const email = `e2e-${id}@example.test`;
  const password = testPassword();
  const api = await apiContext();
  const response = await api.post('auth/register', {
    data: {
      organizationName: opts.organizationName ?? `E2E Org ${id}`,
      fullName: opts.fullName,
      storeName: opts.storeName,
      email, password,
      currencyCode: opts.currencyCode ?? 'USD',
      preferredLanguage: opts.lang,
      timeZone: opts.timeZone ?? 'UTC',
    },
  });
  if (!response.ok()) throw new Error(`register failed: ${response.status()} ${await response.text()}`);
  const body = await response.json();
  await api.dispose();
  return { token: body.data.token, user: body.data.user, email, password };
}

/** Signs the browser in by seeding the same storage the app writes after login. */
export async function signInWithStorage(page: Page, session: Session): Promise<void> {
  await page.addInitScript(({ token, user }) => {
    localStorage.setItem('pms_token', token);
    localStorage.setItem('pms_user', JSON.stringify(user));
    localStorage.setItem('pms_lang', user.preferredLanguage);
  }, { token: session.token, user: session.user });
}

/** A running promotion on every item (10% off), so the POS and the Pricing screen have one to show. */
export async function seedPromotion(session: Session, name: string): Promise<void> {
  const api = await apiContext(session.token);
  const r = await api.post('promotions', {
    data: {
      name, type: 'percentage', value: 10, scope: 'all', categoryIds: [], productIds: [],
      startsAt: new Date(Date.now() - 24 * 60 * 60 * 1000).toISOString(), endsAt: null, isActive: true,
    },
  });
  if (!r.ok()) throw new Error(`seed promotion failed: ${r.status()} ${await r.text()}`);
  await api.dispose();
}

/** Seeds a category, a product and stock so tables, dates and modals have something to show. */
export async function seedCatalog(session: Session, data: { category: string; product: string; sku: string }) {
  const api = await apiContext(session.token);
  const ok = async (p: Promise<{ ok(): boolean; status(): number; text(): Promise<string> }>) => {
    const r = await p;
    if (!r.ok()) throw new Error(`seed failed: ${r.status()} ${await r.text()}`);
    return r;
  };
  await ok(api.post('category', { data: { name: data.category } }));
  await ok(api.post('product', { data: { name: data.product, category: data.category, sku: data.sku, price: 120, cost: 50, status: 'active' } }));
  const stores = (await (await ok(api.get('store'))).json() as { data: { items: { id: string }[] } }).data.items;
  await ok(api.post('store', { data: { name: `${data.category} 2`, isWarehouse: true, isActive: true } }));
  const stockable = (await (await ok(api.get(`inventory/stockable?storeId=${stores[0].id}`))).json() as
    { data: { items: { variantId: string }[] } }).data.items;
  await ok(api.post('inventory/adjust', { data: { variantId: stockable[0].variantId, storeId: stores[0].id, quantityChange: 30, reason: 'seed' } }));
  await api.dispose();
}

/**
 * Adds a manager or cashier to the owner's organization through the API and replaces their
 * temporary password, so the test starts with a ready session for that role.
 */
export async function createStaff(owner: Session, opts: { role: 'Manager' | 'Cashier'; name: string; lang: Lang; storeId?: string }): Promise<Session> {
  const admin = await apiContext(owner.token);
  const check = async <T>(p: ReturnType<APIRequestContext['post']>): Promise<T> => {
    const r = await p;
    if (!r.ok()) throw new Error(`staff setup failed: ${r.status()} ${await r.text()}`);
    return ((await r.json()) as { data: T }).data;
  };
  let storeId = opts.storeId;
  if (!storeId && opts.role === 'Cashier') {
    storeId = (await check<{ items: { id: string }[] }>(admin.get('store'))).items[0].id;
  }
  const email = `e2e-${opts.role.toLowerCase()}-${unique()}@example.test`;
  const temporary = testPassword();
  await check(admin.post('users', {
    data: { username: opts.name, email, password: temporary, role: opts.role, storeId: storeId ?? null, preferredLanguage: opts.lang },
  }));
  await admin.dispose();

  const anonymous = await apiContext();
  const login = await check<{ token: string }>(anonymous.post('auth/login', { data: { email, password: temporary } }));
  await anonymous.dispose();
  const password = testPassword();
  const staff = await apiContext(login.token);
  const changed = await check<{ token: string; user: Session['user'] }>(
    staff.put('auth/me/password', { data: { currentPassword: temporary, newPassword: password } }));
  await staff.dispose();
  return { token: changed.token, user: changed.user, email, password };
}
