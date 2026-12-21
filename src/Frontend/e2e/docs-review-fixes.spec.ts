import { APIRequestContext, expect, test } from '@playwright/test';
import { apiContext, registerTenant, signInWithStorage } from './support/api';
import { tr } from './support/i18n';
import { rows } from './support/ui';
import { watchConsole } from './support/scanner';

/**
 * Problems found while writing the user guide (2026-12-21), in Arabic with Arabic data:
 * the stores cards come from the server, a warehouse is not offered as a till, and a product
 * whose variants are all turned off stays on the products list, marked not for sale.
 */

const run = Date.now().toString(36);
const ar = (key: string, params?: Record<string, string | number>) => tr('ar', key, params);
const MAIN = 'الفرع الرئيسي';
const BRANCH = 'فرع مدينة نصر';
const WAREHOUSE = 'مخزن العبور';
const CLOSED = 'فرع مغلق';

type Ok = <T>(p: ReturnType<APIRequestContext['get']>) => Promise<T>;
const okFor = (): Ok => async <T>(p: ReturnType<APIRequestContext['get']>): Promise<T> => {
  const r = await p;
  if (!r.ok()) throw new Error(`seed failed: ${r.status()} ${await r.text()}`);
  return ((await r.json()) as { data: T }).data;
};

interface Detail {
  name: string; category: string; baseCost: number; status: string;
  variants: { id: string; sku: string; costPrice: number; sellingPrice: number; isPrimary: boolean; isActive: boolean; attributeValues: Record<string, string> }[];
}

test('Arabic: stores cards from the server, no warehouse at the till, a product with nothing for sale stays listed', async ({ page }) => {
  test.setTimeout(120_000);
  const problems = watchConsole(page);
  const session = await registerTenant({ lang: 'ar', organizationName: `متجر المراجعة ${run}`, storeName: MAIN, currencyCode: 'EGP' });
  const api = await apiContext(session.token);
  const ok = okFor();
  await ok(api.post('store', { data: { name: BRANCH, isWarehouse: false, isActive: true } }));
  await ok(api.post('store', { data: { name: WAREHOUSE, isWarehouse: true, isActive: true } }));
  await ok(api.post('store', { data: { name: CLOSED, isWarehouse: false, isActive: true } }));
  const stores = (await ok<{ items: { id: string; name: string; isWarehouse: boolean }[] }>(api.get('store'))).items;
  const closed = stores.find(s => s.name === CLOSED)!;
  await ok(api.put(`store/${closed.id}`, { data: { name: CLOSED, isWarehouse: false, isActive: false } }));

  await ok(api.post('category', { data: { name: 'شنط' } }));
  const sku = `BAG-${run}`;
  await ok(api.post('product', { data: { name: 'شنطة جلد', category: 'شنط', sku, price: 300, cost: 120, status: 'active' } }));
  const listed = (await ok<{ items: { id: string; sku: string }[] }>(api.get('product?pageSize=200'))).items;
  const id = listed.find(i => i.sku === sku)!.id;
  const d = await ok<Detail>(api.get(`product/${id}`));
  // Every variant turned off ("قابل للبيع" unticked).
  await ok(api.put(`product/${id}`, {
    data: { name: d.name, category: d.category, price: 300, cost: d.baseCost, status: d.status, variants: d.variants.map(v => ({ ...v, isActive: false })) },
  }));
  await api.dispose();

  await signInWithStorage(page, session);

  // ---- Stores: the cards are the server's counts (active 3, active warehouses 1, all 4).
  await page.goto('/stores');
  await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
  const values = page.locator('.inv-summary .summary-value');
  await expect(values).toHaveText(['3', '1', '4']);

  // ---- POS: the warehouse holds stock but isn't a till.
  await page.goto('/pos');
  const tills = page.locator('select.store-select option');
  await expect(tills).toHaveText([MAIN, BRANCH]);

  // ---- Products: the bag stays listed, marked not for sale, and opens.
  await page.goto('/products');
  const bag = rows(page).filter({ hasText: 'شنطة جلد' });
  await expect(bag).toHaveCount(1);
  await expect(bag.getByTestId('not-for-sale')).toHaveText(ar('products.notForSale'));

  expect(problems).toEqual([]);
});
