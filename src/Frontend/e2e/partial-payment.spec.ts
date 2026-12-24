import { Browser, Page, expect, test } from '@playwright/test';
import { Session, apiContext, createStaff, registerTenant, seedCatalog, signInWithStorage } from './support/api';
import { Lang, tr } from './support/i18n';
import { watchConsole } from './support/scanner';
import { modal, rows } from './support/ui';

/**
 * Partial payment, in each language (docs/partial-payment-plan.md): the till's payment dialog has no
 * preset amounts, a payment below the total needs a registered customer and leaves the rest owed,
 * Sales filters what is owed and a cashier collects it, and the report sums what customers still owe.
 * (The API rules: PartialPaymentTests.) The seeded item is 120.00, untaxed.
 */

for (const lang of ['ar', 'en'] as Lang[]) {
  test.describe.serial(`partial payment in ${lang}`, () => {
    let browser: Browser;
    let owner: Session;
    let cashier: Session;
    let page: Page;
    let problems: string[];
    let stock: { variantId: string; storeId: string };
    let receiptNumber = '';
    const t = (key: string, params?: Record<string, string | number>) => tr(lang, key, params);
    const product = lang === 'ar' ? 'جاكيت جينز' : 'Denim Jacket';
    const sku = `PP-${lang.toUpperCase()}-1`;
    const customer = lang === 'ar' ? 'سلمى عادل' : 'Salma Adel';
    const phone = lang === 'ar' ? '01007770001' : '01007770002';

    test.beforeAll(async ({ browser: b }) => {
      browser = b;
      owner = await registerTenant({ lang, fullName: lang === 'ar' ? 'صاحب المحل' : 'Shop Owner' });
      await seedCatalog(owner, { category: lang === 'ar' ? 'ملابس' : 'Clothes', product, sku });
      const api = await apiContext(owner.token);
      stock = ((await (await api.get('inventory')).json()) as { data: { items: { variantId: string; storeId: string; onHand: number }[] } })
        .data.items.find(i => i.onHand > 0)!;
      const created = await api.post('customers', { data: { name: customer, phone } });
      expect(created.ok(), await created.text()).toBeTruthy();
      await api.dispose();
      cashier = await createStaff(owner, { role: 'Cashier', name: lang === 'ar' ? 'كريم حسن' : 'Karim Hassan', lang, storeId: stock.storeId });
    });

    test.beforeEach(async () => {
      page = await browser.newPage({ viewport: { width: 1440, height: 900 } });
      problems = watchConsole(page);
    });

    test.afterEach(async () => {
      expect(problems.filter(p => !p.includes('Failed to load resource'))).toEqual([]);
      await page.close();
    });

    test('the cashier takes part of the money from a registered customer', async () => {
      await signInWithStorage(page, cashier);
      await page.goto('/pos');
      const scanBar = page.getByPlaceholder(t('pos.scanPlaceholder'));
      await scanBar.pressSequentially(sku, { delay: 5 });
      await scanBar.press('Enter');
      await expect(page.locator('.cart-item').filter({ hasText: sku })).toBeVisible();

      await page.locator('.pay-btn').click();
      const pay = page.getByRole('dialog', { name: t('pos.payment') });
      // No 30 / 50 / 100 presets: the exact amount is the only shortcut.
      await expect(pay.locator('.quick-amt')).toHaveText([t('pos.exact')]);

      await pay.locator('.cash-input').fill('50');
      const note = pay.getByTestId('partial-note');
      await expect(note).toContainText('50.00');
      await expect(note.locator('.partial-owed')).toContainText('70.00');
      await expect(note).toContainText(t('pos.partial.needsCustomer'));
      await expect(pay.locator('.modal-complete')).toBeDisabled();

      await note.getByRole('button', { name: t('pos.partial.pickCustomer') }).click();
      const picker = page.getByRole('dialog', { name: t('pos.customer.pickTitle') });
      await picker.getByRole('searchbox').fill(phone);
      await picker.locator('.result', { hasText: customer }).click();
      await expect(picker).toHaveCount(0);
      await expect(note).toContainText(t('pos.partial.owedBy', { customer }));
      await expect(pay.locator('.cash-input')).toHaveValue('50');
      await pay.getByRole('button', { name: t('pos.partial.complete') }).click();

      const success = page.locator('.success-screen');
      await expect(success).toContainText(t('pos.success'));
      const receipt = success.locator('.receipt-print');
      for (const text of ['TOTAL', '120.00', 'Paid', '50.00', 'Balance due', '70.00']) {
        await expect(receipt).toContainText(text);
      }
      receiptNumber = (await success.locator('.success-order').innerText()).match(/\d+/)![0];
    });

    test('Sales shows the sale as partially paid, and the cashier collects the rest', async () => {
      await signInWithStorage(page, cashier);
      await page.goto('/sales');
      const filter = page.getByLabel(t('sales.paymentStatus.label'), { exact: true });
      await filter.selectOption('PartiallyPaid');
      await expect(rows(page)).toHaveCount(1);
      const row = rows(page).first();
      await expect(row).toContainText('#' + receiptNumber);
      await expect(row.getByTestId('partially-paid')).toContainText(t('sales.paymentStatus.PartiallyPaid'));
      await expect(row.getByTestId('partially-paid')).toContainText('70.00');

      await row.click();
      await expect(modal(page).getByTestId('balance-due')).toContainText('70.00');
      await modal(page).getByRole('button', { name: t('sales.collect.action') }).click();
      const form = modal(page).getByTestId('collect-form');
      await expect(form).toContainText(t('sales.collect.due', { customer }));
      // Too little cash: the amounts in the message are money, as everywhere else (NEW-06).
      await form.getByLabel(t('pos.amountTendered')).fill('50');
      await modal(page).locator('.collect-confirm').click();
      await expect(form.getByRole('alert')).toContainText('50.00');
      await expect(form.getByRole('alert')).toContainText('70.00');
      await form.getByLabel(t('pos.amountTendered')).fill('100');
      await expect(form.locator('.collect-change')).toContainText('30.00');
      await modal(page).locator('.collect-confirm').click();

      await expect(form).toHaveCount(0);
      await expect(modal(page).getByTestId('balance-due')).toHaveCount(0);
      await expect(modal(page).getByRole('button', { name: t('sales.collect.action') })).toHaveCount(0);
      await page.locator('.modal-close').click();
      await expect(page.getByText(t('sales.history.empty'))).toBeVisible();
      await filter.selectOption('Paid');
      await expect(rows(page).filter({ hasText: '#' + receiptNumber })).toHaveCount(1);
    });

    test('the report sums what customers still owe', async () => {
      // Another sale paid in part, rung up through the API: 20 of 120.00, so 100.00 owed.
      const api = await apiContext(owner.token);
      const customers = (await (await api.get(`customers?search=${encodeURIComponent(phone)}`)).json()) as { data: { items: { id: string }[] } };
      const sale = await api.post('pos/checkout', {
        data: {
          storeId: stock.storeId, customerId: customers.data.items[0].id, payLater: true,
          lines: [{ variantId: stock.variantId, quantity: 1 }], payments: [{ method: 'cash', amount: 20 }],
        },
      });
      expect(sale.ok(), await sale.text()).toBeTruthy();
      await api.dispose();

      await signInWithStorage(page, owner);
      await page.goto('/reports');
      await page.getByRole('button', { name: t('reports.periods.today'), exact: true }).click();
      const outstanding = page.getByTestId('outstanding-balance');
      await expect(outstanding).toContainText(t('reports.outstanding', { count: 1 }));
      await expect(outstanding).toContainText('100.00');
    });
  });
}
