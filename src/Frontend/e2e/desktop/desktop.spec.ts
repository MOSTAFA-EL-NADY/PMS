import { Page, expect, test } from '@playwright/test';
import { generateKeyPairSync, sign } from 'node:crypto';
import { LANGS, Lang, tr } from '../support/i18n';
import { findUntranslated } from '../support/scanner';

/**
 * The desktop edition (one shop, one PC) against the desktop build served by the API itself:
 * first-run setup, the recovery key, the owner's password reset without email, selling online with
 * the network down, the Backups, License, Printers and Support settings, a restore, and the strict
 * Content-Security-Policy (nothing loads from outside the PC). Each step builds on the one before.
 */
test.describe.configure({ mode: 'serial' });

const SHOP = 'محل الأمل للتجارة';
const OWNER = { email: 'owner@shop.test', password: 'Owner-pass-1', newPassword: 'Owner-pass-2' };
let recoveryKey = '';
const cspErrors: string[] = [];

function watchCsp(page: Page) {
  page.on('console', message => {
    if (message.type() === 'error' && /Content Security Policy|Content-Security-Policy/i.test(message.text())) cspErrors.push(message.text());
  });
}

async function useLanguage(page: Page, lang: Lang) {
  await page.addInitScript(l => localStorage.setItem('pms_lang', l), lang);
}

async function expectTranslated(page: Page, lang: Lang, data: string[] = []) {
  await page.waitForLoadState('networkidle').catch(() => undefined);
  const findings = await findUntranslated(page, lang, { data: [SHOP, OWNER.email, recoveryKey, ...data].filter(Boolean) });
  expect(findings, JSON.stringify(findings)).toEqual([]);
}

/** A well-formed license signed with a key PMS doesn't know (the tool's format: ECDSA P-256, r||s). */
function foreignLicense(): string {
  const { privateKey } = generateKeyPairSync('ec', { namedCurve: 'P-256' });
  const payload = Buffer.from(JSON.stringify({
    licenseId: 'E2E0000000000001', customer: SHOP, machine: ['00', '00', '00'], issuedAt: new Date().toISOString(), expiresAt: null, edition: 'desktop',
  }));
  const signature = sign('sha256', payload, { key: privateKey, dsaEncoding: 'ieee-p1363' });
  return JSON.stringify({ payload: payload.toString('base64'), signature: signature.toString('base64') });
}

async function signIn(page: Page, password: string) {
  await page.goto('/login');
  await page.locator('#email').fill(OWNER.email);
  await page.locator('#password').fill(password);
  await page.locator('button[type=submit]').click();
  await expect(page).not.toHaveURL(/\/login/);
}

/**
 * The signed-in user's own language (saved on the account), switched with the top bar's button.
 * Sign-in applies the saved language a moment after the page opens (its translations load first),
 * so wait for the page to settle and read the language from the button itself.
 */
async function setUserLanguage(page: Page, lang: Lang) {
  await page.waitForLoadState('networkidle').catch(() => undefined);
  const toArabic = page.getByRole('button', { name: tr('en', 'language.switchTo', { name: 'العربية' }) });
  const toEnglish = page.getByRole('button', { name: tr('ar', 'language.switchTo', { name: 'English' }) });
  await expect(toArabic.or(toEnglish).first()).toBeVisible();
  const current: Lang = (await toEnglish.count()) > 0 ? 'ar' : 'en';
  if (current !== lang) await (lang === 'ar' ? toArabic : toEnglish).first().click();
  await expect(lang === 'ar' ? toEnglish.first() : toArabic.first()).toBeVisible();
  await expect(page.locator('html')).toHaveAttribute('lang', lang);
  await page.waitForLoadState('networkidle').catch(() => undefined);
}

async function openSettings(page: Page, section: string, lang: Lang = 'en') {
  await page.goto('/settings');
  await page.getByRole('button', { name: tr(lang, `settings.sections.${section}`) }).click();
}

