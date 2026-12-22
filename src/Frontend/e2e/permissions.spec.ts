import { expect, test } from '@playwright/test';
import { apiContext, registerTenant, signInWithStorage } from './support/api';
import { Lang, tr } from './support/i18n';
import { field } from './support/ui';
import { watchConsole } from './support/scanner';

/**
 * Roles and permissions, phase 1: the owner who registers is an Admin with every permission,
 * the API sends that list with the session and on /me, the role is shown translated, and a
 * request the server refuses (403 AUTH.FORBIDDEN) reaches the user as a translated message,
 * never as raw text.
 */

/** Mirrors PMS.SharedKernel/Security/Permissions.All — change both together. */
const ALL_PERMISSIONS = [
  'catalog.cost.view', 'catalog.manage', 'customers.manage', 'expenses.manage', 'inventory.adjust',
  'inventory.transfer', 'inventory.view', 'loyalty.adjust', 'pos.discount.manual', 'pos.discount.unlimited',
  'pos.sell', 'pricing.manage', 'purchasing.manage', 'purchasing.pay', 'purchasing.receive', 'reports.profit',
  'reports.sales', 'returns.create', 'sales.collect', 'sales.view.all', 'sales.void', 'settings.manage', 'stores.manage', 'system.manage', 'users.manage',
].sort();

for (const lang of ['en', 'ar'] as Lang[]) {
  test(`${lang}: the owner is an Admin with every permission, and a refused request is shown translated`, async ({ page }) => {
    const consoleProblems = watchConsole(page);
    const session = await registerTenant({
      lang,
      organizationName: lang === 'ar' ? `متجر الصلاحيات ${Date.now().toString(36)}` : undefined,
      fullName: lang === 'ar' ? 'صاحب المتجر' : 'Store Owner',
    });

    // The session and /me carry the role code and the full permission list.
    const user = session.user as typeof session.user & { permissions: string[] };
    expect(user.role).toBe('Admin');
    expect([...user.permissions].sort()).toEqual(ALL_PERMISSIONS);
    const api = await apiContext(session.token);
    const me = (await (await api.get('auth/me')).json()).data as { role: string; permissions: string[] };
    expect(me.role).toBe('Admin');
    expect([...me.permissions].sort()).toEqual(ALL_PERMISSIONS);
    await api.dispose();

    // The sidebar shows the role in the user's language.
    await signInWithStorage(page, session);
    await page.goto('/settings');
    await expect(page.locator('html')).toHaveAttribute('dir', lang === 'ar' ? 'rtl' : 'ltr');
    await expect(page.locator('.sidebar-footer-role')).toHaveText(tr(lang, 'roles.Admin'));

    // Pretend the server refuses the save: the user sees the translated message, not the API's text.
    await page.route('**/api/tax-rate/default', route => route.request().method() === 'PUT'
      ? route.fulfill({
          status: 403,
          contentType: 'application/json',
          body: JSON.stringify({
            success: false, data: null,
            errors: [{ code: 'AUTH.FORBIDDEN', devMessage: 'You do not have permission to do this.', field: null, params: { permission: 'settings.manage' } }],
          }),
        })
      : route.continue());

    await page.locator('.settings-nav-item', { hasText: tr(lang, 'settings.sections.taxes') }).click();
    await field(page, tr(lang, 'settings.taxes.name')).fill(lang === 'ar' ? 'ضريبة القيمة المضافة' : 'VAT');
    await field(page, tr(lang, 'settings.taxes.defaultRate')).fill('14');
    await page.getByRole('button', { name: tr(lang, 'common.save'), exact: true }).click();
    await expect(page.locator('.error-msg[role="alert"]')).toHaveText(tr(lang, 'errors.AUTH.FORBIDDEN'));
    await expect(page.getByText('You do not have permission to do this.')).toHaveCount(0);

    expect(consoleProblems.filter(p => !p.includes('Failed to load resource'))).toEqual([]);
  });
}
