import { Page, expect, test } from '@playwright/test';
import { E2eAdmin, e2eAdmin } from './admin-account';
import { codeFor, currentStep, nextCode } from './totp';

/**
 * The platform admin's panel (PR A1): sign-in with a password and a code from an authenticator
 * app, turning two-step sign-in on at the first sign-in, changing the password, English and Arabic.
 * The tests share one admin and run in order: a code can be used only once.
 */
test.describe.configure({ mode: 'serial' });

let admin: E2eAdmin;
let password = '';
let secret = '';
let lastStep: number | null = null;

test.beforeAll(() => {
  admin = e2eAdmin('signIn');
  password = admin.password;
});

/** Translation keys that leaked onto the screen (a key missing from en.json/ar.json shows as itself). */
const RAW_KEY = /\b(?:app|language|common|signIn|twoFactor|shell|home|account|fields|errors)\.[A-Za-z_.]+\b/;

async function expectTranslated(page: Page): Promise<void> {
  await expect(page.locator('h1')).toHaveCount(1);
  expect(await page.title()).not.toBe('');
  const text = await page.locator('body').innerText();
  expect(text, 'a translation key is showing instead of its text').not.toMatch(RAW_KEY);
}

async function useLanguage(page: Page, language: 'en' | 'ar'): Promise<void> {
  await page.addInitScript(lang => localStorage.setItem('pms_admin_lang', lang), language);
}

async function enterPassword(page: Page, pass: string): Promise<void> {
  await page.goto('/sign-in');
  await page.locator('#email').fill(admin.email);
  await page.locator('#password').fill(pass);
  await page.locator('form button[type="submit"]').click();
}

async function typeCode(page: Page, code: string): Promise<void> {
  // The code input submits by itself once the sixth digit arrives.
  await page.locator('#code').pressSequentially(code);
}

/** A whole later sign-in: password, then the next unused code. */
async function signIn(page: Page, pass = password): Promise<void> {
  await enterPassword(page, pass);
  await expect(page).toHaveURL(/\/two-factor$/);
  const next = await nextCode(secret, lastStep);
  await typeCode(page, next.code);
  await expect(page).toHaveURL(/\/home$/);
  lastStep = next.step;
}

test('a screen of the panel needs a sign-in first', async ({ page }) => {
  await useLanguage(page, 'en');
  await page.goto('/account');
  await expect(page).toHaveURL(/\/sign-in$/);
  await expect(page.locator('html')).toHaveAttribute('dir', 'ltr');
  await expect(page.locator('h1')).toHaveText('Sign in to PMS Admin');
  await expect(page).toHaveTitle('Sign in to PMS Admin · PMS Admin');
  await expectTranslated(page);
});

test('an empty form and a wrong password are refused', async ({ page }) => {
  await useLanguage(page, 'en');
  await page.goto('/sign-in');
  await page.locator('form button[type="submit"]').click();
  await expect(page.getByRole('alert')).toHaveText('Enter your email and password.');

  await enterPassword(page, `${admin.password}-wrong`);
  await expect(page.getByRole('alert')).toHaveText('Invalid email or password.');
  await expect(page).toHaveURL(/\/sign-in$/);
});

test('the first sign-in turns two-step sign-in on with the QR code or the key', async ({ page }) => {
  await useLanguage(page, 'en');
  await enterPassword(page, admin.password);
  await expect(page).toHaveURL(/\/two-factor\/setup$/);
  await expect(page.locator('h1')).toHaveText('Turn on two-step sign-in');
  await expect(page.getByAltText('QR code to add PMS Admin to your authenticator app')).toBeVisible();
  await expect(page.getByText(admin.email)).toBeVisible();
  await expectTranslated(page);

  secret = (await page.getByTestId('manual-key').innerText()).replace(/\s/g, '');
  expect(secret).toMatch(/^[A-Z2-7]{16,}$/);

  // A code from long ago is refused, and the boxes empty for another try.
  await typeCode(page, codeFor(secret, currentStep() - 10));
  await expect(page.getByRole('alert')).toContainText('That code is wrong');
  await expect(page.locator('#code')).toHaveValue('');

  const first = await nextCode(secret, null);
  await typeCode(page, first.code);
  lastStep = first.step;

  await expect(page).toHaveURL(/\/home$/);
  await expect(page.locator('h1')).toHaveText('Home');
  await expect(page.getByText(`You're signed in as ${admin.name}.`)).toBeVisible();
  await expect(page.getByRole('navigation', { name: 'Admin menu' })).toContainText(admin.email);
  await expect(page).toHaveTitle('Home · PMS Admin');
  await expectTranslated(page);
});

