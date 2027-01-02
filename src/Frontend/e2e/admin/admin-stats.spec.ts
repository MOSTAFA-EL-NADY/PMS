import { Page, expect, test } from '@playwright/test';
import { Session, apiContext, registerTenant, seedCatalog } from '../support/api';
import { E2eAdmin, e2eAdmin } from './admin-account';
import { nextCode } from './totp';

/**
 * The panel's statistics (PR A5). A new shop (Arabic data) sells three items; the home page shows
 * where every shop stands, what came in and what waits, the new-shops chart and the busiest shops,
 * all from the server; each shop-state card opens the Shops list filtered to it. The shop's Overview
 * tab shows its own sales against the days before. English and Arabic, right to left.
 */
test.describe.configure({ mode: 'serial' });

const RAW_KEY = /\b(?:app|language|common|pager|shell|home|account|fields|errors|tenants|tenantStats|tenantUsers|roles|timeline|notes|userSearch|subscription|plans|platformSettings|payments)\.[A-Za-z_.]+\b/;
const tag = Date.now().toString(36);
const shopName = `بقالة الأرقام ${tag}`;
const PRICE = 120;
const SALES = 3;

let admin: E2eAdmin;
let page: Page;
let owner: Session;

async function expectTranslated(p: Page): Promise<void> {
  await expect(p.locator('h1')).toHaveCount(1);
  expect(await p.locator('body').innerText(), 'a translation key is showing').not.toMatch(RAW_KEY);
}

function menuLink(name: string) {
  return page.getByRole('navigation', { name: /Admin menu|قائمة/ }).getByRole('link', { name, exact: true });
}

/** The figure's number, digits only ("1,234" → 1234). */
async function numberIn(testId: string): Promise<number> {
  return Number((await page.getByTestId(testId).locator('.figure-value').innerText()).replace(/[^\d]/g, ''));
}

test.beforeAll(async ({ browser }) => {
  admin = e2eAdmin('stats');
  owner = await registerTenant({ lang: 'en', organizationName: shopName, fullName: 'صاحب البقالة' });
  await seedCatalog(owner, { category: 'بقالة', product: 'أرز مصري', sku: `ST-${tag}` });
  const api = await apiContext(owner.token);
  const stock = ((await (await api.get('inventory')).json()) as { data: { items: { variantId: string; storeId: string; onHand: number }[] } })
    .data.items.find(i => i.onHand > 0)!;
  for (let i = 0; i < SALES; i++) {
    const r = await api.post('pos/checkout', {
      data: { storeId: stock.storeId, lines: [{ variantId: stock.variantId, quantity: 1 }], payments: [{ method: 'cash', amount: PRICE }] },
    });
    expect(r.ok(), await r.text()).toBeTruthy();
  }
  await api.dispose();

  const context = await browser.newContext({ ignoreHTTPSErrors: true });
  page = await context.newPage();
  await page.addInitScript(() => { if (!localStorage.getItem('pms_admin_lang')) localStorage.setItem('pms_admin_lang', 'en'); });
  await page.goto('/sign-in');
  await page.locator('#email').fill(admin.email);
  await page.locator('#password').fill(admin.password);
  await page.locator('form button[type="submit"]').click();
  await expect(page).toHaveURL(/\/two-factor\/setup$/);
  const secret = (await page.getByTestId('manual-key').innerText()).replace(/\s/g, '');
  await page.locator('#code').pressSequentially((await nextCode(secret, null)).code);
  await expect(page).toHaveURL(/\/home$/);
});

test.afterAll(async () => { await page?.context().close(); });

test('the home page adds up every shop, from the server', async () => {
  await expect(page.locator('h1')).toHaveText('Home');
  // The new shop is on a free trial, so there is at least one, and it signed up in the last 30 days.
  await expect(page.getByTestId('state-trial').locator('.state-value')).not.toHaveText('—');
  expect(Number((await page.getByTestId('state-trial').locator('.state-value').innerText()).replace(/[^\d]/g, ''))).toBeGreaterThanOrEqual(1);
  expect(await numberIn('figure-signups')).toBeGreaterThanOrEqual(1);
  expect(await numberIn('figure-users')).toBeGreaterThanOrEqual(1);
  await expect(page.getByTestId('figure-sales')).toContainText('EGP');
  await expect(page.getByTestId('figure-sales').locator('.figure-sub')).toContainText('sales in every shop');
  await expect(page.getByTestId('figure-pending')).toBeVisible();

  // The chart lists every day of the period, with a label each.
  await expect(page.getByTestId('trend-total')).toBeVisible();
  await expect(page.locator('admin-bar-chart li')).toHaveCount(30);
  await page.getByTestId('days-90').click();
  await expect(page).toHaveURL(/days=90/);
  await expect(page.locator('admin-bar-chart li')).toHaveCount(90);

  // The busiest shops, most sales first.
  const table = page.getByTestId('top-table');
  await expect(table.locator('tbody tr').first()).toBeVisible();
  const orders = await table.locator('tbody tr td:nth-child(4)').allInnerTexts();
  const counts = orders.map(o => Number(o.replace(/[^\d]/g, '')));
  expect([...counts].sort((a, b) => b - a)).toEqual(counts);
  await expectTranslated(page);

  // Back and reload keep the period.
  await page.reload();
  await expect(page.getByTestId('days-90')).toHaveAttribute('aria-pressed', 'true');

  // A state card opens the Shops list filtered to it.
  await page.getByTestId('state-trial').click();
  await expect(page).toHaveURL(/\/tenants\?subscription=trial/);
  await expect(page.getByTestId('subscription-filter')).toHaveValue('trial');
});

test("a shop's Overview shows its own sales against the days before", async () => {
  await menuLink('Shops').click();
  await page.getByTestId('tenant-search').fill(tag);
  await page.locator('tbody tr').filter({ hasText: shopName }).getByRole('link', { name: shopName }).click();
  await expect(page.getByTestId('tenant-orders').locator('.figure-value')).toHaveText(String(SALES));
  await expect(page.getByTestId('tenant-amount').locator('.figure-value')).toContainText('360');
  await expect(page.getByTestId('tenant-average').locator('.figure-value')).toContainText('120');
  await expect(page.getByTestId('tenant-orders').locator('.figure-sub')).toHaveText('No sales in the days before');
  await expect(page.locator('admin-tenant-stats admin-bar-chart li')).toHaveCount(30);
  await page.getByTestId('tenant-days-90').click();
  await expect(page.locator('admin-tenant-stats admin-bar-chart li')).toHaveCount(90);
  await expect(page.getByTestId('tenant-orders').locator('.figure-value')).toHaveText(String(SALES));
  await expectTranslated(page);

  // Arabic, right to left.
  await page.getByRole('button', { name: 'Switch the panel to العربية' }).click();
  await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
  await expect(page.getByTestId('tenant-orders').locator('.figure-label')).toHaveText('عمليات البيع');
  await expect(page.getByTestId('tenant-orders').locator('.figure-sub')).toHaveText('مفيش مبيعات في الأيام اللي قبلها');
  await expectTranslated(page);
  await menuLink('الرئيسية').click();
  await expect(page.locator('h1')).toHaveText('الرئيسية');
  await expect(page.getByTestId('figure-sales').locator('.figure-sub')).toContainText('عملية بيع في كل المحلات');
  await expectTranslated(page);
  await page.getByRole('button', { name: 'تغيير لغة اللوحة إلى English' }).click();
});
