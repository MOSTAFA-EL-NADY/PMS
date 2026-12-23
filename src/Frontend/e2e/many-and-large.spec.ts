import { APIRequestContext, Locator, Page, expect, test } from '@playwright/test';
import { Session, apiContext, registerTenant, signInWithStorage } from './support/api';
import { Lang, tr } from './support/i18n';
import { rows } from './support/ui';
import { watchConsole } from './support/scanner';

/**
 * Regression B12 and B15, in each language with Arabic data: with many categories the Products
 * page filters with a list (not a button each), so the table starts on the first screen; and a
 * stock worth billions stays inside its report card.
 */

const CATEGORIES = 20; // above CATEGORY_LIMITS.filterPillsMax (12)

async function ok<T>(p: ReturnType<APIRequestContext['get']>): Promise<T> {
  const r = await p;
  if (!r.ok()) throw new Error(`seed failed: ${r.status()} ${await r.text()}`);
  return ((await r.json()) as { data: T }).data;
}

/** The element's box is inside the card's box, and it doesn't scroll sideways. */
async function expectInside(value: Locator, card: Locator) {
  const [v, c] = [await value.boundingBox(), await card.boundingBox()];
  expect(v && c).toBeTruthy();
  expect(v!.x).toBeGreaterThanOrEqual(c!.x - 1);
  expect(v!.x + v!.width).toBeLessThanOrEqual(c!.x + c!.width + 1);
  expect(await value.evaluate(e => e.scrollWidth <= e.clientWidth + 1)).toBe(true);
}

for (const lang of ['ar', 'en'] as Lang[]) {
  test.describe.serial(`many categories and large amounts, in ${lang}`, () => {
    const t = (key: string, params: Record<string, string | number> = {}) => tr(lang, key, params);
    const run = `${Date.now().toString(36)}-${lang}`;
    const shoes = 'أحذية رياضية';
    let owner: Session;
    let page: Page;
    let problems: string[];

    test.beforeAll(async ({ browser }) => {
      owner = await registerTenant({ lang, organizationName: `متجر الأقسام ${run}`, fullName: 'صاحب المتجر', storeName: 'الفرع الرئيسي', currencyCode: 'EGP' });
      const api = await apiContext(owner.token);
      for (let i = 1; i < CATEGORIES; i++) await ok(api.post('category', { data: { name: `قسم ${i}` } }));
      await ok(api.post('category', { data: { name: shoes } }));
      await ok(api.post('product', { data: { name: 'حذاء جري', category: shoes, sku: `MC-${run}-SHOE`, price: 900, cost: 400, status: 'active' } }));
      await ok(api.post('product', { data: { name: 'قميص', category: 'قسم 1', sku: `MC-${run}-SHIRT`, price: 300, cost: 100, status: 'active' } }));
      await api.dispose();

      page = await browser.newPage({ viewport: { width: 1440, height: 900 } });
      problems = watchConsole(page);
      await signInWithStorage(page, owner);
    });

    test.afterAll(async () => {
      expect(problems.filter(p => !p.includes('Failed to load resource'))).toEqual([]);
      await page.close();
    });

    test('B12: many categories filter with a list, and the table starts on the first screen', async () => {
      await page.goto('/products');
      await expect(rows(page)).toHaveCount(2);
      await expect(page.locator('.filter-pill')).toHaveCount(0);
      const list = page.getByTestId('products-category');
      await expect(list).toHaveAttribute('aria-label', t('fields.category'));
      await expect(list.locator('option')).toHaveCount(CATEGORIES + 1);
      await expect(list.locator('option').first()).toHaveText(t('common.all'));
      const firstRow = await rows(page).first().boundingBox();
      expect(firstRow!.y).toBeLessThan(900);

      await list.selectOption({ label: shoes });
      await expect(rows(page)).toHaveCount(1);
      await expect(rows(page).first()).toContainText('حذاء جري');
      await list.selectOption({ label: t('common.all') });
      await expect(rows(page)).toHaveCount(2);
    });

    test('B15: a stock worth billions stays inside its report card', async () => {
      // The figures the server would send for a very large shop.
      await page.route('**/api/report/inventory-valuation/totals**', async route => {
        const response = await route.fetch();
        const body = await response.json();
        body.data = { ...body.data, costValue: 13521644198.29, retailValue: 27043288396.58, units: 1250000000 };
        await route.fulfill({ response, json: body });
      });
      await page.goto('/reports');
      await page.getByRole('tab', { name: t('reports.tabs.inventory') }).click();
      for (const id of ['stock-cost-value', 'stock-retail-value']) {
        const value = page.getByTestId(id);
        await expect(value).toHaveText(/\d{3}/);
        await expectInside(value, value.locator('xpath=ancestor::*[contains(@class,"kpi-card")][1]'));
      }
      await page.unroute('**/api/report/inventory-valuation/totals**');
    });
  });
}
