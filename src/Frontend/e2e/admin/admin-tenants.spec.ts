import { Browser, Page, expect, test } from '@playwright/test';
import { API_URL, Session, apiContext, createStaff, registerTenant, signInWithStorage } from '../support/api';
import { E2eAdmin, e2eAdmin } from './admin-account';
import { nextCode } from './totp';

/**
 * Shops and their users in the admin panel (PR A2), with the shop's own app next to it: suspending a
 * shop signs its owner out of the shop app with "contact support", turning a cashier off stops their
 * next request, a password link, notes, the timeline, search by email, English and Arabic.
 * One signed-in admin page for the whole file (a code can be used only once).
 */
test.describe.configure({ mode: 'serial' });

const SHOP_APP = 'http://localhost:4200';
const RAW_KEY = /\b(?:app|language|common|pager|signIn|twoFactor|shell|home|account|fields|errors|tenants|tenantUsers|roles|timeline|notes|userSearch)\.[A-Za-z_.]+\b/;
const tag = Date.now().toString(36);
const shopName = `بوتيك الاختبار ${tag}`;

let admin: E2eAdmin;
let page: Page;
let owner: Session;
let cashier: Session;

async function expectTranslated(p: Page): Promise<void> {
  await expect(p.locator('h1')).toHaveCount(1);
  expect(await p.title()).not.toBe('');
  expect(await p.locator('body').innerText(), 'a translation key is showing').not.toMatch(RAW_KEY);
}

async function signInFirstTime(browser: Browser): Promise<Page> {
  const context = await browser.newContext({ ignoreHTTPSErrors: true });
  const p = await context.newPage();
  await p.addInitScript(() => { if (!localStorage.getItem('pms_admin_lang')) localStorage.setItem('pms_admin_lang', 'en'); });
  await p.goto('/sign-in');
  await p.locator('#email').fill(admin.email);
  await p.locator('#password').fill(admin.password);
  await p.locator('form button[type="submit"]').click();
  await expect(p).toHaveURL(/\/two-factor\/setup$/);
  const secret = (await p.getByTestId('manual-key').innerText()).replace(/\s/g, '');
  await p.locator('#code').pressSequentially((await nextCode(secret, null)).code);
  await expect(p).toHaveURL(/\/home$/);
  return p;
}

async function shopApi(token?: string) {
  return apiContext(token);
}

test.beforeAll(async ({ browser }) => {
  admin = e2eAdmin('tenants');
  owner = await registerTenant({ lang: 'en', organizationName: shopName, fullName: 'صاحب البوتيك' });
  cashier = await createStaff(owner, { role: 'Cashier', name: 'كاشير البوتيك', lang: 'ar' });
  page = await signInFirstTime(browser);
});

test.afterAll(async () => { await page?.context().close(); });

test('the shops list finds a shop by its Arabic name, with its figures', async () => {
  await page.getByRole('link', { name: 'Shops' }).click();
  await expect(page).toHaveURL(/\/tenants/);
  await expect(page.locator('h1')).toHaveText('Shops');
  await page.getByTestId('tenant-search').fill(tag);
  const row = page.locator('tbody tr').filter({ hasText: shopName });
  await expect(row).toHaveCount(1);
  await expect(row).toContainText(owner.email);
  await expect(row).toContainText('Active');
  // The search is in the address: a reload shows the same rows.
  await expect(page).toHaveURL(new RegExp(`q=${tag}`));
  await page.reload();
  await expect(page.locator('tbody tr').filter({ hasText: shopName })).toHaveCount(1);

  await page.getByRole('button', { name: 'Suspended', exact: true }).click();
  await expect(page.getByText('No shop matches this search.')).toBeVisible();
  await page.getByRole('button', { name: 'All', exact: true }).click();
  await expectTranslated(page);

  await page.getByRole('link', { name: shopName }).click();
  await expect(page.getByTestId('tenant-name')).toHaveText(shopName);
  await expect(page.getByTestId('tenant-state')).toHaveText('Active');
  await expect(page.locator('.figure').filter({ hasText: 'Users' })).toContainText('2');
  await expectTranslated(page);
});

test('suspending the shop signs its owner out of the shop app with "contact support"', async ({ browser }) => {
  // The owner, signed in to the shop app in another browser.
  const shopContext = await browser.newContext({ ignoreHTTPSErrors: true });
  const shop = await shopContext.newPage();
  await signInWithStorage(shop, owner);
  await shop.goto(`${SHOP_APP}/dashboard`);
  await expect(shop).toHaveURL(/\/dashboard/);

  await page.getByTestId('suspend-tenant').click();
  const dialog = page.getByRole('alertdialog');
  await expect(dialog).toContainText('Suspend this shop?');
  await dialog.getByTestId('confirm-dialog').click();
  await expect(dialog.getByRole('alert')).toHaveText('Choose why you\'re suspending it.');
  await dialog.getByLabel("Hasn't paid").check();
  await dialog.getByLabel('Note (only admins see it)').fill('لم يدفع اشتراك يناير');
  await dialog.getByTestId('confirm-dialog').click();
  await expect(dialog).toBeHidden();
  await expect(page.getByTestId('tenant-state')).toHaveText('Suspended');
  await expect(page.getByTestId('suspended-note')).toContainText("Hasn't paid");

  // The shop app: the next request ends the session, and the sign-in page says why.
  await shop.reload();
  await expect(shop).toHaveURL(/\/login/);
  await expect(shop.getByText('PMS has suspended this business\'s account')).toBeVisible();
  const api = await shopApi();
  const login = await api.post('auth/login', { data: { email: owner.email, password: owner.password } });
  expect(login.status()).toBe(403);
  expect((await login.json()).errors[0].code).toBe('AUTH.TENANT_SUSPENDED');
  await api.dispose();
  await shopContext.close();

  // The timeline says what, why, the note and who.
  await page.getByRole('tab', { name: 'Timeline' }).click();
  const event = page.getByTestId('timeline').locator('li').first();
  await expect(event).toContainText('Shop suspended');
  await expect(event).toContainText("Hasn't paid");
  await expect(event).toContainText('لم يدفع اشتراك يناير');
  await expect(event).toContainText(admin.name);

  // Resumed: the owner signs in again.
  await page.getByTestId('resume-tenant').click();
  await page.getByRole('alertdialog').getByTestId('confirm-dialog').click();
  await expect(page.getByTestId('tenant-state')).toHaveText('Active');
  const again = await shopApi();
  expect((await again.post('auth/login', { data: { email: owner.email, password: owner.password } })).status()).toBe(200);
  await again.dispose();
});