test('later sign-ins ask for the code, and signing out ends the session', async ({ page }) => {
  await useLanguage(page, 'en');
  await signIn(page);

  await page.getByTestId('sign-out').click();
  await expect(page).toHaveURL(/\/sign-in$/);
  await page.goto('/home');
  await expect(page).toHaveURL(/\/sign-in$/);

  // The code step can't be skipped by opening a screen directly.
  await enterPassword(page, password);
  await expect(page).toHaveURL(/\/two-factor$/);
  await expect(page.locator('h1')).toHaveText('Enter the code from your app');
  await expectTranslated(page);
  await page.goto('/home');
  await expect(page).toHaveURL(/\/sign-in$/);
});

test('an admin changes their password and signs in with the new one', async ({ page }) => {
  await useLanguage(page, 'en');
  await signIn(page);
  await page.getByRole('link', { name: 'My account' }).click();
  await expect(page).toHaveURL(/\/account$/);
  await expect(page.locator('h1')).toHaveText('My account');
  await expectTranslated(page);

  const newPassword = `${password}-new`;
  const submit = page.getByRole('button', { name: 'Change password' });

  await page.locator('#current').fill(password);
  await page.locator('#new').fill('short');
  await page.locator('#repeat').fill('short');
  await submit.click();
  await expect(page.getByRole('alert')).toHaveText('The new password needs at least 8 characters.');

  await page.locator('#new').fill(newPassword);
  await page.locator('#repeat').fill(`${newPassword}x`);
  await submit.click();
  await expect(page.getByRole('alert')).toHaveText('The two new passwords are not the same.');

  await page.locator('#current').fill(`${password}-wrong`);
  await page.locator('#repeat').fill(newPassword);
  await submit.click();
  await expect(page.getByRole('alert')).toHaveText('The current password is wrong.');

  await page.locator('#current').fill(password);
  await submit.click();
  await expect(page.getByTestId('password-changed')).toBeVisible();

  // This session carries on with the token it was given back.
  await page.getByRole('link', { name: 'Home' }).click();
  await expect(page.locator('h1')).toHaveText('Home');

  await page.getByTestId('sign-out').click();
  await enterPassword(page, password);
  await expect(page.getByRole('alert')).toHaveText('Invalid email or password.');

  password = newPassword;
  await signIn(page);
});

test('the whole panel works in Arabic, right to left', async ({ page }) => {
  await useLanguage(page, 'ar');
  await page.goto('/sign-in');
  await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
  await expect(page.locator('html')).toHaveAttribute('lang', 'ar');
  await expect(page.locator('h1')).toHaveText('تسجيل الدخول إلى إدارة PMS');
  await expect(page).toHaveTitle('تسجيل الدخول إلى إدارة PMS · إدارة PMS');
  await expectTranslated(page);

  await enterPassword(page, `${password}-wrong`);
  await expect(page.getByRole('alert')).toHaveText('البريد الإلكتروني أو كلمة المرور غير صحيحة.');

  await enterPassword(page, password);
  await expect(page).toHaveURL(/\/two-factor$/);
  await expect(page.locator('h1')).toHaveText('اكتب الكود من التطبيق');
  // The code's digits run left to right, in Arabic too.
  await expect(page.locator('admin-code-input .code')).toHaveAttribute('dir', 'ltr');
  await expectTranslated(page);

  const next = await nextCode(secret, lastStep);
  await typeCode(page, next.code);
  lastStep = next.step;
  await expect(page).toHaveURL(/\/home$/);
  await expect(page.locator('h1')).toHaveText('الرئيسية');
  // The admin's name shows as typed, inside the Arabic sentence.
  await expect(page.getByText(`أنت داخل باسم ${admin.name}.`)).toBeVisible();
  await expectTranslated(page);

  await page.getByRole('link', { name: 'حسابى' }).click();
  await expect(page.locator('h1')).toHaveText('حسابى');
  await expectTranslated(page);

  // The language button switches the whole panel back to English and keeps the choice.
  await page.getByRole('button', { name: 'تغيير لغة اللوحة إلى English' }).click();
  await expect(page.locator('html')).toHaveAttribute('dir', 'ltr');
  await expect(page.locator('h1')).toHaveText('My account');
  expect(await page.evaluate(() => localStorage.getItem('pms_admin_lang'))).toBe('en');
});

test('the shop app\'s sign-in does not accept the admin', async ({ request }) => {
  // The admin's account lives apart from every shop: the shop API doesn't know this email.
  const response = await request.post('https://localhost:5002/api/auth/login', {
    data: { email: admin.email, password },
    ignoreHTTPSErrors: true,
  });
  expect(response.status()).toBe(400);
  expect((await response.json()).errors?.[0]?.code).toBe('AUTH.INVALID_CREDENTIALS');
});
