import { APIRequestContext, Browser, Page, expect, test } from '@playwright/test';
import { Session, apiContext, registerTenant, signInWithStorage } from './support/api';
import { Lang, tr } from './support/i18n';
import { findUntranslated, watchConsole } from './support/scanner';

/**
 * The till's grid shows only what is in stock at the store it sells from, in each language with
 * Arabic data: a never-stocked item and an item stocked only at another branch stay off the grid,
 * an item leaves it once its last unit is sold, and a scan of a sold-out code still finds it and
 * says it is out of stock. (The API side: PosEndpointsTests.)
 */

async function ok<T>(p: ReturnType<APIRequestContext['get']>): Promise<T> {
  const r = await p;
  if (!r.ok()) throw new Error(`seed failed: ${r.status()} ${await r.text()}`);
  return ((await r.json()) as { data: T }).data;
}

for (const lang of ['ar', 'en'] as Lang[]) {
  test.describe.serial(`POS shows in-stock items only, in ${lang}`, () => {
    const t = (key: string, params: Record<string, string | number> = {}) => tr(lang, key, params);
    const run = `${Date.now().toString(36)}-${lang}`;
    const category = 'مشروبات ساخنة';
    const mainStore = 'الفرع الرئيسي';
    const branch = 'فرع المعادي';
    const stocked = { name: 'قهوة تركي', sku: `IS-${lang.toUpperCase()}-COF` };   // 2 at the main store
    const never = { name: 'شاي أخضر', sku: `IS-${lang.toUpperCase()}-TEA` };      // never stocked
    const elsewhere = { name: 'كاكاو', sku: `IS-${lang.toUpperCase()}-COC` };     // 5 at the branch only
    const org = `مقهى ${run}`;
    const data = [org, 'صاحب المقهى', category, mainStore, branch,
      stocked.name, stocked.sku, never.name, never.sku, elsewhere.name, elsewhere.sku];

    let browser: Browser;
    let owner: Session;
    let page: Page;
    let problems: string[];

    const scanBar = () => page.getByPlaceholder(t('pos.scanPlaceholder'));
    const tile = (name: string) => page.locator('.product-tile', { hasText: name });
    async function scan(code: string) {
      await scanBar().pressSequentially(code, { delay: 5 });
      await scanBar().press('Enter');
    }

    test.beforeAll(async ({ browser: b }) => {
      browser = b;
      owner = await registerTenant({ lang, organizationName: org, fullName: 'صاحب المقهى', storeName: mainStore });
      const api = await apiContext(owner.token);
      await ok(api.post('category', { data: { name: category } }));
      for (const p of [stocked, never, elsewhere])
        await ok(api.post('product', { data: { name: p.name, category, sku: p.sku, price: 30, cost: 10, status: 'active' } }));
      await ok(api.post('store', { data: { name: branch, isActive: true } }));
      const stores = (await ok<{ items: { id: string; name: string }[] }>(api.get('store'))).items;
      const storeId = (name: string) => stores.find(s => s.name === name)!.id;
      const variantId = async (sku: string) =>
        (await ok<{ variantId: string }>(api.get(`pos/items/scan?storeId=${storeId(mainStore)}&code=${encodeURIComponent(sku)}`))).variantId;
      for (const [sku, store, quantity] of [[stocked.sku, mainStore, 2], [elsewhere.sku, branch, 5]] as const)
        await ok(api.post('inventory/adjust', { data: { variantId: await variantId(sku), storeId: storeId(store), quantityChange: quantity, reason: 'seed' } }));
      await api.dispose();

      page = await browser.newPage({ viewport: { width: 1440, height: 900 } });
      problems = watchConsole(page);
      await signInWithStorage(page, owner);
    });

    test.afterAll(async () => {
      expect(problems.filter(p => !p.includes('Failed to load resource'))).toEqual([]);
      await page.close();
    });

    test('only the item in stock at this store is on the grid; a sold-out scan says so', async () => {
      await page.goto('/pos');
      await expect(page.locator('.store-select option:checked')).toHaveText(mainStore);
      await expect(page.locator('.product-tile')).toHaveCount(1);
      await expect(tile(stocked.name).locator('.tile-stock')).toHaveText('2');
      await expect(tile(never.name)).toHaveCount(0);
      await expect(tile(elsewhere.name)).toHaveCount(0);

      // Searching for it doesn't bring it back.
      await scanBar().fill('شاي');
      await expect(page.locator('.grid-state')).toHaveText(t('pos.noItems'));
      await scanBar().fill('');

      // The scanner still knows the code, and says it is out of stock.
      await scan(never.sku);
      await expect(page.locator('.pos-notice')).toHaveText(t('pos.notEnoughStock', { sku: never.sku, onHand: 0 }));
      await expect(page.locator('.cart-item')).toHaveCount(0);
      await scanBar().fill('');
      expect(await findUntranslated(page, lang, { data })).toEqual([]);
    });

    test('selling the last units takes the item off the grid', async () => {
      await scan(stocked.sku);
      await scan(stocked.sku);
      await expect(page.locator('.cart-item').filter({ hasText: stocked.name }).locator('.qty-value')).toHaveText('2');
      await page.keyboard.press('F4');
      await page.getByRole('button', { name: t('pos.exact') }).click();
      await page.getByRole('button', { name: t('pos.completeSale') }).click();
      await expect(page.locator('.success-screen')).toContainText(t('pos.success'));
      await page.getByRole('button', { name: t('pos.newTransaction') }).click();

      await expect(page.locator('.product-tile')).toHaveCount(0);
      await expect(page.locator('.grid-state')).toHaveText(t('pos.noItemsInStock'));
      await scan(stocked.sku);
      await expect(page.locator('.pos-notice')).toHaveText(t('pos.notEnoughStock', { sku: stocked.sku, onHand: 0 }));
      await scanBar().fill('');
      expect(await findUntranslated(page, lang, { data })).toEqual([]);
    });

    test('stock is judged at the store the till sells from', async () => {
      await page.locator('.store-select').selectOption({ label: branch });
      await expect(page.locator('.product-tile')).toHaveCount(1);
      await expect(tile(elsewhere.name).locator('.tile-stock')).toHaveText('5');
      await expect(tile(stocked.name)).toHaveCount(0);
      await expect(tile(never.name)).toHaveCount(0);
    });
  });
}