test('turning the cashier off stops their next request; the last owner stays on', async () => {
  await page.getByRole('tab', { name: 'Users' }).click();
  const cashierRow = page.getByTestId(`user-${cashier.email}`);
  await expect(cashierRow).toContainText('Cashier');

  await cashierRow.getByRole('button', { name: 'Turn off' }).click();
  await page.getByRole('alertdialog').getByTestId('confirm-user-action').click();
  await expect(page.getByTestId('user-action-done')).toContainText('is off');
  await expect(cashierRow).toContainText('Off');
  const api = await shopApi(cashier.token);
  const me = await api.get('auth/me');
  expect(me.status()).toBe(401);
  expect((await me.json()).errors[0].code).toBe('AUTH.USER_DISABLED');
  await api.dispose();

  await cashierRow.getByRole('button', { name: 'Turn on' }).click();
  await page.getByRole('alertdialog').getByTestId('confirm-user-action').click();
  await expect(cashierRow).toContainText('On');

  // The owner is the shop's only Admin: the panel refuses to turn them off.
  const ownerRow = page.getByTestId(`user-${owner.email}`);
  await ownerRow.getByRole('button', { name: 'Turn off' }).click();
  const dialog = page.getByRole('alertdialog');
  await dialog.getByTestId('confirm-user-action').click();
  await expect(dialog.getByRole('alert')).toHaveText('The organization needs at least one active Admin.');
  await dialog.getByRole('button', { name: 'Cancel' }).click();

  // A password link, emailed: the panel says so and shows no password.
  await cashierRow.getByRole('button', { name: 'Send password link' }).click();
  await expect(page.getByRole('alertdialog')).toContainText(cashier.email);
  await page.getByRole('alertdialog').getByTestId('confirm-user-action').click();
  await expect(page.getByTestId('user-action-done')).toContainText('A password link is on its way');
  await expectTranslated(page);
});

test('notes are kept for the admins, newest first', async () => {
  await page.getByRole('tab', { name: 'Notes' }).click();
  await page.getByTestId('add-note').click();
  await expect(page.getByText('Write something before adding the note.')).toBeVisible();
  await page.getByLabel('New note').fill('اتصل يوم السبت الساعة ١٠');
  await page.getByTestId('add-note').click();
  await expect(page.getByTestId('notes').locator('li').first()).toContainText('اتصل يوم السبت الساعة ١٠');
  await expect(page.getByTestId('notes').locator('li').first()).toContainText(admin.name);
  await expectTranslated(page);
});

test('the users screen finds the cashier by email and opens their shop', async () => {
  await page.getByRole('link', { name: 'Users', exact: true }).first().click();
  await expect(page.locator('h1')).toHaveText('Users');
  await page.getByTestId('user-search').fill(cashier.email.slice(0, 2));
  await expect(page.getByText('Type at least 3 letters of the email.')).toBeVisible();
  await page.getByTestId('user-search').fill(cashier.email);
  const row = page.locator('tbody tr').filter({ hasText: cashier.email });
  await expect(row).toContainText(shopName);
  await row.getByRole('link', { name: shopName }).click();
  await expect(page.getByTestId('tenant-name')).toHaveText(shopName);
  await expect(page.getByRole('tab', { name: 'Users' })).toHaveAttribute('aria-selected', 'true');
});

test('the shop screens in Arabic, right to left', async () => {
  await page.getByRole('button', { name: 'Switch the panel to العربية' }).click();
  await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
  await expect(page.getByRole('tab', { name: 'المستخدمين' })).toBeVisible();
  await expect(page.getByTestId(`user-${cashier.email}`)).toContainText('كاشير');
  await expectTranslated(page);

  await page.getByRole('tab', { name: 'التايملاين' }).click();
  await expect(page.getByTestId('timeline').locator('li').filter({ hasText: 'المحل اتوقف' })).toContainText('مدفعش');
  await expectTranslated(page);

  await page.getByRole('link', { name: 'المحلات' }).first().click();
  await expect(page.locator('h1')).toHaveText('المحلات');
  await page.getByTestId('tenant-search').fill(tag);
  await expect(page.locator('tbody tr').filter({ hasText: shopName })).toContainText('شغال');
  await expectTranslated(page);

  await page.getByRole('link', { name: 'المستخدمين' }).first().click();
  await expect(page.locator('h1')).toHaveText('المستخدمين');
  await expectTranslated(page);
  // Back to English for whoever signs in next on this device.
  await page.getByRole('button', { name: 'تغيير لغة اللوحة إلى English' }).click();
  expect(API_URL).toContain('5002');
});
