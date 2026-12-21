import { randomUUID } from 'node:crypto';
import { Browser, Page, expect, test } from '@playwright/test';
import { Session, apiContext, createStaff, registerTenant, seedCatalog, signInWithStorage } from './support/api';
import { Lang, tr } from './support/i18n';
import { watchConsole } from './support/scanner';
import { modal, rows } from './support/ui';

/**
 * RBAC phase 4, in each language: what a role may do inside a screen it opens. The cashier's
 * manual discount is held to the limit in Settings → Discounts, they sell at their own branch and
 * see their own sales, and an offline sale they weren't allowed to make reaches a manager as
 * "needs review". (The API enforces all of it: CashierLimitsTests.)
 */

for (const lang of ['ar', 'en'] as Lang[]) {
  test.describe.serial(`cashier limits in ${lang}`, () => {
    let browser: Browser;
    let owner: Session;
    let cashier: Session;
    let page: Page;
    let problems: string[];
    let stock: { variantId: string; storeId: string };
    let ownerReceipt: string;
    const product = lang === 'ar' ? 'قميص كتان' : 'Linen Shirt';
    const sku = `CL-${lang.toUpperCase()}-1`;

    test.beforeAll(async ({ browser: b }) => {
      browser = b;
      owner = await registerTenant({ lang, fullName: lang === 'ar' ? 'صاحب المحل' : 'Shop Owner' });
      // A second branch too (the seed adds a warehouse), so the till would offer a branch picker.
      await seedCatalog(owner, { category: lang === 'ar' ? 'ملابس' : 'Clothes', product, sku });
      const api = await apiContext(owner.token);
      stock = ((await (await api.get('inventory')).json()) as { data: { items: { variantId: string; storeId: string; onHand: number }[] } })
        .data.items.find(i => i.onHand > 0)!;
      const sale = await api.post('pos/checkout', {
        data: { storeId: stock.storeId, lines: [{ variantId: stock.variantId, quantity: 1 }], payments: [{ method: 'cash', amount: 120 }] },
      });
      expect(sale.ok(), await sale.text()).toBeTruthy();
      ownerReceipt = ((await sale.json()) as { data: { number: string } }).data.number;
      await api.dispose();
      cashier = await createStaff(owner, { role: 'Cashier', name: lang === 'ar' ? 'كريم حسن' : 'Karim Hassan', lang, storeId: stock.storeId });
    });

    test.beforeEach(async () => {
      page = await browser.newPage({ viewport: { width: 1440, height: 900 } });
      problems = watchConsole(page);
    });

    test.afterEach(async () => {
      // A refused checkout or discount is expected here only as the API's coded 4xx.
      expect(problems.filter(p => !p.includes('Failed to load resource'))).toEqual([]);
      await page.close();
    });

    test('the cashier sells at their own branch, with a discount up to the limit', async () => {
      await signInWithStorage(page, cashier);
      await page.goto('/pos');
      // Tied to one branch: no branch picker.
      await expect(page.locator('.store-select')).toHaveCount(0);

      const scanBar = page.getByPlaceholder(tr(lang, 'pos.scanPlaceholder'));
      await scanBar.pressSequentially(sku, { delay: 5 });
      await scanBar.press('Enter');
      const line = page.locator('.cart-item').filter({ hasText: sku });
      await expect(line).toBeVisible();

      await line.locator('.discount-btn').click();
      const dialog = page.getByRole('dialog', { name: tr(lang, 'pos.discount.lineTitle', { name: product }) });
      await expect(dialog.getByTestId('discount-limit')).toContainText('10');
      await dialog.locator('#discount-value').fill('20');
      await dialog.getByRole('button', { name: tr(lang, 'pos.discount.apply') }).click();
      await expect(dialog.getByRole('alert')).toHaveText(tr(lang, 'errors.DISCOUNT.ABOVE_LIMIT', { max: 10 }));
      await dialog.locator('#discount-value').fill('10');
      await dialog.getByRole('button', { name: tr(lang, 'pos.discount.apply') }).click();
      await expect(dialog).toHaveCount(0);
      // 120 less 10% = 108.00.
      await expect(line.locator('.cart-item-price')).toContainText('108.00');

      await page.locator('.pay-btn').click();
      const pay = page.getByRole('dialog', { name: tr(lang, 'pos.payment') });
      await pay.getByRole('button', { name: tr(lang, 'pos.exact') }).click();
      await pay.getByRole('button', { name: tr(lang, 'pos.completeSale') }).click();
      await expect(page.locator('.success-screen')).toBeVisible();
    });

    test('the cashier sees their own sales, and finds another by its receipt number', async () => {
      await signInWithStorage(page, cashier);
      await page.goto('/sales');
      await page.getByRole('button', { name: tr(lang, 'sales.history.periods.all') }).click();
      await expect(page.getByText(tr(lang, 'sales.history.ownSalesOnly'))).toBeVisible();
      await expect(rows(page)).toHaveCount(1);
      await expect(rows(page).first()).toContainText(lang === 'ar' ? 'كريم حسن' : 'Karim Hassan');
      // No review filter for a cashier.
      await expect(page.getByRole('button', { name: tr(lang, 'sales.review.filter') })).toHaveCount(0);

      await page.getByPlaceholder(tr(lang, 'sales.history.searchPlaceholder')).fill('#' + ownerReceipt);
      await expect(rows(page)).toHaveCount(1);
      await expect(rows(page).first()).toContainText('#' + ownerReceipt);
    });

    test('the cashier takes a return back to their own branch only', async () => {
      await signInWithStorage(page, cashier);
      await page.goto('/sales');
      await page.getByRole('button', { name: tr(lang, 'sales.history.periods.all') }).click();
      await rows(page).filter({ hasText: lang === 'ar' ? 'كريم حسن' : 'Karim Hassan' }).first().click();
      await page.getByRole('button', { name: tr(lang, 'sales.history.returnItems') }).click();
      const wizard = page.locator('.return-wizard');
      await wizard.getByLabel(tr(lang, 'returns.wizard.returnQtyFor', { product })).fill('1');
      await wizard.getByRole('button', { name: tr(lang, 'returns.wizard.continue') }).click();
      // The shop has a second branch (a warehouse), but the cashier is offered their own only.
      const back = wizard.getByLabel(tr(lang, 'returns.wizard.returnStore'));
      await expect(back.locator('option')).toHaveCount(1);
      await expect(back).toHaveValue(stock.storeId);
    });

    test('the owner raises the limit in Settings → Discounts', async () => {
      await signInWithStorage(page, owner);
      await page.goto('/settings');
      await page.locator('.settings-nav-item', { hasText: tr(lang, 'settings.sections.discounts') }).click();
      const input = page.getByLabel(tr(lang, 'settings.discounts.maxManual'));
      await expect(input).toHaveValue('10');
      await input.fill('100');
      await page.locator('app-discount-settings').getByRole('button', { name: tr(lang, 'common.save'), exact: true }).click();
      await expect(page.locator('app-discount-settings').getByRole('alert')).toHaveText(tr(lang, 'errors.DISCOUNT.LIMIT_INVALID', { max: 100 }));
      await input.fill('25');
      await page.locator('app-discount-settings').getByRole('button', { name: tr(lang, 'common.save'), exact: true }).click();
      await expect(page.getByText(tr(lang, 'settings.discounts.saved'))).toBeVisible();

      const api = await apiContext(cashier.token);
      const settings = ((await (await api.get('pos/settings')).json()) as { data: { maxManualDiscountPercent: number } }).data;
      expect(settings.maxManualDiscountPercent).toBe(25);
      await api.dispose();
    });

    test('a manager reviews an offline sale the cashier wasn\'t allowed to make', async () => {
      // The till sent a sale it rang up offline: 48 off 120 by hand, above the 25% limit.
      const api = await apiContext(cashier.token);
      const synced = await api.post('pos/sync', {
        data: {
          sales: [{
            id: randomUUID(), storeId: stock.storeId, transactionDateTime: new Date(Date.now() - 60_000).toISOString(),
            lines: [{ variantId: stock.variantId, quantity: 1, unitPrice: 120, taxRatePercent: 0,
              discounts: [{ source: 'line', kind: 'amount', value: 48, amount: 48 }] }],
            payments: [{ method: 'cash', amount: 72 }],
          }],
        },
      });
      expect(synced.ok(), await synced.text()).toBeTruthy();
      const result = ((await synced.json()) as { data: { results: { status: string; number: string; reviewReasons: string[] }[] } }).data.results[0];
      expect(result.status).toBe('synced');
      expect(result.reviewReasons).toEqual(['discount-above-limit']);
      await api.dispose();

      const manager = await createStaff(owner, { role: 'Manager', name: lang === 'ar' ? 'منى سمير' : 'Mona Samir', lang });
      await signInWithStorage(page, manager);
      await page.goto('/sales');
      await page.getByRole('button', { name: tr(lang, 'sales.review.filter') }).click();
      await expect(rows(page)).toHaveCount(1);
      await expect(rows(page).first()).toContainText('#' + result.number);
      await expect(rows(page).first().getByTestId('needs-review')).toHaveText(tr(lang, 'sales.review.badge'));

      await rows(page).first().click();
      const banner = modal(page).getByTestId('review-banner');
      await expect(banner).toContainText(tr(lang, 'sales.review.title'));
      await expect(banner).toContainText(tr(lang, 'sales.review.reasons.discount-above-limit'));
      await page.getByRole('button', { name: tr(lang, 'sales.review.markReviewed') }).click();
      await expect(banner).toContainText(tr(lang, 'sales.review.doneTitle'));
      await expect(banner).toContainText(lang === 'ar' ? 'منى سمير' : 'Mona Samir');
      await expect(page.getByRole('button', { name: tr(lang, 'sales.review.markReviewed') })).toHaveCount(0);
    });
  });
}
