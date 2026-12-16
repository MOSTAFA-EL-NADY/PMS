import { APIRequestContext, Page, request } from '@playwright/test';
import { Lang } from './i18n';

export const API_URL = 'https://localhost:5002/api';

export interface Session {
  token: string;
  user: { id: string; username: string; email: string; role: string; tenantId: string; tenantName: string; preferredLanguage: Lang; currencyCode: string };
  email: string;
  password: string;
}

const unique = () => `${Date.now().toString(36)}${Math.random().toString(36).slice(2, 6)}`;

/** A throwaway test password — generated per run, never a real credential. */
export const testPassword = () => `E2e-${unique()}!`;

export async function apiContext(token?: string): Promise<APIRequestContext> {
  return request.newContext({
    baseURL: API_URL + '/',
    ignoreHTTPSErrors: true,
    extraHTTPHeaders: token ? { Authorization: `Bearer ${token}` } : {},
  });
}

/** Registers a fresh tenant through the API (each test gets isolated data). */
export async function registerTenant(opts: {
  lang: Lang; organizationName?: string; fullName?: string; storeName?: string; currencyCode?: string;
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
