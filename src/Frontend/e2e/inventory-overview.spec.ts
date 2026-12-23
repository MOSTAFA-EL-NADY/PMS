import { APIRequestContext, Page, expect, test } from '@playwright/test';
import { apiContext, registerTenant, signInWithStorage } from './support/api';
import { Lang, tr } from './support/i18n';
import { cell, rows } from './support/ui';
import { watchConsole } from './support/scanner';

/**
 * Inventory overview: the branch picker, the figures at the top of the page and the stock table.
 * Every figure comes from the server and covers ALL of the tenant's stock — the table is paged
 * (50 rows a page), so the seed below holds more rows than one page to prove the totals never
 * come from what is on screen. Every item counts at every branch: one never stocked at a branch
 * is out of stock there, as the products page shows it (0).
 */

const run = Date.now().toString(36);
const LOCALES: Record<Lang, string> = { en: 'en-US', ar: 'ar-EG-u-nu-latn' }; // as LocaleFormatService

const MAIN = 'الفرع الرئيسي';
const BRANCH = 'فرع المعادى';
const PRODUCTS = 55;      // × 2 branches = 110 rows; only one item was ever stocked at the branch
const PRICE = 100;
const COST = 40;

type Ok = <T>(p: ReturnType<APIRequestContext['get']>) => Promise<T>;
const okFor = (): Ok => async <T>(p: ReturnType<APIRequestContext['get']>): Promise<T> => {
  const r = await p;
  if (!r.ok()) throw new Error(`seed failed: ${r.status()} ${await r.text()}`);
  return ((await r.json()) as { data: T }).data;
};

const num = (page: Page, lang: Lang, value: number) =>
  page.evaluate(([locale, v]) => new Intl.NumberFormat(locale as string).format(v as number), [LOCALES[lang], value] as const);
const money = (page: Page, lang: Lang, value: number, currency: string) =>
  page.evaluate(([locale, v, c]) => new Intl.NumberFormat(locale as string, { style: 'currency', currency: c as string }).format(v as number),
    [LOCALES[lang], value, currency] as const);

const kpi = (page: Page, id: string) => page.getByTestId(id).locator('.kpi-value');

