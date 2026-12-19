import { APIRequestContext, Browser, Page, expect, test } from '@playwright/test';
import { Session, apiContext, createStaff, registerTenant, seedCatalog, signInWithStorage } from './support/api';
import { Lang, tr } from './support/i18n';
import { findUntranslated, watchConsole } from './support/scanner';

/**
 * The cashier report, in each language (docs/cashier-report-plan.md). A sale counts for who rang it
 * up, money for who took it (a balance collected later counts for the collector, on that day), a
 * void only as a void. The owner sees every cashier with totals from the server; a cashier opens
 * Reports to their own figures only. (The API rules: CashierReportTests.) The seeded item is 120.00, untaxed.
 */

for (const lang of ['ar', 'en'] as Lang[]) {
  test.describe.serial(`cashier report in ${lang}`, () => {
    let browser: Browser;
    let owner: Session;
    let cashier: Session;
    let page: Page;
    let problems: string[];
    const t = (key: string, params?: Record<string, string | number>) => tr(lang, key, params);
    const cashierName = lang === 'ar' ? 'كريم حسن' : 'Karim Hassan';
    const customer = lang === 'ar' ? 'سلمى عادل' : 'Salma Adel';

    async function ok<T>(response: Promise<{ ok(): boolean; text(): Promise<string>; json(): Promise<unknown> }>): Promise<T> {
      const r = await response;
      expect(r.ok(), await r.text()).toBeTruthy();
      return ((await r.json()) as { data: T }).data;
    }

    const sell = (api: APIRequestContext, stock: { variantId: string; storeId: string }, method: string, amount: number,
      extra: Record<string, unknown> = {}) =>
      ok<{ id: string }>(api.post('pos/checkout', {
        data: { storeId: stock.storeId, lines: [{ variantId: stock.variantId, quantity: 1 }], payments: [{ method, amount }], ...extra },
      }));

    test.beforeAll(async ({ browser: b }) => {
      browser = b;
      // The organization's name shows in the top bar, so the Arabic run names it in Arabic (data in the page's language).
      const run = Math.random().toString(36).slice(2, 8);
      owner = await registerTenant({
        lang, fullName: lang === 'ar' ? 'صاحب المحل' : 'Shop Owner',
        organizationName: lang === 'ar' ? `متجر الكاشيرية ${run}` : `Cashier Shop ${run}`,
      });
      await seedCatalog(owner, { category: lang === 'ar' ? 'ملابس' : 'Clothes', product: lang === 'ar' ? 'جاكيت جينز' : 'Denim Jacket', sku: `CR-${lang.toUpperCase()}-1` });
      const admin = await apiContext(owner.token);
      const stock = ((await (await admin.get('inventory')).json()) as { data: { items: { variantId: string; storeId: string; onHand: number }[] } })
        .data.items.find(i => i.onHand > 0)!;
      const buyer = await ok<{ id: string }>(admin.post('customers', { data: { name: customer, phone: lang === 'ar' ? '01008880001' : '01008880002' } }));
      cashier = await createStaff(owner, { role: 'Cashier', name: cashierName, lang, storeId: stock.storeId });

      // The cashier: 120 cash, 120 card, 120 paid 50 cash (70 owed).
      const till = await apiContext(cashier.token);
      await sell(till, stock, 'cash', 120);
      await sell(till, stock, 'card', 120);
      const partial = await sell(till, stock, 'cash', 50, { customerId: buyer.id, payLater: true });
      await till.dispose();

      // The owner collects the 70 by card, and sells one that is voided.
      await ok(admin.post(`pos/orders/${partial.id}/collect`, { data: { method: 'card' } }));
      const voided = await sell(admin, stock, 'cash', 120);
      await ok(admin.post(`pos/orders/${voided.id}/void`, { data: { reason: lang === 'ar' ? 'صنف خطأ' : 'Wrong item' } }));
      await admin.dispose();
    });

    test.beforeEach(async () => {
      page = await browser.newPage({ viewport: { width: 1440, height: 900 } });
      problems = watchConsole(page);
    });

    test.afterEach(async () => {
      expect(problems.filter(p => !p.includes('Failed to load resource'))).toEqual([]);
      await page.close();
    });

    async function openCashierTab() {
      await page.goto('/reports');
      await page.getByRole('tab', { name: t('reports.tabs.cashiers') }).click();
      await page.getByRole('button', { name: t('reports.periods.today'), exact: true }).click();
      await expect(page.getByTestId('cashier-rows').locator('tbody tr').first()).toBeVisible();
    }

    test('the owner sees every cashier, with totals from the server', async () => {
      await signInWithStorage(page, owner);
      await openCashierTab();

      await expect(page.getByTestId('cashiers-net-sales')).toContainText('360.00');
      await expect(page.getByTestId('cashiers-net-sales').locator('..')).toContainText(t('reports.cashiers.kpi.salesBy', { sales: 3, cashiers: 2 }));
      await expect(page.getByTestId('cashiers-expected-cash')).toContainText('170.00');
      await expect(page.getByTestId('cashiers-collected')).toContainText('70.00');
      await expect(page.getByTestId('cashiers-outstanding')).toHaveText(/(^|[^\d.,])0\.00/);
      await expect(page.getByTestId('cashiers-card')).toContainText('190.00');
      await expect(page.getByTestId('cashiers-voids')).toHaveText('1');
      await expect(page.getByTestId('cashiers-own-only')).toHaveCount(0);

      // Highest net sales first: the cashier, then the owner (a void and a collection).
      const rows = page.getByTestId('cashier-rows').locator('tbody tr[data-cashier]');
      await expect(rows).toHaveCount(2);
      const mine = rows.first();
      await expect(mine).toHaveAttribute('data-cashier', cashierName);
      await expect(mine).toContainText('360.00');

      await mine.getByRole('button', { name: cashierName }).click();
      await expect(mine.getByRole('button', { name: cashierName })).toHaveAttribute('aria-expanded', 'true');
      const details = page.getByTestId('cashier-details');
      await expect(details.getByTestId('detail-expected-cash')).toContainText('170.00');
      await expect(details).toContainText(t('reports.cashiers.figures.voids'));

      await rows.nth(1).getByRole('button').click();
      await expect(page.getByTestId('cashier-details').getByTestId('detail-voids')).toContainText('120.00');

      expect(await findUntranslated(page, lang, { data: [cashierName, customer] })).toEqual([]);
    });

    test('a cashier opens Reports to their own figures only', async () => {
      await signInWithStorage(page, cashier);
      await page.goto('/reports');
      await expect(page).toHaveURL(/\/reports$/);
      await expect(page.getByRole('tab')).toHaveText([t('reports.tabs.cashiers')]);
      await page.getByRole('button', { name: t('reports.periods.today'), exact: true }).click();
      await expect(page.getByTestId('cashiers-own-only')).toHaveText(t('reports.cashiers.ownOnly'));

      const rows = page.getByTestId('cashier-rows').locator('tbody tr[data-cashier]');
      await expect(rows).toHaveCount(1);
      await expect(rows.first()).toHaveAttribute('data-cashier', cashierName);
      await expect(page.getByTestId('cashiers-net-sales')).toContainText('360.00');
      // Their own drawer: 120 + 50 cash; the 70 the owner collected isn't theirs.
      await expect(page.getByTestId('cashiers-expected-cash')).toContainText('170.00');
      await expect(page.getByTestId('cashiers-collected')).toHaveText(/(^|[^\d.,])0\.00/);
    });
  });
}