test('before setup, every screen leads to the first-run setup, in English and Arabic', async ({ page }) => {
  watchCsp(page);
  for (const lang of LANGS) {
    await useLanguage(page, lang);
    for (const path of ['/', '/login', '/dashboard']) {
      await page.goto(path);
      await expect(page).toHaveURL(/\/setup$/);
    }
    await expect(page.getByRole('heading', { name: tr(lang, 'setup.title') })).toBeVisible();
    await expectTranslated(page, lang);
    await page.getByTestId('setup-restore').click();
    await expect(page.getByRole('heading', { name: tr(lang, 'setup.restore.title') })).toBeVisible();
    await expectTranslated(page, lang);
  }
});

test('a new shop: the owner registers once and keeps the recovery key', async ({ page }) => {
  watchCsp(page);
  await useLanguage(page, 'ar');
  await page.goto('/setup');
  await page.getByTestId('setup-new').click();
  await expect(page).toHaveURL(/\/register$/);
  await expect(page.getByRole('heading', { name: tr('ar', 'setup.newShopTitle') })).toBeVisible();
  await page.locator('#org').fill(SHOP);
  await page.locator('#email').fill(OWNER.email);
  await page.locator('#password').fill(OWNER.password);
  await page.locator('button[type=submit]').click();

  await expect(page).toHaveURL(/\/setup\/recovery-key$/);
  const key = page.getByTestId('recovery-key');
  await expect(key).toHaveText(/^([A-Z0-9]{4}-){7}[A-Z0-9]{4}$/);
  recoveryKey = (await key.textContent())!.trim();
  await expectTranslated(page, 'ar');
  const next = page.getByRole('button', { name: tr('ar', 'desktop.recoveryKey.continue') });
  await expect(next).toBeDisabled();
  await page.getByTestId('recovery-key-kept').check();
  await next.click();
  await expect(page).toHaveURL(/\/dashboard$/);

  // Setup ran: it doesn't open again.
  for (const path of ['/setup', '/register']) {
    await page.goto(path);
    await expect(page).not.toHaveURL(/\/(setup|register)$/);
  }
});

test('sign-in has no new-organization link, and "forgot password" uses the recovery key', async ({ page }) => {
  watchCsp(page);
  await useLanguage(page, 'en');
  await page.goto('/login');
  await expect(page.getByText(tr('en', 'auth.login.createOrganization'))).toHaveCount(0);
  await expectTranslated(page, 'en');
  await page.getByRole('link', { name: tr('en', 'auth.login.forgotPassword') }).click();
  await expect(page).toHaveURL(/\/recover-password$/);
  await expectTranslated(page, 'en');

  const fill = async (key: string) => {
    await page.locator('#email').fill(OWNER.email);
    await page.locator('#recovery-key').fill(key);
    await page.locator('#password').fill(OWNER.newPassword);
    await page.locator('#confirm').fill(OWNER.newPassword);
    await page.locator('button[type=submit]').click();
  };
  await fill('AAAA-BBBB-CCCC-DDDD-EEEE-FFFF-GGGG-HHHH');
  await expect(page.getByRole('alert')).toHaveText(tr('en', 'errors.DESKTOP.INVALID_RECOVERY_KEY'));
  // Typed without dashes, in lower case: still the key.
  await fill(recoveryKey.replace(/-/g, '').toLowerCase());
  await expect(page).toHaveURL(/\/login\?/);
  await expect(page.getByRole('status')).toHaveText(tr('en', 'auth.reset.done'));
  await signIn(page, OWNER.newPassword);
});

test('with the network down the till still sells online (the API is on this PC)', async ({ page }) => {
  watchCsp(page);
  await signIn(page, OWNER.newPassword);
  await page.addInitScript(() => Object.defineProperty(navigator, 'onLine', { get: () => false }));
  await page.goto('/pos');
  await page.evaluate(() => window.dispatchEvent(new Event('offline')));
  await expect(page.locator('.net-badge')).toHaveCount(0);
  await expect(page.locator('.offline-banner')).toHaveCount(0);
});

