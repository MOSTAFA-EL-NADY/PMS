import { Page, expect, test } from '@playwright/test';
import { apiContext } from '../support/api';
import { E2eAdmin, e2eAdmin } from './admin-account';
import { nextCode } from './totp';

/**
 * The landing page's prices come from the admin panel (the landing page PR). The admin sets the
 * plan's monthly and yearly price; a visitor sees both on the shop app's public page, with the
 * yearly saving the server worked out, picks yearly and signs up with Arabic data; the new shop's
 * trial keeps the yearly cycle. English and Arabic.
 */
test.describe.configure({ mode: 'serial' });

const SHOP_APP = 'http://localhost:4200';
const tag = Date.now().toString(36);
let admin: E2eAdmin;
let page: Page;

test.beforeAll(async ({ browser }) => {
  admin = e2eAdmin('landing');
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

test('the prices the admin sets are the ones a visitor sees, and the yearly choice is kept', async ({ browser }) => {
  await page.getByRole('navigation', { name: /Admin menu|قائمة/ }).getByRole('link', { name: 'Plans', exact: true }).click();
  await page.getByTestId('plan-standard').getByRole('button', { name: 'Edit' }).click();
  await page.getByLabel('Monthly price (EGP)').fill('300');
  await page.getByLabel('Yearly price (EGP)').fill('3000');
  await page.getByTestId('save-plan').click();
  await expect(page.getByTestId('plan-saved')).toBeVisible();

  const visitorContext = await browser.newContext();
  const visitor = await visitorContext.newPage();
  await visitor.addInitScript(() => localStorage.setItem('pms_lang', 'en'));
  await visitor.goto(`${SHOP_APP}/`);
  const panel = visitor.getByTestId('price-panel');
  await expect(panel.getByTestId('plan-price')).toContainText('300');
  await expect(panel.getByTestId('plan-price')).toContainText('a month');
  await panel.getByTestId('cycle-yearly').click();
  await expect(panel.getByTestId('cycle-yearly')).toHaveAttribute('aria-checked', 'true');
  await expect(panel.getByTestId('plan-price')).toContainText('3,000');
  await expect(panel.getByTestId('plan-price')).toContainText('a year');
  // 3,000 against 12 × 300 = 3,600: the server's 17%.
  await expect(panel.getByTestId('yearly-saving')).toHaveText('Save 17%');

  await panel.getByTestId('price-start').click();
  await expect(visitor).toHaveURL(/\/register\?cycle=yearly$/);
  await expect(visitor.getByTestId('chosen-cycle')).toContainText('yearly');
  await visitor.locator('#org').fill(`مكتبة السنة ${tag}`);
  await visitor.locator('#fullName').fill('منى السنوية');
  await visitor.locator('#email').fill(`e2e-yearly-${tag}@example.test`);
  await visitor.locator('#password').fill('Password1!');
  await visitor.locator('button[type="submit"]').click();
  await expect(visitor).toHaveURL(/\/dashboard$/);
  const token = await visitor.evaluate(() => localStorage.getItem('pms_token'));
  const api = await apiContext(token!);
  const me = await (await api.get('auth/me')).json();
  expect(me.data.subscription.state).toBe('trial');
  expect(me.data.subscription.cycle).toBe('yearly');
  await api.dispose();

  // Arabic, right to left, on a fresh visit.
  const arContext = await browser.newContext();
  const ar = await arContext.newPage();
  await ar.addInitScript(() => localStorage.setItem('pms_lang', 'ar'));
  await ar.goto(`${SHOP_APP}/`);
  await expect(ar.locator('html')).toHaveAttribute('dir', 'rtl');
  await expect(ar.getByTestId('plan-price')).toContainText('في الشهر');
  await ar.getByTestId('cycle-yearly').click();
  await expect(ar.getByTestId('yearly-saving')).toContainText('وفّر');
  await arContext.close();
  await visitorContext.close();
});
