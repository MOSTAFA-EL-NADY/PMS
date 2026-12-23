import { APIRequestContext, Page, Request, expect, test } from '@playwright/test';
import { Session, apiContext, registerTenant, signInWithStorage } from './support/api';
import { Lang, tr } from './support/i18n';
import { watchConsole } from './support/scanner';

/**
 * Two tills saving at the same moment (regression B05, B08), in each language with Arabic data:
 * a checkout another till's save got in the way of (409) is sent once more, after a short wait,
 * with the same sale id, and the sale completes; when the second try clashes too, the till says
 * so in the user's language and keeps the cart. (The API side: ConcurrentSavesTests.)
 */

const RETRY_MIN_MS = 150; // POS.checkoutRetryDelayMs.min

async function ok<T>(p: ReturnType<APIRequestContext['get']>): Promise<T> {
  const r = await p;
  if (!r.ok()) throw new Error(`seed failed: ${r.status()} ${await r.text()}`);
  return ((await r.json()) as { data: T }).data;
}

const conflict = (code: string) => ({
  status: 409,
  contentType: 'application/json',
  body: JSON.stringify({ success: false, data: null, errors: [{ code, devMessage: 'test' }] }),
});

for (const lang of ['ar', 'en'] as Lang[]) {
  test.describe.serial(`POS checkout clashes with another till, in ${lang}`, () => {
    const t = (key: string, params: Record<string, string | number> = {}) => tr(lang, key, params);
    const run = `${Date.now().toString(36)}-${lang}`;
    const category = 'مشروبات ساخنة';
    const item = { name: 'قهوة تركي', sku: `CS-${lang.toUpperCase()}-COF` };

    let owner: Session;
    let page: Page;
    let problems: string[];

    const tile = () => page.locator('.product-tile', { hasText: item.name });
    const payment = () => page.getByRole('dialog', { name: t('pos.payment') });

    async function pay() {
      await tile().click();
      await expect(page.locator('.cart-item')).toHaveCount(1);
      await page.keyboard.press('F4');
      await payment().getByRole('button', { name: t('pos.exact') }).click();
      await payment().getByRole('button', { name: t('pos.completeSale') }).click();
    }

    test.beforeAll(async ({ browser }) => {
      owner = await registerTenant({ lang, organizationName: `مقهى ${run}`, fullName: 'صاحب المقهى', storeName: 'الفرع الرئيسي' });
      const api = await apiContext(owner.token);
      await ok(api.post('category', { data: { name: category } }));
      await ok(api.post('product', { data: { name: item.name, category, sku: item.sku, price: 30, cost: 10, status: 'active' } }));
      const storeId = (await ok<{ items: { id: string }[] }>(api.get('store'))).items[0].id;
      const variantId = (await ok<{ variantId: string }>(
        api.get(`pos/items/scan?storeId=${storeId}&code=${encodeURIComponent(item.sku)}`))).variantId;
      await ok(api.post('inventory/adjust', { data: { variantId, storeId, quantityChange: 5, reason: 'seed' } }));
      await api.dispose();

      page = await browser.newPage({ viewport: { width: 1440, height: 900 } });
      problems = watchConsole(page);
      await signInWithStorage(page, owner);
      await page.goto('/pos');
      await expect(tile().locator('.tile-stock')).toHaveText('5');
    });

    test.afterAll(async () => {
      expect(problems.filter(p => !p.includes('Failed to load resource') && !p.includes('409'))).toEqual([]);
      await page.close();
    });

    test('a clash is sent once more with the same sale id, after a short wait, and the sale completes', async () => {
      const sent: { at: number; id: string }[] = [];
      await page.route('**/api/pos/checkout', async route => {
        sent.push({ at: Date.now(), id: (route.request().postDataJSON() as { id: string }).id });
        if (sent.length === 1) await route.fulfill(conflict('COMMON.CONCURRENCY_CONFLICT'));
        else await route.continue();
      });

      await pay();
      await expect(page.locator('.success-screen')).toContainText(t('pos.success'));
      await page.unroute('**/api/pos/checkout');

      expect(sent).toHaveLength(2);
      expect(sent[1].id).toBe(sent[0].id);
      expect(sent[1].at - sent[0].at).toBeGreaterThanOrEqual(RETRY_MIN_MS);

      await page.getByRole('button', { name: t('pos.newTransaction') }).click();
      await expect(tile().locator('.tile-stock')).toHaveText('4'); // sold once
    });

    test('a second clash is explained in the user\'s language and the cart stays', async () => {
      const sent: Request[] = [];
      await page.route('**/api/pos/checkout', async route => {
        sent.push(route.request());
        await route.fulfill(conflict('COMMON.DUPLICATE'));
      });

      await pay();
      await expect(payment().locator('.payment-error')).toHaveText(t('errors.COMMON.DUPLICATE'));
      expect(sent).toHaveLength(2);
      await page.unroute('**/api/pos/checkout');

      await payment().getByRole('button', { name: t('common.cancel') }).click();
      await expect(page.locator('.cart-item')).toHaveCount(1);
    });
  });
}
