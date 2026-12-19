import { APIRequestContext, Browser, Page, expect, test } from '@playwright/test';
import { Session, apiContext, createStaff, registerTenant, signInWithStorage } from './support/api';
import { Lang, tr } from './support/i18n';
import { findUntranslated, watchConsole } from './support/scanner';
import { modal, rows } from './support/ui';

/**
 * Selling below cost, in each language with Arabic data: the Products page shows cost and margin,
 * marks an item priced below its cost and counts them (the server's count, which filters the list);
 * the product form, the till and a purchase order warn while it happens — and the cashier sees
 * neither the cost nor the warning. (The API side: BelowCostTests.)
 */

async function ok<T>(p: ReturnType<APIRequestContext['get']>): Promise<T> {
  const r = await p;
  if (!r.ok()) throw new Error(`seed failed: ${r.status()} ${await r.text()}`);
  return ((await r.json()) as { data: T }).data;
}

for (const lang of ['ar', 'en'] as Lang[]) {
  test.describe.serial(`below cost in ${lang}`, () => {
    const t = (key: string, params: Record<string, string | number> = {}) => tr(lang, key, params);
    const category = 'إكسسوارات';
    const losing = { name: 'شنطة جلد طبيعي', sku: `BC-${lang.toUpperCase()}-BAG` };
    const fine = { name: 'محفظة صغيرة', sku: `BC-${lang.toUpperCase()}-WAL` };
    const supplier = 'مورد الجلود';
    const org = `متجر الجلود ${Date.now().toString(36)}-${lang}`;
    const data = [org, 'صاحب المحل', 'كريم حسن', category, losing.name, losing.sku, fine.name, fine.sku, supplier, 'seed'];

    let browser: Browser;
    let owner: Session;
    let cashier: Session;
    let storeId: string;
    let page: Page;
    let problems: string[];

    test.beforeAll(async ({ browser: b }) => {
      browser = b;
      owner = await registerTenant({ lang, organizationName: org, fullName: 'صاحب المحل' });
      const api = await apiContext(owner.token);
      await ok(api.post('category', { data: { name: category } }));
      // The bag sells for 50 and cost 80; the wallet sells for 120 and cost 50.
      await ok(api.post('product', { data: { name: losing.name, category, sku: losing.sku, price: 50, cost: 80, status: 'active' } }));
      await ok(api.post('product', { data: { name: fine.name, category, sku: fine.sku, price: 120, cost: 50, status: 'active' } }));
      await ok(api.post('suppliers', { data: { name: supplier } }));
      storeId = (await ok<{ items: { id: string }[] }>(api.get('store'))).items[0].id;
      const stockable = await ok<{ items: { variantId: string }[] }>(api.get(`inventory/stockable?storeId=${storeId}`));
      for (const item of stockable.items)
        await ok(api.post('inventory/adjust', { data: { variantId: item.variantId, storeId, quantityChange: 20, reason: 'seed' } }));
      await api.dispose();
      cashier = await createStaff(owner, { role: 'Cashier', name: 'كريم حسن', lang, storeId });
    });

    test.beforeEach(async () => {
      page = await browser.newPage({ viewport: { width: 1440, height: 900 } });
      problems = watchConsole(page);
    });

    test.afterEach(async () => {
      expect(problems.filter(p => !p.includes('Failed to load resource'))).toEqual([]);
      await page.close();
    });

    test('the Products page shows cost and margin, and filters the items below cost', async () => {
      await signInWithStorage(page, owner);
      await page.goto('/products');
      await expect(page.locator('.data-table thead')).toContainText(t('fields.cost'));
      await expect(page.locator('.data-table thead')).toContainText(t('products.margin'));
      await expect(rows(page)).toHaveCount(2);

      const bag = rows(page).filter({ hasText: losing.sku });
      await expect(bag.getByTestId('below-cost-badge')).toHaveText(t('products.belowCost.badge'));
      await expect(bag.getByTestId('product-cost')).toContainText('80.00');
      // (50 − 80) ÷ 50 = −60 %.
      await expect(bag.getByTestId('product-margin')).toContainText('60');
      await expect(bag.getByTestId('product-margin')).toHaveClass(/margin-negative/);
      const wallet = rows(page).filter({ hasText: fine.sku });
      await expect(wallet.getByTestId('below-cost-badge')).toHaveCount(0);
      await expect(wallet.getByTestId('product-cost')).toContainText('50.00');

      const toggle = page.getByTestId('below-cost-toggle');
      await expect(toggle).toHaveText(t('products.belowCost.count', { count: 1 }));
      expect(await findUntranslated(page, lang, { data })).toEqual([]);

      await toggle.click();
      await expect(toggle).toHaveAttribute('aria-pressed', 'true');
      await expect(rows(page)).toHaveCount(1);
      await expect(rows(page).first()).toContainText(losing.name);
      await toggle.click();
      await expect(rows(page)).toHaveCount(2);
    });

    test('the product form warns while a price is below its cost, and still saves', async () => {
      await signInWithStorage(page, owner);
      await page.goto('/products');
      await rows(page).filter({ hasText: fine.sku }).getByRole('button', { name: t('common.edit') }).click();
      const dialog = modal(page);
      const price = dialog.locator('.variant-input[type=number]').nth(1);
      await expect(price).toHaveValue('120');
      await expect(dialog.getByTestId('variants-below-cost')).toHaveCount(0);

      await price.fill('40');
      const warning = dialog.getByTestId('variants-below-cost');
      await expect(warning).toHaveText(t('products.belowCost.variantWarning', { count: 1, skus: fine.sku }));
      await expect(price).toHaveClass(/input-below-cost/);
      expect(await findUntranslated(page, lang, { data })).toEqual([]);

      // A warning, not a block: it saves, and the list then marks it too.
      await dialog.getByRole('button', { name: t('products.save'), exact: true }).click();
      await expect(dialog).toHaveCount(0);
      await expect(rows(page).filter({ hasText: fine.sku }).getByTestId('below-cost-badge')).toBeVisible();
      await expect(page.getByTestId('below-cost-toggle')).toHaveText(t('products.belowCost.count', { count: 2 }));

      // Put it back for the tests after this one.
      await rows(page).filter({ hasText: fine.sku }).getByRole('button', { name: t('common.edit') }).click();
      await modal(page).locator('.variant-input[type=number]').nth(1).fill('120');
      await expect(modal(page).getByTestId('variants-below-cost')).toHaveCount(0);
      await modal(page).getByRole('button', { name: t('products.save'), exact: true }).click();
      await expect(modal(page)).toHaveCount(0);
      await expect(page.getByTestId('below-cost-toggle')).toHaveText(t('products.belowCost.count', { count: 1 }));
    });

    test('a new product warns on its default price below its default cost', async () => {
      await signInWithStorage(page, owner);
      await page.goto('/products');
      await page.getByRole('button', { name: t('products.add') }).click();
      const dialog = modal(page);
      await dialog.locator('#product-price').fill('30');
      await dialog.locator('#product-cost').fill('45');
      await expect(dialog.getByTestId('default-below-cost')).toHaveText(t('products.belowCost.formWarning'));
      await dialog.locator('#product-price').fill('60');
      await expect(dialog.getByTestId('default-below-cost')).toHaveCount(0);
    });

    test('the till warns the owner on a line that sells below cost', async () => {
      await signInWithStorage(page, owner);
      await page.goto('/pos');
      const scanBar = page.getByPlaceholder(t('pos.scanPlaceholder'));
      for (const sku of [losing.sku, fine.sku]) {
        await scanBar.pressSequentially(sku, { delay: 5 });
        await scanBar.press('Enter');
        await expect(page.locator('.cart-item').filter({ hasText: sku })).toBeVisible();
      }
      const bagLine = page.locator('.cart-item').filter({ hasText: losing.sku });
      await expect(bagLine.getByTestId('cart-below-cost')).toBeVisible();
      await expect(bagLine.getByTestId('cart-below-cost')).toContainText('80.00');
      const walletLine = page.locator('.cart-item').filter({ hasText: fine.sku });
      await expect(walletLine.getByTestId('cart-below-cost')).toHaveCount(0);
      expect(await findUntranslated(page, lang, { data })).toEqual([]);

      // A discount that takes the wallet under its cost of 50 (120 less 70% = 36) warns too.
      await walletLine.locator('.discount-btn').click();
      const discount = page.getByRole('dialog', { name: t('pos.discount.lineTitle', { name: fine.name }) });
      await discount.locator('#discount-value').fill('70');
      await discount.getByRole('button', { name: t('pos.discount.apply') }).click();
      await expect(discount).toHaveCount(0);
      await expect(walletLine.getByTestId('cart-below-cost')).toBeVisible();
    });

    test('the cashier gets no cost and no warning at the till', async () => {
      const api = await apiContext(cashier.token);
      const item = await ok<{ cost?: number | null }>(api.get(`pos/items/scan?storeId=${storeId}&code=${encodeURIComponent(losing.sku)}`));
      expect(item.cost ?? null).toBeNull();
      await api.dispose();

      await signInWithStorage(page, cashier);
      await page.goto('/pos');
      const scanBar = page.getByPlaceholder(t('pos.scanPlaceholder'));
      await scanBar.pressSequentially(losing.sku, { delay: 5 });
      await scanBar.press('Enter');
      const line = page.locator('.cart-item').filter({ hasText: losing.sku });
      await expect(line).toBeVisible();
      await expect(line.getByTestId('cart-below-cost')).toHaveCount(0);
      await expect(page.getByText('80.00')).toHaveCount(0);
    });

    test('a purchase order warns when it buys above the selling price', async () => {
      await signInWithStorage(page, owner);
      await page.goto('/purchases/new');
      await page.locator('#po-supplier').selectOption({ label: supplier });
      await page.locator('#po-store').selectOption({ index: 1 });
      await page.locator('.picker input').fill(fine.sku);
      await page.locator('.picker-item').first().click();
      const cost = page.locator('input.cost').first();
      const warning = page.getByTestId(`cost-warning-${fine.sku}`);
      await cost.fill('100');
      await expect(warning).toHaveCount(0);
      // The wallet sells for 120: buying at 130 is above it.
      await cost.fill('130');
      await expect(warning).toHaveText(t('purchases.belowCostWarning'));
      expect(await findUntranslated(page, lang, { data })).toEqual([]);
    });
  });
}
