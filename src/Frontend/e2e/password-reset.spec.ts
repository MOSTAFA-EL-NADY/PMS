import { readFileSync, readdirSync, existsSync } from 'node:fs';
import { join } from 'node:path';
import { expect, test } from '@playwright/test';
import { registerTenant } from './support/api';
import { Lang, tr } from './support/i18n';
import { watchConsole } from './support/scanner';

/**
 * "Forgot password", in each language: the login page links to it, the email arrives in the user's
 * language (written to the API's mail folder: no SMTP in development), its link sets a new password
 * once, and the user signs in with it. (The rules: PasswordResetTests.)
 */

/** Where the API started by Playwright writes emails (`Email:PickupDirectory`, relative to PMS.Api). */
const MAIL_DIR = join(__dirname, '..', '..', 'Backend', 'PMS.Api', 'App_Data', 'mail');

interface Mail { to: string; subject: string; language: string; text: string; sentAt: string }

function mailsTo(email: string): Mail[] {
  if (!existsSync(MAIL_DIR)) return [];
  return readdirSync(MAIL_DIR).filter(f => f.endsWith('.json'))
    .map(f => JSON.parse(readFileSync(join(MAIL_DIR, f), 'utf8')) as Mail)
    .filter(m => m.to === email)
    .sort((a, b) => a.sentAt.localeCompare(b.sentAt));
}

/** The path and query of the reset link in the newest email to `email`. */
async function resetLinkFor(email: string): Promise<string> {
  let mails: Mail[] = [];
  await expect.poll(() => (mails = mailsTo(email)).length, { timeout: 10_000 }).toBeGreaterThan(0);
  const match = mails[mails.length - 1].text.match(/https?:\/\/[^\s]+\/reset-password\?token=[^\s]+/);
  expect(match, 'reset link in the email').not.toBeNull();
  const url = new URL(match![0]);
  return url.pathname + url.search;
}

for (const lang of ['ar', 'en'] as Lang[]) {
  test(`forgot password resets it with the emailed link (${lang})`, async ({ page }) => {
    const problems = watchConsole(page);
    const owner = await registerTenant({ lang, fullName: lang === 'ar' ? 'سلمى عادل' : 'Salma Adel' });
    await page.addInitScript(l => localStorage.setItem('pms_lang', l), lang);

    await page.goto('/login');
    await page.getByRole('link', { name: tr(lang, 'auth.login.forgotPassword') }).click();
    await expect(page).toHaveURL(/\/forgot-password$/);
    await page.getByLabel(tr(lang, 'auth.email')).fill(owner.email);
    await page.getByRole('button', { name: tr(lang, 'auth.forgot.submit') }).click();
    await expect(page.getByTestId('forgot-sent')).toContainText(tr(lang, 'auth.forgot.sent'));
    await expect(page.getByTestId('forgot-sent')).toContainText(owner.email);

    const link = await resetLinkFor(owner.email);
    const mail = mailsTo(owner.email).at(-1)!;
    expect(mail.language).toBe(lang);
    expect(mail.subject).toBe(lang === 'ar' ? 'إعادة تعيين كلمة المرور' : 'Reset your password');

    await page.goto(link);
    await expect(page.getByRole('heading', { name: tr(lang, 'auth.reset.title') })).toBeVisible();
    const newPassword = `New-${Date.now().toString(36)}!`;
    await page.getByLabel(tr(lang, 'auth.changePassword.newPassword'), { exact: true }).fill(newPassword);
    await page.getByLabel(tr(lang, 'auth.changePassword.confirmPassword')).fill(newPassword + 'x');
    await page.getByRole('button', { name: tr(lang, 'auth.changePassword.submit') }).click();
    await expect(page.getByRole('alert')).toHaveText(tr(lang, 'auth.changePassword.mismatch'));
    await page.getByLabel(tr(lang, 'auth.changePassword.confirmPassword')).fill(newPassword);
    await page.getByRole('button', { name: tr(lang, 'auth.changePassword.submit') }).click();

    await expect(page).toHaveURL(/\/login\?reset=1$/);
    await expect(page.getByText(tr(lang, 'auth.reset.done'))).toBeVisible();
    await page.getByLabel(tr(lang, 'auth.email')).fill(owner.email);
    await page.getByLabel(tr(lang, 'auth.password'), { exact: true }).fill(newPassword);
    await page.getByRole('button', { name: tr(lang, 'auth.login.submit'), exact: true }).click();
    await expect(page).toHaveURL(/\/dashboard$/);

    // The same link a second time: refused, with a way to ask for a new one.
    await page.evaluate(() => localStorage.clear());
    await page.goto(link);
    await page.getByLabel(tr(lang, 'auth.changePassword.newPassword'), { exact: true }).fill(newPassword + '2');
    await page.getByLabel(tr(lang, 'auth.changePassword.confirmPassword')).fill(newPassword + '2');
    await page.getByRole('button', { name: tr(lang, 'auth.changePassword.submit') }).click();
    await expect(page.getByRole('alert')).toHaveText(tr(lang, 'errors.AUTH.RESET_TOKEN_INVALID'));
    await expect(page.getByRole('link', { name: tr(lang, 'auth.reset.newLink') })).toBeVisible();

    // The 400 for the used link is the API's coded answer, shown above.
    expect(problems.filter(p => !p.includes('Failed to load resource'))).toEqual([]);
  });
}

test('an email with no account gets the same answer and no email', async ({ page }) => {
  const email = `nobody-${Date.now().toString(36)}@example.test`;
  await page.addInitScript(() => localStorage.setItem('pms_lang', 'en'));
  await page.goto('/forgot-password');
  await page.getByLabel(tr('en', 'auth.email')).fill(email);
  await page.getByRole('button', { name: tr('en', 'auth.forgot.submit') }).click();
  await expect(page.getByTestId('forgot-sent')).toContainText(email);
  await page.waitForTimeout(500);
  expect(mailsTo(email)).toEqual([]);
});
