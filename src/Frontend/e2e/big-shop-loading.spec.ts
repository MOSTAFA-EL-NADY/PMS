import { APIRequestContext, expect, test } from '@playwright/test';
import { apiContext, registerTenant, signInWithStorage } from './support/api';
import { tr } from './support/i18n';
import { watchConsole } from './support/scanner';
import { rows } from './support/ui';

/**
 * How a big shop's screens load (second regression pass, 2026-12-24), in each language:
 * - B04: Inventory reads its table first and the figures over all the stock after it, also after the
 *   branch changes, and a long list of categories scrolls in its card instead of pushing the table away;
 * - B03: the stock export asks for each list once, whole, instead of page by page.
 */

async function ok<T>(p: ReturnType<APIRequestContext['get']>): Promise<T> {
  const r = await p;
  if (!r.ok()) throw new Error(`seed failed: ${r.status()} ${await r.text()}`);
  return ((await r.json()) as { data: T }).data;
}

const LIST = (url: URL) => url.pathname.endsWith('/api/inventory');
const OVERVIEW = (url: URL) => url.pathname.endsWith('/api/inventory/overview');
const HOLD_MS = 1500;
/** More categories than the card shows without scrolling. */
const CATEGORIES = 12;

for (const lang of ['ar', 'en'] as const) {
  test(`the table comes before the figures, and the stock export is one request a list (${lang})`, async ({ page }) => {
    const session = await registerTenant({ lang, organizationName: `مخزن ${Date.now().toString(36)}-${lang}`, storeName: 'الفرع الرئيسي' });
    const api = await apiContext(session.token);
    await ok(api.post('category', { data: { name: 'بقالة' } }));
    for (let i = 1; i <= CATEGORIES; i++) {
      await ok(api.post('category', { data: { name: `قسم ${i}` } }));
      await ok(api.post('product', { data: { name: `صنف ${i}`, category: `قسم ${i}`, sku: `CAT-${i}`, price: 10, cost: 5, status: 'active' } }));
    }
    await ok(api.post('product', { data: { name: 'أرز مصري', category: 'بقالة', sku: 'RICE', price: 40, cost: 30, status: 'active' } }));
    await ok(api.post('store', { data: { name: 'فرع المعادي', isActive: true } }));
    const stores = (await ok<{ items: { id: string; name: string }[] }>(api.get('store'))).items;
    const main = stores.find(s => s.name === 'الفرع الرئيسي')!.id;
    const variantId = (await ok<{ variantId: string }>(api.get(`pos/items/scan?storeId=${main}&code=RICE`))).variantId;
    await ok(api.post('inventory/adjust', { data: { variantId, storeId: main, quantityChange: 7, reason: 'رصيد افتتاحي' } }));
    await api.dispose();
    const problems = watchConsole(page);
    await signInWithStorage(page, session);

    const order: string[] = [];
    await page.route(LIST, async route => { await new Promise(r => setTimeout(r, HOLD_MS)); order.push('list'); await route.continue(); });
    await page.route(OVERVIEW, async route => { order.push('overview'); await new Promise(r => setTimeout(r, HOLD_MS)); await route.continue(); });

    await page.goto('/inventory');
    await expect(rows(page).filter({ hasText: 'أرز مصري' }).first()).toBeVisible();
    await expect(page.getByTestId('kpi-units')).toHaveCount(0); // the figures are still on their way
    const units = page.getByTestId('kpi-units').locator('.kpi-value');
    await expect(units).toHaveText('7');
    expect(order).toEqual(['list', 'overview']);

    const categories = page.getByTestId('by-category').locator('.breakdown');
    await expect(categories.locator('li')).toHaveCount(CATEGORIES + 1);
    const sizes = await categories.evaluate(el => ({ content: el.scrollHeight, shown: el.clientHeight }));
    expect(sizes.content).toBeGreaterThan(sizes.shown);
    expect(sizes.shown).toBeLessThanOrEqual(340);

    // Another branch: the table first again, then that branch's figures.
    order.length = 0;
    await page.locator('#inventory-store').selectOption({ label: 'فرع المعادي' });
    await expect(units).toHaveText('0');
    expect(order).toEqual(['list', 'overview']);
    await page.unrouteAll({ behavior: 'wait' });

    const bulk: string[] = [];
    page.on('request', r => { const url = new URL(r.url()); if (/\/report\/.*\/bulk$/.test(url.pathname)) bulk.push(`${url.pathname.split('/').at(-2)} ${url.searchParams.get('limit')}`); });
    await page.goto('/reports');
    await page.getByRole('tab', { name: tr(lang, 'reports.tabs.inventory'), exact: true }).click();
    await page.getByRole('button', { name: tr(lang, 'reports.export.button') }).click();
    const download = page.waitForEvent('download');
    await page.getByRole('menuitem', { name: tr(lang, 'reports.export.excel') }).click();
    expect((await download).suggestedFilename()).toMatch(/\.xlsx$/);
    expect(bulk.sort()).toEqual(['inventory-valuation 200000', 'slow-movers 200000']);
    expect(problems).toEqual([]);
  });
}