test('Arabic: totals cover every stock row, follow the branch picker and filter the paged table', async ({ page }) => {
  test.setTimeout(180_000);
  const problems = watchConsole(page);
  const ar = (key: string, params?: Record<string, string | number>) => tr('ar', key, params);

  // ---- Seed (Arabic data): 55 products, 53 in stock, one low and one out at the main store;
  // one more low row at the second branch.
  const session = await registerTenant({ lang: 'ar', organizationName: `متجر المخزون ${run}`, storeName: MAIN, currencyCode: 'EGP' });
  const api = await apiContext(session.token);
  const ok = okFor();
  await ok(api.post('category', { data: { name: 'ملابس' } }));
  const skus = Array.from({ length: PRODUCTS }, (_, i) => `INV-${run}-${String(i + 1).padStart(2, '0')}`);
  for (const [i, sku] of skus.entries())
    await ok(api.post('product', { data: { name: `قميص ${i + 1}`, category: 'ملابس', sku, price: PRICE, cost: COST, status: 'active' } }));
  await ok(api.post('store', { data: { name: BRANCH, isWarehouse: false, isActive: true } }));
  const stores = (await ok<{ items: { id: string; name: string }[] }>(api.get('store'))).items;
  const main = stores.find(s => s.name === MAIN)!;
  const branch = stores.find(s => s.name === BRANCH)!;
  const variants = (await ok<{ items: { variantId: string; sku: string }[] }>(api.get(`inventory/stockable?storeId=${main.id}&pageSize=200`))).items;
  const variant = (sku: string) => variants.find(v => v.sku === sku)!.variantId;
  const adjust = (sku: string, storeId: string, quantityChange: number) =>
    ok(api.post('inventory/adjust', { data: { variantId: variant(sku), storeId, quantityChange, reason: 'رصيد افتتاحي' } }));

  const lowSku = skus[0];
  const outSku = skus[1];
  for (const sku of skus.slice(2)) await adjust(sku, main.id, 20);
  await adjust(lowSku, main.id, 5);         // under the default reorder point (15)
  await adjust(outSku, main.id, 3);
  await adjust(outSku, main.id, -3);        // a stock row at zero
  await adjust(skus[2], branch.id, 4);      // low at the branch
  await api.dispose();

  const mainUnits = (PRODUCTS - 2) * 20 + 5;
  const allUnits = mainUnits + 4;

  // ---- All branches. Every item counts at every branch: the 54 never stocked at the branch
  // are out of stock there (0), as the products page shows them.
  await signInWithStorage(page, session);
  await page.goto('/inventory');
  await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');

  await expect(kpi(page, 'kpi-items')).toHaveText(await num(page, 'ar', PRODUCTS));
  await expect(page.getByTestId('kpi-items').locator('.kpi-sub')).toHaveText(ar('inventory.overview.ofProducts', { count: await num(page, 'ar', PRODUCTS) }));
  await expect(kpi(page, 'kpi-units')).toHaveText(await num(page, 'ar', allUnits));
  await expect(kpi(page, 'kpi-low')).toHaveText('2');
  await expect(kpi(page, 'kpi-out')).toHaveText(await num(page, 'ar', 1 + (PRODUCTS - 1)));
  await expect(page.getByTestId('value-cost')).toHaveText(await money(page, 'ar', allUnits * COST, 'EGP'));
  await expect(page.getByTestId('value-retail')).toHaveText(await money(page, 'ar', allUnits * PRICE, 'EGP'));
  await expect(page.getByTestId('value-profit')).toHaveText(await money(page, 'ar', allUnits * (PRICE - COST), 'EGP'));
  await expect(page.getByTestId('by-store')).toContainText(MAIN);
  await expect(page.getByTestId('by-store')).toContainText(BRANCH);

  // The table holds one page (50 of 110 rows: 55 items × 2 branches), the figures count all of them.
  const pager = page.getByTestId('pager-text');
  await expect(pager).toHaveText(ar('reports.pageOf', { page: 1, pages: 3, total: await num(page, 'ar', PRODUCTS * 2) }));
  await expect(rows(page)).toHaveCount(50);
  const seen = new Set(await rows(page).allInnerTexts());
  await page.getByRole('button', { name: ar('sales.history.next') }).click();
  await expect(pager).toHaveText(ar('reports.pageOf', { page: 2, pages: 3, total: await num(page, 'ar', PRODUCTS * 2) }));
  await expect(kpi(page, 'kpi-items')).toHaveText(await num(page, 'ar', PRODUCTS));
  for (const text of await rows(page).allInnerTexts()) seen.add(text);
  // The last page is read from the end on the server (regression B04): the 10 rows left, none twice.
  await page.getByRole('button', { name: ar('sales.history.next') }).click();
  await expect(pager).toHaveText(ar('reports.pageOf', { page: 3, pages: 3, total: await num(page, 'ar', PRODUCTS * 2) }));
  await expect(rows(page)).toHaveCount(PRODUCTS * 2 - 100);
  for (const text of await rows(page).allInnerTexts()) seen.add(text);
  expect(seen.size).toBe(PRODUCTS * 2);
  await page.getByRole('button', { name: ar('sales.history.previous') }).click();
  await expect(pager).toHaveText(ar('reports.pageOf', { page: 2, pages: 3, total: await num(page, 'ar', PRODUCTS * 2) }));

  // Pressing "low" filters the table to the low rows at every branch, across all pages.
  await page.getByTestId('kpi-low').click();
  await expect(page.getByTestId('kpi-low')).toHaveAttribute('aria-pressed', 'true');
  await expect(rows(page)).toHaveCount(2);
  for (const row of await rows(page).all()) await expect(cell(row, 5)).toContainText(ar('inventory.status.low'));
  await expect(rows(page).filter({ hasText: BRANCH })).toHaveCount(1);
  await expect(pager).toHaveCount(0);

  // "Out" lists as many rows as its tile says: the row at 0 and the items never stocked here.
  await page.getByTestId('kpi-out').click();
  await expect(pager).toHaveText(ar('reports.pageOf', { page: 1, pages: 2, total: await num(page, 'ar', PRODUCTS) }));
  await page.getByPlaceholder(ar('inventory.searchPlaceholder')).fill(outSku);
  await expect(rows(page)).toHaveCount(2);
  await expect(rows(page).filter({ hasText: MAIN })).not.toContainText(ar('inventory.notStocked'));
  const neverStocked = rows(page).filter({ hasText: BRANCH });
  await expect(neverStocked).toContainText(ar('inventory.notStocked'));
  await expect(cell(neverStocked, 3)).toHaveText('0');
  await expect(neverStocked.getByRole('button', { name: ar('inventory.transfer'), exact: true })).toHaveCount(0);
  await page.getByPlaceholder(ar('inventory.searchPlaceholder')).fill('');

  // ---- One branch: the figures, the table and the address follow the picker.
  const picker = page.locator('#inventory-store');
  await picker.selectOption({ label: BRANCH });
  await expect(page).toHaveURL(new RegExp(`store=${branch.id}`));
  await expect(kpi(page, 'kpi-items')).toHaveText(await num(page, 'ar', PRODUCTS));
  await expect(kpi(page, 'kpi-units')).toHaveText('4');
  await expect(kpi(page, 'kpi-low')).toHaveText('1');
  await expect(kpi(page, 'kpi-out')).toHaveText(await num(page, 'ar', PRODUCTS - 1));
  await expect(page.getByTestId('value-cost')).toHaveText(await money(page, 'ar', 4 * COST, 'EGP'));
  await expect(page.getByTestId('by-store')).toHaveCount(0);
  await page.getByTestId('kpi-low').click();
  await expect(rows(page)).toHaveCount(1);
  await expect(rows(page).first()).toContainText(BRANCH);

  // Reloading keeps the branch.
  await page.reload();
  await expect(picker).toHaveValue(branch.id);
  await expect(kpi(page, 'kpi-units')).toHaveText('4');

  await picker.selectOption({ label: MAIN });
  await expect(kpi(page, 'kpi-items')).toHaveText(await num(page, 'ar', PRODUCTS));
  await expect(kpi(page, 'kpi-units')).toHaveText(await num(page, 'ar', mainUnits));
  await expect(kpi(page, 'kpi-low')).toHaveText('1');
  await expect(kpi(page, 'kpi-out')).toHaveText('1');

  // No "هيخلص خلال أيام" section any more; the slow-movers panel stays.
  await expect(page.getByTestId('running-out')).toHaveCount(0);
  await expect(page.getByTestId('slow-movers')).toContainText(ar('inventory.overview.slow.title', { days: 30 }));

  // ---- Phone: the page fits the screen without sideways scrolling.
  await page.setViewportSize({ width: 390, height: 844 });
  await picker.selectOption({ label: ar('inventory.overview.allStores') });
  await expect(kpi(page, 'kpi-units')).toHaveText(await num(page, 'ar', allUnits));
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
  expect(overflow).toBeLessThanOrEqual(1);

  // ---- Adjust from the page's button: its item list searches every item on the server, not the
  // 50 rows on screen, so the last item (not on the first page) can be picked.
  await page.setViewportSize({ width: 1280, height: 800 });
  const lastSku = skus[PRODUCTS - 1];
  await page.getByRole('button', { name: ar('inventory.adjustStock'), exact: true }).click();
  const dialog = page.locator('.modal-panel');
  // The search box follows the page (its Arabic hint reads right to left), like every other search box.
  await expect(dialog.locator('#adjust-search')).toHaveCSS('direction', 'rtl');
  await dialog.locator('#adjust-search').fill(lastSku);
  const option = dialog.locator('#adjust-item option', { hasText: lastSku }).filter({ hasText: MAIN });
  await expect(option).toHaveCount(1);
  await dialog.locator('#adjust-item').selectOption((await option.getAttribute('value'))!);
  await expect(dialog.locator('.current-on-hand')).toContainText('20');
  await dialog.locator('#adjust-quantity').fill('2');
  await dialog.getByRole('button', { name: ar('inventory.adjustForm.submit') }).click();
  await expect(dialog).toHaveCount(0);
  await expect(kpi(page, 'kpi-units')).toHaveText(await num(page, 'ar', allUnits + 2));

  expect(problems).toEqual([]);
});

