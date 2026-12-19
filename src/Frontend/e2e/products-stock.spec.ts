import { APIRequestContext, Page, expect, test } from '@playwright/test';
import { apiContext, registerTenant, signInWithStorage } from './support/api';
import { LANGS, Lang, tr } from './support/i18n';
import { cell, rows } from './support/ui';
import { watchConsole } from './support/scanner';

/**
 * Products page: the table is paged by the server (50 a page), search and filters run over every
 * row in the database, and the stock badge uses the one rule the inventory page uses — each branch
 * against its own reorder point (default 15), an item never stocked at a branch out there. The old
 * "total under 10 = low" rule is gone. The seed holds more products than one page.
 */

const run = Date.now().toString(36);
const LOCALES: Record<Lang, string> = { en: 'en-US', ar: 'ar-EG-u-nu-latn' }; // as LocaleFormatService
const MAIN = 'الفرع الرئيسي';
const BRANCH = 'فرع المعادى';
const PRODUCTS = 55;
// Product, SKU, category, price, cost, margin (the owner sees cost), then stock.
const STOCK_COL = 6;

type Ok = <T>(p: ReturnType<APIRequestContext['get']>) => Promise<T>;
const okFor = (): Ok => async <T>(p: ReturnType<APIRequestContext['get']>): Promise<T> => {
  const r = await p;
  if (!r.ok()) throw new Error(`seed failed: ${r.status()} ${await r.text()}`);
  return ((await r.json()) as { data: T }).data;
};

const num = (page: Page, lang: Lang, value: number) =>
  page.evaluate(([locale, v]) => new Intl.NumberFormat(locale as string).format(v as number), [LOCALES[lang], value] as const);

