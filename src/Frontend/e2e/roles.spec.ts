import { Browser, Page, expect, test } from '@playwright/test';
import { Session, apiContext, createStaff, registerTenant, seedCatalog, signInWithStorage } from './support/api';
import { Lang, tr } from './support/i18n';
import { watchConsole } from './support/scanner';
import { modal, rows } from './support/ui';

/**
 * RBAC phase 3, in each language: the app follows the role. The sidebar lists only the screens
 * the role opens, the start page and a typed address land on an allowed screen, and buttons the
 * role can't use aren't shown. (The API refuses them anyway: RbacTests.)
 */

const nav = (page: Page) => page.locator('.sidebar .nav-item');
const navLabels = async (page: Page) => (await nav(page).allInnerTexts()).map(t => t.trim());

for (const lang of ['ar', 'en'] as Lang[]) {
  test.describe.serial(`roles in ${lang}`, () => {
    let browser: Browser;
    let owner: Session;
    let page: Page;
    let problems: string[];
    /** The branch the catalog seed stocked, and the item there. */
    let stock: { variantId: string; storeId: string };
    const product = lang === 'ar' ? 'قميص كتان' : 'Linen Shirt';
    const labels = (keys: string[]) => keys.map(k => tr(lang, 'nav.' + k));

    test.beforeAll(async ({ browser: b }) => {
      browser = b;
      owner = await registerTenant({ lang, fullName: lang === 'ar' ? 'صاحب المحل' : 'Shop Owner' });
      await seedCatalog(owner, { category: lang === 'ar' ? 'ملابس' : 'Clothes', product, sku: `RL-${lang.toUpperCase()}-1` });
      // One sale, so the sales screen has something to open.
      const api = await apiContext(owner.token);
      // The stock row the catalog seed filled (whichever branch it is).
      stock = ((await (await api.get('inventory')).json()) as { data: { items: { variantId: string; storeId: string; onHand: number }[] } })
        .data.items.find(i => i.onHand > 0)!;
      const sale = await api.post('pos/checkout', {
        data: { storeId: stock.storeId, lines: [{ variantId: stock.variantId, quantity: 1 }], payments: [{ method: 'cash', amount: 120 }] },
      });
      expect(sale.ok(), await sale.text()).toBeTruthy();
      await api.dispose();
    });

    test.beforeEach(async () => {
      page = await browser.newPage({ viewport: { width: 1440, height: 900 } });
      problems = watchConsole(page);
    });

    test.afterEach(async () => {
      expect(problems.filter(p => !p.includes('Failed to load resource'))).toEqual([]);
      await page.close();
    });

    test('a cashier sees the till, sales, stock, customers, their own report and returns only', async () => {
      const cashier = await createStaff(owner, { role: 'Cashier', name: 'كريم حسن', lang, storeId: stock.storeId });
      // The cashier's own sale: the sales screen lists only theirs.
      const api = await apiContext(cashier.token);
      const sale = await api.post('pos/checkout', {
        data: { storeId: stock.storeId, lines: [{ variantId: stock.variantId, quantity: 1 }], payments: [{ method: 'cash', amount: 120 }] },
      });
      expect(sale.ok(), await sale.text()).toBeTruthy();
      await api.dispose();
      await signInWithStorage(page, cashier);

      // The start page is the till, and a typed address of another screen lands there too.
      await page.goto('/');
      await expect(page).toHaveURL(/\/pos$/);
      expect(await navLabels(page)).toEqual(labels(['pos', 'sales', 'inventory', 'customers', 'reports', 'returns']));
      for (const screen of ['/dashboard', '/users', '/expenses', '/settings']) {
        await page.goto(screen);
        await expect(page, screen).toHaveURL(/\/pos$/);
      }

      // Reports: their own cashier report only.
      await page.goto('/reports');
      await expect(page.getByRole('tab')).toHaveText([tr(lang, 'reports.tabs.cashiers')]);

      // Stock: look only.
      await page.goto('/inventory');
      await expect(rows(page).first()).toBeVisible();
      await expect(page.getByRole('button', { name: tr(lang, 'inventory.transferHistory'), exact: true })).toBeVisible();
      for (const key of ['inventory.addItem', 'inventory.adjustStock', 'inventory.transferStock', 'inventory.adjust', 'inventory.transfer'])
        await expect(page.getByRole('button', { name: tr(lang, key), exact: true }), key).toHaveCount(0);
      await expect(page.locator('.reorder-btn')).toHaveCount(0);

      // A sale: take a return, but no void.
      await page.goto('/sales');
      await expect(page.getByText(tr(lang, 'sales.history.ownSalesOnly'))).toBeVisible();
      await expect(rows(page)).toHaveCount(1);
      await rows(page).first().click();
      await expect(modal(page)).toContainText(product);
      await expect(page.getByRole('button', { name: tr(lang, 'sales.history.returnItems') })).toBeVisible();
      await expect(page.getByRole('button', { name: tr(lang, 'sales.void.action') })).toHaveCount(0);
    });

    test('a manager runs the shop but sees no profit, expenses, branches or settings', async () => {
      const manager = await createStaff(owner, { role: 'Manager', name: 'منى سمير', lang });
      await signInWithStorage(page, manager);

      await page.goto('/');
      await expect(page).toHaveURL(/\/dashboard$/);
      const shown = await navLabels(page);
      for (const key of ['dashboard', 'pos', 'sales', 'products', 'inventory', 'reports', 'purchases', 'suppliers', 'users'])
        expect(shown, key).toContain(tr(lang, 'nav.' + key));
      for (const key of ['expenses', 'stores', 'settings'])
        expect(shown, key).not.toContain(tr(lang, 'nav.' + key));
      await page.goto('/expenses');
      await expect(page).toHaveURL(/\/dashboard$/);

      // Reports: sales figures only.
      await page.goto('/reports');
      await expect(page.getByRole('tab')).toHaveText([tr(lang, 'reports.tabs.sales'), tr(lang, 'reports.tabs.products'), tr(lang, 'reports.tabs.cashiers')]);

      // The manager may void a sale.
      await page.goto('/sales');
      await rows(page).first().click();
      await expect(page.getByRole('button', { name: tr(lang, 'sales.void.action') })).toBeVisible();

      // Users: cashiers only.
      await page.goto('/users');
      await page.getByRole('button', { name: tr(lang, 'users.add') }).click();
      await expect(modal(page).locator('.role-option:has(input[value="Cashier"]) input')).toBeEnabled();
      await expect(modal(page).locator('.role-option:has(input[value="Manager"]) input')).toBeDisabled();
      await expect(modal(page).locator('.role-option:has(input[value="Admin"]) input')).toBeDisabled();
      await expect(modal(page)).toContainText(tr(lang, 'users.form.managerHint'));
    });

    test('the owner keeps every screen', async () => {
      await signInWithStorage(page, owner);
      await page.goto('/');
      await expect(page).toHaveURL(/\/dashboard$/);
      await expect(nav(page)).toHaveCount(16);
      await page.goto('/reports');
      await expect(page.getByRole('tab')).toHaveCount(6);
    });
  });
}