test('English: value figures and the slow-moving list come from the server; no running-out list', async ({ page }) => {
  const problems = watchConsole(page);
  const en = (key: string, params?: Record<string, string | number>) => tr('en', key, params);

  const session = await registerTenant({ lang: 'en', organizationName: `Overview ${run}`, storeName: 'Downtown' });
  const api = await apiContext(session.token);
  const ok = okFor();
  await ok(api.post('category', { data: { name: 'Coffee' } }));
  const fast = `FAST-${run}`;
  const slow = `SLOW-${run}`;
  await ok(api.post('product', { data: { name: 'Espresso beans', category: 'Coffee', sku: fast, price: 12.5, cost: 7.25, status: 'active' } }));
  await ok(api.post('product', { data: { name: 'Decaf beans', category: 'Coffee', sku: slow, price: 9, cost: 4, status: 'active' } }));
  const store = (await ok<{ items: { id: string }[] }>(api.get('store'))).items[0];
  const variants = (await ok<{ items: { variantId: string; sku: string }[] }>(api.get(`inventory/stockable?storeId=${store.id}&pageSize=200`))).items;
  const id = (sku: string) => variants.find(v => v.sku === sku)!.variantId;
  await ok(api.post('inventory/adjust', { data: { variantId: id(fast), storeId: store.id, quantityChange: 30, reason: 'seed' } }));
  await ok(api.post('inventory/adjust', { data: { variantId: id(slow), storeId: store.id, quantityChange: 20, reason: 'seed' } }));
  // 28 sold today leaves 2, so the espresso is low and only the decaf is a slow mover.
  await ok(api.put('tax-rate/default', { data: { name: 'VAT', ratePercent: 14 } }));
  await ok(api.post('pos/checkout', {
    data: { storeId: store.id, lines: [{ variantId: id(fast), quantity: 28 }], payments: [{ method: 'cash', amount: 399 }] }, // 28 × 12.50 + 14%
  }));
  await api.dispose();

  await signInWithStorage(page, session);
  await page.goto('/inventory');
  await expect(page.locator('html')).toHaveAttribute('dir', 'ltr');

  await expect(kpi(page, 'kpi-units')).toHaveText(await num(page, 'en', 22));
  await expect(kpi(page, 'kpi-low')).toHaveText('1'); // 2 left, under the default reorder point
  const cost = 2 * 7.25 + 20 * 4;
  const retail = 2 * 12.5 + 20 * 9;
  await expect(page.getByTestId('value-cost')).toHaveText(await money(page, 'en', cost, 'USD'));
  await expect(page.getByTestId('value-retail')).toHaveText(await money(page, 'en', retail, 'USD'));
  await expect(page.getByTestId('slow-movers')).toContainText(en('inventory.overview.slow.title', { days: 30 }));
  await expect(page.getByTestId('by-category')).toContainText('Coffee');
  // The "running out within N days" section was removed (2026-12-18).
  await expect(page.getByTestId('running-out')).toHaveCount(0);
  await expect(page.getByTestId('slow-movers').locator('.panel-count')).toHaveText('1'); // the decaf, unsold
  await expect(page.getByTestId('slow-movers')).toContainText(en('inventory.overview.slow.value', { value: await money(page, 'en', 80, 'USD') }));

  expect(problems).toEqual([]);
});
