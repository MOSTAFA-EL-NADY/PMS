import { Browser, Page, expect, test } from '@playwright/test';
import { registerTenant, signInWithStorage, testPassword } from './support/api';
import { Lang, tr } from './support/i18n';
import { watchConsole } from './support/scanner';
import { field, modal, rows } from './support/ui';

/**
 * Users (RBAC phase 2), in each language: the owner adds a cashier with an Arabic name and a
 * temporary password; the cashier must choose their own password before anything else and then
 * lands on the till; disabling the cashier signs them out with a translated reason.
 */

const TOTAL_PERMISSIONS = 23; // Permissions.All
const CASHIER_PERMISSIONS = 5;
const MANAGER_PERMISSIONS = 18;

for (const lang of ['ar', 'en'] as Lang[]) {
  test.describe.serial(`users in ${lang}`, () => {
    let browser: Browser;
    let admin: Page;
    let cashier: Page;
    let adminProblems: string[];
    let cashierProblems: string[];
    const run = `${Date.now().toString(36)}${lang}`;
    const cashierName = 'كريم حسن';
    const cashierEmail = `e2e-cashier-${run}@example.test`;
    const temporary = testPassword();
    const ownPassword = testPassword();
    const reach = (count: number) => tr(lang, 'users.form.roleReach', { count, total: TOTAL_PERMISSIONS });
    const cashierRow = () => rows(admin).filter({ hasText: cashierName });

    test.beforeAll(async ({ browser: b }) => {
      browser = b;
      const session = await registerTenant({ lang, fullName: lang === 'ar' ? 'صاحب المحل' : 'Shop Owner', storeName: 'الفرع الرئيسي' });
      admin = await browser.newPage({ viewport: { width: 1440, height: 900 } });
      adminProblems = watchConsole(admin);
      await signInWithStorage(admin, session);
      cashier = await browser.newPage({ viewport: { width: 1440, height: 900 } });
      cashierProblems = watchConsole(cashier);
      await cashier.addInitScript(l => { if (!localStorage.getItem('pms_lang')) localStorage.setItem('pms_lang', l); }, lang);
    });

    test.afterAll(async () => {
      const real = (p: string[]) => p.filter(x => !x.includes('Failed to load resource'));
      expect(real(adminProblems)).toEqual([]);
      expect(real(cashierProblems)).toEqual([]);
      await admin.close();
      await cashier.close();
    });

    test('the owner adds a cashier with a temporary password', async () => {
      await admin.goto('/users');
      await expect(admin.locator('html')).toHaveAttribute('dir', lang === 'ar' ? 'rtl' : 'ltr');
      await expect(rows(admin)).toHaveCount(1); // the owner, active

      await admin.getByRole('button', { name: tr(lang, 'users.add') }).click();
      const dialog = modal(admin);
      // Cashier is picked by default, at the only branch, and the dialog says what it may do.
      await expect(dialog.locator('.grants-count')).toHaveText(reach(CASHIER_PERMISSIONS));
      await dialog.locator('.role-option', { hasText: tr(lang, 'roles.Manager') }).click();
      await expect(dialog.locator('.grants-count')).toHaveText(reach(MANAGER_PERMISSIONS));
      await expect(dialog.locator('li.granted', { hasText: tr(lang, 'permissions.sales.void') })).toBeVisible();
      await dialog.locator('.role-option', { hasText: tr(lang, 'roles.Cashier') }).click();
      await expect(dialog.locator('li:not(.granted)', { hasText: tr(lang, 'permissions.sales.void') })).toBeVisible();

      // Client-side checks are translated.
      await dialog.getByRole('button', { name: tr(lang, 'users.create') }).click();
      await expect(dialog.getByRole('alert')).toHaveText(tr(lang, 'users.form.nameRequired'));

      await field(dialog, tr(lang, 'users.form.name')).fill(cashierName);
      await field(dialog, tr(lang, 'fields.email')).fill(cashierEmail);
      await field(dialog, tr(lang, 'users.form.temporaryPassword')).fill(temporary);
      await expect(field(dialog, tr(lang, 'users.branch'))).toHaveValue(/.+/);
      await dialog.getByRole('button', { name: tr(lang, 'users.create') }).click();

      await expect(admin.locator('.notice')).toHaveText(tr(lang, 'users.notice.added', { name: cashierName }));
      await expect(cashierRow()).toContainText(tr(lang, 'roles.Cashier'));
      await expect(cashierRow()).toContainText(tr(lang, 'users.temporaryPassword'));
      await expect(cashierRow()).toContainText(tr(lang, 'users.neverSignedIn'));
    });

    test('the cashier must choose their own password, then lands on the till', async () => {
      await cashier.goto('/login');
      await cashier.locator('#email').fill(cashierEmail);
      await cashier.locator('#password').fill(temporary);
      await cashier.getByRole('button', { name: tr(lang, 'auth.login.submit'), exact: true }).click();

      await expect(cashier).toHaveURL(/\/change-password$/);
      await expect(cashier.getByRole('heading', { name: tr(lang, 'auth.changePassword.temporaryTitle') })).toBeVisible();
      // Nothing else opens until the password is changed.
      await cashier.goto('/dashboard');
      await expect(cashier).toHaveURL(/\/change-password$/);

      await field(cashier, tr(lang, 'auth.changePassword.temporaryPassword')).fill(temporary);
      await field(cashier, tr(lang, 'auth.changePassword.newPassword')).fill(ownPassword);
      await field(cashier, tr(lang, 'auth.changePassword.confirmPassword')).fill(ownPassword + 'x');
      await cashier.getByRole('button', { name: tr(lang, 'auth.changePassword.submit') }).click();
      await expect(cashier.getByRole('alert')).toHaveText(tr(lang, 'auth.changePassword.mismatch'));

      await field(cashier, tr(lang, 'auth.changePassword.confirmPassword')).fill(ownPassword);
      await cashier.getByRole('button', { name: tr(lang, 'auth.changePassword.submit') }).click();
      await expect(cashier).toHaveURL(/\/pos$/);

      await admin.reload();
      await expect(cashierRow()).not.toContainText(tr(lang, 'users.temporaryPassword'));
      await expect(cashierRow()).not.toContainText(tr(lang, 'users.neverSignedIn'));
    });

    test('disabling the cashier signs them out with the reason', async () => {
      await cashierRow().locator('.row-btn', { hasText: tr(lang, 'users.actions.disable') }).click();
      await expect(modal(admin)).toContainText(tr(lang, 'users.disableDialog.body', { name: cashierName }));
      await modal(admin).getByRole('button', { name: tr(lang, 'users.actions.disable') }).click();
      await expect(admin.locator('.notice')).toHaveText(tr(lang, 'users.notice.disabled', { name: cashierName }));
      // Under the default "Active" filter the row leaves the list.
      await expect(cashierRow()).toHaveCount(0);

      // The cashier's next request ends their session, and the login page says why.
      await cashier.goto('/customers');
      await expect(cashier).toHaveURL(/\/login\?reason=AUTH\.USER_DISABLED$/);
      await expect(cashier.locator('.signed-out-note')).toHaveText(tr(lang, 'errors.AUTH.USER_DISABLED'));

      // Signing in again is refused with the same reason.
      await cashier.locator('#email').fill(cashierEmail);
      await cashier.locator('#password').fill(ownPassword);
      await cashier.getByRole('button', { name: tr(lang, 'auth.login.submit'), exact: true }).click();
      await expect(cashier.getByRole('alert')).toHaveText(tr(lang, 'errors.AUTH.USER_DISABLED'));

      // Enabled again from the "Disabled" filter.
      await admin.locator('.status-tab', { hasText: tr(lang, 'users.status.inactive') }).click();
      await cashierRow().locator('.row-btn', { hasText: tr(lang, 'users.actions.enable') }).click();
      await expect(admin.locator('.notice')).toHaveText(tr(lang, 'users.notice.enabled', { name: cashierName }));
    });
  });
}
