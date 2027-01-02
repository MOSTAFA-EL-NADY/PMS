import { Browser, Page, expect, test } from '@playwright/test';
import { Session, apiContext, registerTenant, signInWithStorage } from '../support/api';
import { E2eAdmin, e2eAdmin } from './admin-account';
import { nextCode } from './totp';

/**
 * Subscriptions (PR A3), from both sides: the admin sets the prices, the payment accounts and
 * support; a new shop starts a free trial; the admin ends its paid period on a past day, and the
 * shop's owner is sent to the renewal page, which shows how to pay and whom to call; the admin adds
 * a month and "Check again" opens the shop. English and Arabic.
 */
test.describe.configure({ mode: 'serial' });

const SHOP_APP = 'http://localhost:4200';
const RAW_KEY = /\b(?:app|language|common|pager|shell|home|account|fields|errors|tenants|tenantUsers|roles|timeline|notes|userSearch|subscription|plans|platformSettings)\.[A-Za-z_.]+\b/;
const SHOP_RAW_KEY = /\b(?:subscription|settings|errors|nav|common)\.[a-z][A-Za-z_.]+\b/;
const tag = Date.now().toString(36);
const shopName = `بوتيك الاشتراك ${tag}`;
const GRACE_DAYS = 7;

let admin: E2eAdmin;
let page: Page;
let owner: Session;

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

async function expectTranslated(p: Page, raw = RAW_KEY): Promise<void> {
  await expect(p.locator('h1')).toHaveCount(1);
  expect(await p.locator('body').innerText(), 'a translation key is showing').not.toMatch(raw);
}

/** A day (yyyy-MM-dd, UTC: the test shop's zone) `days` days from today. */
function dayFromToday(days: number): string {
  const d = new Date(Date.now() + days * 24 * 60 * 60 * 1000);
  return d.toISOString().slice(0, 10);
}

test.beforeAll(async ({ browser }) => {
  admin = e2eAdmin('subscriptions');
  owner = await registerTenant({ lang: 'en', organizationName: shopName, fullName: 'صاحبة البوتيك' });
  page = await signInFirstTime(browser);
});

test.afterAll(async () => { await page?.context().close(); });

test('the admin sets the prices, the payment accounts and support', async () => {
  await page.getByRole('link', { name: 'Plans' }).click();
  await expect(page.locator('h1')).toHaveText('Plans');
  const standard = page.getByTestId('plan-standard');
  await standard.getByRole('button', { name: 'Edit' }).click();
  await page.getByLabel('Monthly price (EGP)').fill('300');
  await page.getByLabel('Yearly price (EGP)').fill('3000');
  await page.getByTestId('save-plan').click();
  await expect(page.getByTestId('plan-saved')).toBeVisible();
  await expect(standard).toContainText('300');
  await expect(standard).toContainText('Saves 17%');
  await expectTranslated(page);

  await page.getByRole('link', { name: 'Settings' }).click();
  await expect(page.locator('h1')).toHaveText('Settings');
  await page.getByLabel('InstaPay address or number').fill('pms@instapay');
  await page.getByLabel('Name on the accounts').fill('مصطفى النادى');
  await page.getByLabel('Phone', { exact: true }).fill('01012345678');
  await page.getByTestId('save-settings').click();
  await expect(page.getByTestId('settings-saved')).toBeVisible();
  await expectTranslated(page);
});

test('a new shop is on a free trial; a past end day sends its owner to the renewal page', async ({ browser }) => {
  await page.getByRole('link', { name: 'Shops' }).click();
  await page.getByTestId('tenant-search').fill(tag);
  const row = page.locator('tbody tr').filter({ hasText: shopName });
  await expect(row).toContainText('Free trial');
  await row.getByRole('link', { name: shopName }).click();
  await page.getByRole('tab', { name: 'Subscription' }).click();
  await expect(page.getByTestId('subscription-state')).toHaveText('Free trial');
  await expect(page.getByText('14 days left')).toBeVisible();
  await expectTranslated(page);

  // The owner, signed in to the shop app in another browser, starts on the dashboard.
  const shopContext = await browser.newContext({ ignoreHTTPSErrors: true });
  const shop = await shopContext.newPage();
  await signInWithStorage(shop, owner);
  await shop.goto(`${SHOP_APP}/dashboard`);
  await expect(shop).toHaveURL(/\/dashboard/);

  // End it on a day past the grace days: expired.
  await page.getByTestId('extend-subscription').click();
  await page.getByLabel('A day I choose').check();
  await page.getByLabel('Ends at the end of').fill(dayFromToday(-(GRACE_DAYS + 2)));
  await page.getByTestId('confirm-subscription').click();
  await expect(page.getByTestId('subscription-state')).toHaveText('Expired');

  // The shop's next request: only the renewal page opens, with how to pay and whom to call.
  await shop.reload();
  await expect(shop).toHaveURL(/\/subscription\/renew/);
  await expect(shop.locator('h1')).toHaveText('Renew your subscription');
  await expect(shop.getByTestId('subscription-state')).toHaveText('Ended');
  await expect(shop.getByText('pms@instapay')).toBeVisible();
  await expect(shop.getByTestId('support-contact')).toContainText('01012345678');
  await expect(shop.getByTestId('subscription-summary')).toContainText('300');
  await expectTranslated(shop, SHOP_RAW_KEY);
  // Any other screen leads back here; the API refuses its data.
  await shop.goto(`${SHOP_APP}/pos`);
  await expect(shop).toHaveURL(/\/subscription\/renew/);
  const api = await apiContext(owner.token);
  const refused = await api.get('store');
  expect(refused.status()).toBe(403);
  expect((await refused.json()).errors[0].code).toBe('SUBSCRIPTION.EXPIRED');
  await api.dispose();
  await shop.getByTestId('check-again').click();
  await expect(shop.getByText("It hasn't been renewed yet.")).toBeVisible();

  // Arabic, right to left.
  await shop.getByRole('button', { name: /العربية|Arabic/ }).first().click();
  await expect(shop.locator('html')).toHaveAttribute('dir', 'rtl');
  await expect(shop.locator('h1')).toHaveText('جدّد اشتراكك');
  await expectTranslated(shop, SHOP_RAW_KEY);

  // The admin adds a month; "Check again" opens the shop.
  await page.getByTestId('extend-subscription').click();
  await page.getByLabel('One month more').check();
  await page.getByTestId('confirm-subscription').click();
  await expect(page.getByTestId('subscription-state')).toHaveText('Active');
  await shop.getByTestId('check-again').click();
  await expect(shop).not.toHaveURL(/\/subscription\/renew/);
  await shopContext.close();

  // The timeline says what changed.
  await page.getByRole('tab', { name: 'Timeline' }).click();
  await expect(page.getByTestId('timeline').locator('li').first()).toContainText('End date set');
});

test('the subscription screens in Arabic', async () => {
  await page.getByRole('button', { name: 'Switch the panel to العربية' }).click();
  await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
  await page.getByRole('tab', { name: 'الاشتراك' }).click();
  await expect(page.getByTestId('subscription-state')).toHaveText('شغال');
  await expectTranslated(page);
  await page.getByRole('link', { name: 'الباقات' }).click();
  await expect(page.getByTestId('plan-standard')).toContainText('الباقة الأساسية');
  await expectTranslated(page);
  await page.getByRole('link', { name: 'الإعدادات' }).click();
  await expect(page.locator('h1')).toHaveText('الإعدادات');
  await expectTranslated(page);
  await page.getByRole('button', { name: 'تغيير لغة اللوحة إلى English' }).click();
});