for (const lang of LANGS) {
  test(`products (${lang}): paged by the server, stock status per branch as on the inventory page`, async ({ page }) => {
    test.setTimeout(180_000);
    const problems = watchConsole(page);
    const t = (key: string, params?: Record<string, string | number>) => tr(lang, key, params);

    // ---- Seed (Arabic data): 55 products. Main: the first at 5 (low), the second at 0 (out),
    // the rest at 20 (above 15). Branch: only the third, at 4 (low); the rest never stocked there.
    const session = await registerTenant({ lang, organizationName: `متجر المنتجات ${run} ${lang}`, storeName: MAIN, currencyCode: 'EGP' });
    const api = await apiContext(session.token);
    const ok = okFor();
    await ok(api.post('category', { data: { name: 'ملابس' } }));
    const skus = Array.from({ length: PRODUCTS }, (_, i) => `PRD-${run}-${lang}-${String(i + 1).padStart(2, '0')}`);
    for (const [i, sku] of skus.entries())
      await ok(api.post('product', { data: { name: `بنطلون ${String(i + 1).padStart(2, '0')}`, category: 'ملابس', sku, price: 100, cost: 40, status: 'active' } }));
    await ok(api.post('store', { data: { name: BRANCH, isWarehouse: false, isActive: true } }));
    const stores = (await ok<{ items: { id: string; name: string }[] }>(api.get('store'))).items;
    const main = stores.find(s => s.name === MAIN)!;
    const branch = stores.find(s => s.name === BRANCH)!;
    const variants = (await ok<{ items: { variantId: string; sku: string }[] }>(api.get(`inventory/stockable?storeId=${main.id}&pageSize=200`))).items;
    const adjust = (sku: string, storeId: string, quantityChange: number) =>
      ok(api.post('inventory/adjust', { data: { variantId: variants.find(v => v.sku === sku)!.variantId, storeId, quantityChange, reason: 'رصيد افتتاحي' } }));
    const [lowSku, outSku, branchLowSku] = skus;
    await adjust(lowSku, main.id, 5);
    await adjust(outSku, main.id, 3);
    await adjust(outSku, main.id, -3);
    for (const sku of skus.slice(2)) await adjust(sku, main.id, 20);
    await adjust(branchLowSku, branch.id, 4);
    await api.dispose();

    await signInWithStorage(page, session);
    await page.goto('/products');
    await expect(page.locator('html')).toHaveAttribute('dir', lang === 'ar' ? 'rtl' : 'ltr');

    // ---- One page of 50 on screen, the total counts all 55.
    const pager = page.getByTestId('pager-text');
    await expect(pager).toHaveText(t('reports.pageOf', { page: 1, pages: 2, total: await num(page, lang, PRODUCTS) }));
    await expect(rows(page)).toHaveCount(50);
    await page.getByRole('button', { name: t('sales.history.next') }).click();
    await expect(pager).toHaveText(t('reports.pageOf', { page: 2, pages: 2, total: await num(page, lang, PRODUCTS) }));
    await expect(rows(page)).toHaveCount(PRODUCTS - 50);

    // The search reaches a product that isn't on the page being shown.
    const search = page.getByPlaceholder(t('inventory.searchPlaceholder'));
    const row = async (sku: string) => {
      await search.fill(sku);
      await expect(rows(page)).toHaveCount(1);
      await expect(rows(page).first()).toContainText(sku);
      return rows(page).first();
    };
    await page.getByRole('button', { name: t('sales.history.previous') }).click();
    const last = await row(skus[PRODUCTS - 1]);
    await expect(pager).toHaveCount(0);

    // ---- Every branch: low as soon as one branch needs stock; out only when every branch is out.
    // 20 in total at the main store and never stocked at the branch → low (the old rule said "in stock").
    await expect(cell(last, STOCK_COL)).toContainText('20');
    await expect(cell(last, STOCK_COL)).toContainText(t('inventory.status.low'));
    await expect(last.getByTestId('stock-note')).toHaveText(t('products.storesNeedingStock', { count: await num(page, lang, 1), total: await num(page, lang, 2) }));

    const low = await row(lowSku);
    await expect(cell(low, STOCK_COL)).toContainText(t('inventory.status.low'));
    await expect(low.getByTestId('stock-note')).toHaveCount(0);   // both branches need it: the badge says it all
    const out = await row(outSku);
    await expect(cell(out, STOCK_COL)).toContainText(t('inventory.status.out'));

    // ---- One branch: exactly the inventory page's status at that branch, kept in the address.
    const picker = page.getByTestId('products-store');
    await picker.selectOption({ label: MAIN });
    await expect(page).toHaveURL(new RegExp(`store=${main.id}`));
    const atMain = await row(skus[PRODUCTS - 1]);
    await expect(cell(atMain, STOCK_COL)).toContainText(t('inventory.status.in-stock'));
    await expect(atMain.getByTestId('stock-note')).toHaveCount(0);
    await expect(cell(await row(lowSku), STOCK_COL)).toContainText(t('inventory.status.low'));
    await expect(cell(await row(outSku), STOCK_COL)).toContainText(t('inventory.status.out'));

    await picker.selectOption({ label: BRANCH });
    const atBranch = await row(branchLowSku);
    await expect(cell(atBranch, STOCK_COL)).toContainText('4');
    await expect(cell(atBranch, STOCK_COL)).toContainText(t('inventory.status.low'));
    const neverStocked = await row(skus[PRODUCTS - 1]);
    await expect(cell(neverStocked, STOCK_COL)).toContainText('0');
    await expect(cell(neverStocked, STOCK_COL)).toContainText(t('inventory.status.out'));

    // The inventory page, same branch, same item: same status.
    await page.goto(`/inventory?store=${branch.id}`);
    await page.getByPlaceholder(t('inventory.searchPlaceholder')).fill(branchLowSku);
    await expect(rows(page)).toHaveCount(1);
    await expect(cell(rows(page).first(), 5)).toContainText(t('inventory.status.low'));

    // Reloading the products page keeps the branch.
    await page.goto(`/products?store=${branch.id}`);
    await expect(picker).toHaveValue(branch.id);

    expect(problems).toEqual([]);
  });
}