test('Settings: backups, license, printers and support, in both languages', async ({ page }) => {
  watchCsp(page);
  await signIn(page, OWNER.newPassword);
  // The owner registered in Arabic, so sign-in brings Arabic back: switch to English for the checks.
  await setUserLanguage(page, 'en');

  await openSettings(page, 'backups');
  await page.getByTestId('back-up-now').click();
  await expect(page.getByTestId('backup-row')).toHaveCount(1);
  await expect(page.getByRole('status')).toContainText(tr('en', 'desktop.backups.made', { name: '' }).trim());

  await openSettings(page, 'license');
  await expect(page.getByTestId('license-state')).toHaveText(tr('en', 'desktop.license.state.trial'));
  await expect(page.getByTestId('activation-code')).toHaveText(/^PMS1-/);
  await page.locator('#license-text').fill('this is not a license');
  await page.getByTestId('activate-license').click();
  await expect(page.getByRole('alert')).toHaveText(tr('en', 'errors.LICENSE.INVALID'));
  // A license made with another private key (say, a key pair made after this PMS was built):
  // pasted as Notepad saves it, and chosen as a UTF-16 file, it is still read as a license and
  // the message says which kind of problem it is.
  const foreign = foreignLicense();
  await page.locator('#license-text').fill('\uFEFF' + foreign.slice(0, 80) + '\r\n' + foreign.slice(80) + '\r\n');
  await page.getByTestId('activate-license').click();
  await expect(page.getByRole('alert')).toHaveText(tr('en', 'errors.LICENSE.WRONG_KEY'));
  await page.locator('#license-file').setInputFiles({
    name: 'shop.lic', mimeType: 'text/plain',
    buffer: Buffer.concat([Buffer.from([0xff, 0xfe]), Buffer.from(foreign, 'utf16le')]),
  });
  await expect(page.locator('#license-text')).toHaveValue(foreign);
  await page.getByTestId('activate-license').click();
  await expect(page.getByRole('alert')).toHaveText(tr('en', 'errors.LICENSE.WRONG_KEY'));

  await openSettings(page, 'printers');
  // A browser has no printer list: only the desktop window does.
  await expect(page.getByTestId('printer-settings')).toContainText(tr('en', 'desktop.printers.notInWindow'));

  await openSettings(page, 'support');
  const download = page.waitForEvent('download');
  await page.getByTestId('export-logs').click();
  expect((await download).suggestedFilename()).toMatch(/\.zip$/);

  for (const lang of LANGS) {
    await setUserLanguage(page, lang);
    for (const section of ['backups', 'license', 'printers', 'support']) {
      await openSettings(page, section, lang);
      await page.waitForLoadState('networkidle').catch(() => undefined);
      // Folder paths, the activation code and the recovery key are this PC's data, shown left to right.
      const pcData = (await page.locator('bdi[dir="ltr"], .activation-code, .recovery-key-box').allTextContents()).map(text => text.trim());
      await expectTranslated(page, lang, ['e2e', ...pcData]);
    }
  }
});

test('restoring a backup puts the data back and signs everyone out', async ({ page }) => {
  watchCsp(page);
  await signIn(page, OWNER.newPassword);
  await setUserLanguage(page, 'en');
  await openSettings(page, 'backups');
  await page.getByTestId('backup-row').first().getByRole('button', { name: tr('en', 'desktop.backups.restore') }).click();
  await page.getByTestId('confirm-restore').click();
  await expect(page).toHaveURL(/\/login\?restored/);
  await expect(page.getByTestId('shop-restored')).toBeVisible();
  // The backup was made after the password change: the new password still signs in.
  await signIn(page, OWNER.newPassword);
  await setUserLanguage(page, 'en');
  await openSettings(page, 'backups');
  // The restore backed up what it replaced first.
  await expect(page.getByTestId('backup-row')).toHaveCount(2);
});

test('nothing on any screen was blocked by the Content-Security-Policy', () => {
  expect(cspErrors).toEqual([]);
});
