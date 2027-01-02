import { Browser, Page, expect, test } from '@playwright/test';
import { Session, apiContext, registerTenant, signInWithStorage } from '../support/api';
import { E2eAdmin, e2eAdmin } from './admin-account';
import { nextCode } from './totp';

/**
 * Subscription payments (PR A4), from both sides. A shop whose subscription ended tells PMS it paid
 * (InstaPay, from the renewal page, with Arabic data); the admin sees it waiting on the Payments
 * screen and confirms it, and "Check again" opens the shop. A second payment is rejected with a
 * reason, which the owner reads in Settings → Subscription. English and Arabic.
 */
test.describe.configure({ mode: 'serial' });

const SHOP_APP = 'http://localhost:4200';
const RAW_KEY = /\b(?:app|language|common|pager|shell|home|account|fields|errors|tenants|tenantUsers|roles|timeline|notes|userSearch|subscription|plans|platformSettings|payments)\.[A-Za-z_.]+\b/;
const SHOP_RAW_KEY = /\b(?:subscription|settings|errors|nav|common)\.[a-z][A-Za-z_.]+\b/;
const tag = Date.now().toString(36);
const shopName = `مكتبة الدفع ${tag}`;
const reference = `IP${tag}`.toUpperCase();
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

function dayFromToday(days: number): string {
  return new Date(Date.now() + days * 24 * 60 * 60 * 1000).toISOString().slice(0, 10);
}

/** A link of the side menu (a shop's page also has a "Back to Shops" link). */
function menuLink(name: string) {
  return page.getByRole('navigation', { name: /Admin menu|قائمة/ }).getByRole('link', { name, exact: true });
}

async function openShop(): Promise<void> {
  await menuLink('Shops').click();
  await page.getByTestId('tenant-search').fill(tag);
  await page.locator('tbody tr').filter({ hasText: shopName }).getByRole('link', { name: shopName }).click();
}

test.beforeAll(async ({ browser }) => {
  admin = e2eAdmin('payments');
  owner = await registerTenant({ lang: 'en', organizationName: shopName, fullName: 'صاحب المكتبة' });
  page = await signInFirstTime(browser);
});

test.afterAll(async () => { await page?.context().close(); });

test('the admin sets a price and both accounts, and ends the shop\'s period', async () => {
  await menuLink('Plans').click();
  const standard = page.getByTestId('plan-standard');
  await standard.getByRole('button', { name: 'Edit' }).click();
  await page.getByLabel('Monthly price (EGP)').fill('300');
  await page.getByLabel('Yearly price (EGP)').fill('3000');
  await page.getByTestId('save-plan').click();
  await expect(page.getByTestId('plan-saved')).toBeVisible();

  await menuLink('Settings').click();
  await page.getByLabel('InstaPay address or number').fill('pms@instapay');
  await page.getByLabel('Vodafone Cash number').fill('01011112222');
  await page.getByTestId('save-settings').click();
  await expect(page.getByTestId('settings-saved')).toBeVisible();

  await openShop();
  await page.getByRole('tab', { name: 'Subscription' }).click();
  await page.getByTestId('extend-subscription').click();
  await page.getByLabel('A day I choose').check();
  await page.getByLabel('Ends at the end of').fill(dayFromToday(-(GRACE_DAYS + 2)));
  await page.getByTestId('confirm-subscription').click();
  await expect(page.getByTestId('subscription-state')).toHaveText('Expired');
});

test('the owner reports the transfer, the admin confirms it, and the shop opens', async ({ browser }) => {
  const shopContext = await browser.newContext({ ignoreHTTPSErrors: true });
  const shop = await shopContext.newPage();
  await signInWithStorage(shop, owner);
  await shop.goto(`${SHOP_APP}/dashboard`);
  await expect(shop).toHaveURL(/\/subscription\/renew/);

  // The form checks itself first, then sends.
  await shop.getByTestId('open-payment-form').click();
  const form = shop.getByTestId('payment-form');
  await expect(form.getByLabel('Amount sent (EGP)')).toHaveValue('300');
  await form.getByTestId('send-payment').click();
  await expect(form.getByText('Enter the transfer\'s reference number.')).toBeVisible();
  await form.getByLabel('Transfer reference number').fill(reference.toLowerCase());
  await form.getByLabel('Sent from (number or account)').fill('٠١٠٢٢٢٢٣٣٣٣');
  await expectTranslated(shop, SHOP_RAW_KEY);
  await form.getByTestId('send-payment').click();
  await expect(shop.getByTestId('payment-pending')).toContainText('300');
  await expect(shop.getByTestId('payment-history')).toContainText(reference);
  await expect(shop.getByTestId('open-payment-form')).toHaveCount(0);

  // The same reference can't be reported again, by this shop or another.
  const other = await registerTenant({ lang: 'en' });
  const api = await apiContext(other.token);
  const taken = await api.post('subscription/payments', {
    data: { clientRequestId: crypto.randomUUID(), method: 'instapay', cycle: 'monthly', amount: 300, reference, payerNumber: '01000000000' },
  });
  expect((await taken.json()).errors[0].code).toBe('SUBSCRIPTION_PAYMENT.REFERENCE_USED');
  await api.dispose();

  // The admin: waiting on the Payments screen, with the shop and the amount.
  await menuLink('Payments').click();
  await expect(page.locator('h1')).toHaveText('Payments');
  await expect(page.getByTestId('status-pending')).toHaveAttribute('aria-pressed', 'true');
  await page.getByTestId('payment-search').fill(tag);
  const row = page.getByTestId('payment-row').filter({ hasText: shopName });
  await expect(row).toContainText(reference);
  await expect(row.getByTestId('payment-status')).toHaveText('Waiting');
  expect(Number(await page.getByTestId('pending-count').innerText())).toBeGreaterThanOrEqual(1);
  await expectTranslated(page);
  await row.getByTestId('confirm-payment').click();
  await expect(page.getByRole('dialog')).toContainText(shopName);
  await page.getByTestId('decide-payment').click();
  await expect(page.getByTestId('payment-done')).toHaveText("Payment confirmed. The shop's period moved on.");
  await expect(page.getByTestId('payment-row').filter({ hasText: shopName })).toHaveCount(0);
  await page.getByTestId('status-confirmed').click();
  await expect(page.getByTestId('payment-row').filter({ hasText: shopName }).getByTestId('payment-status')).toHaveText('Confirmed');

  // "Check again" opens the shop.
  await shop.getByTestId('check-again').click();
  await expect(shop).not.toHaveURL(/\/subscription\/renew/);
  await shopContext.close();

  // The shop's tab and timeline say so.
  await openShop();
  await page.getByRole('tab', { name: 'Subscription' }).click();
  await expect(page.getByTestId('subscription-state')).toHaveText('Active');
  await page.getByRole('tab', { name: 'Timeline' }).click();
  await expect(page.getByTestId('timeline').locator('li').first()).toContainText('Payment confirmed');
});

test('a second payment is rejected with a reason the owner reads in Settings', async ({ browser }) => {
  const shopContext = await browser.newContext({ ignoreHTTPSErrors: true });
  const shop = await shopContext.newPage();
  await signInWithStorage(shop, owner);
  await shop.goto(`${SHOP_APP}/settings?section=subscription`);
  await shop.getByTestId('open-payment-form').click();
  const form = shop.getByTestId('payment-form');
  await form.getByLabel('Vodafone Cash').check();
  await form.getByLabel('Transfer reference number').fill(`VF${tag}`);
  await form.getByLabel('Sent from (number or account)').fill('01033334444');
  await form.getByTestId('send-payment').click();
  await expect(shop.getByTestId('payment-pending')).toContainText('Vodafone Cash');

  await openShop();
  await page.getByRole('tab', { name: 'Payments' }).click();
  const row = page.getByTestId('payment-row').filter({ hasText: `VF${tag}`.toUpperCase() });
  await row.getByTestId('reject-payment').click();
  await page.getByTestId('decide-payment').click();
  await expect(page.getByText('Write why, so the owner knows what to fix.')).toBeVisible();
  await page.getByTestId('reject-reason').fill('المبلغ ما وصلش على فودافون كاش');
  await page.getByTestId('decide-payment').click();
  await expect(row.getByTestId('payment-status')).toHaveText('Rejected');
  await expectTranslated(page);

  await shop.reload();
  const history = shop.getByTestId('payment-history');
  await expect(history).toContainText('Not accepted');
  await expect(history).toContainText('المبلغ ما وصلش على فودافون كاش');
  await expect(shop.getByTestId('open-payment-form')).toBeVisible();

  // Arabic, right to left, on both sides.
  await shop.getByRole('button', { name: /العربية|Arabic/ }).first().click();
  await expect(shop.locator('html')).toHaveAttribute('dir', 'rtl');
  await expect(history).toContainText('ماتقبلتش');
  await expectTranslated(shop, SHOP_RAW_KEY);
  await shopContext.close();

  await page.getByRole('button', { name: 'Switch the panel to العربية' }).click();
  await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
  await expect(row.getByTestId('payment-status')).toHaveText('اترفضت');
  await expectTranslated(page);
  await menuLink('المدفوعات').click();
  await expect(page.locator('h1')).toHaveText('المدفوعات');
  await expectTranslated(page);
  await page.getByRole('button', { name: 'تغيير لغة اللوحة إلى English' }).click();
});
