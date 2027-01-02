import { APIRequestContext, expect, test } from '@playwright/test';
import { apiContext, registerTenant, signInWithStorage } from './support/api';
import { LANGS, Lang, tr } from './support/i18n';
import { findUntranslated, watchConsole } from './support/scanner';

/**
 * Settings → General and Security, in English and Arabic: the owner renames the business and sets
 * its phone (data typed in the other language on purpose, it shows as typed), the top bar follows
 * at once and the values survive a reload; an empty name is refused; the currency stays read-only;
 * Security links to the Users screen and to changing one's own password.
 */

const run = Date.now().toString(36);

async function ok<T>(p: ReturnType<APIRequestContext['get']>): Promise<T> {
  const r = await p;
  if (!r.ok()) throw new Error(`request failed: ${r.status()} ${await r.text()}`);
  return ((await r.json()) as { data: T }).data;
}

for (const lang of LANGS) {
  const other: Lang = lang === 'ar' ? 'en' : 'ar';
  const newName = other === 'ar' ? `محل النجار ${run}` : `Naggar Store ${run}`;
  const phone = '+20 100 123 4567';

  test(`owner edits the business name and phone; security links (${lang})`, async ({ page }) => {
    const problems = watchConsole(page);
    const session = await registerTenant({ lang });
    const data = [session.user.tenantName, session.user.username, newName, phone];
    await signInWithStorage(page, session);
    const api = await apiContext(session.token);

    await page.goto('/settings');
    await expect(page.locator('html')).toHaveAttribute('dir', lang === 'ar' ? 'rtl' : 'ltr');
    const name = page.locator('#business-name');
    await expect(name).toHaveValue(session.user.tenantName);
    await expect(page.locator('#tenant-currency')).toHaveAttribute('readonly', '');
    await expect(page.getByText(tr(lang, 'settings.general.currencyHint'))).toBeVisible();
    // The old "coming soon" line is gone from General.
    await expect(page.locator('.placeholder-msg')).toHaveCount(0);

    // An empty name is refused on the page, before any request.
    await name.fill('   ');
    await page.locator('#save-business').click();
    await expect(page.getByText(tr(lang, 'settings.general.businessNameRequired'))).toBeVisible();

    await name.fill(newName);
    await page.locator('#business-phone').fill(phone);
    await page.locator('#save-business').click();
    await expect(page.getByText(tr(lang, 'settings.general.businessSaved'))).toBeVisible();
    // The top bar follows without a reload.
    await expect(page.locator('.topbar-store')).toHaveText(newName);
    expect(await findUntranslated(page, lang, { data })).toEqual([]);

    await page.reload();
    await expect(page.locator('#business-name')).toHaveValue(newName);
    await expect(page.locator('#business-phone')).toHaveValue(phone);
    const general = await ok<{ businessName: string; contactPhone: string | null }>(api.get('settings/general'));
    expect([general.businessName, general.contactPhone]).toEqual([newName, phone]);

    // Security: links, no placeholder; Integrations is gone. Ten sections on the web edition: the
    // nine shop settings and the shop's subscription.
    await expect(page.locator('.settings-nav-item', { hasText: tr(lang, 'settings.sections.security') })).toBeVisible();
    await expect(page.locator('.settings-nav-item', { hasText: tr(lang, 'settings.sections.subscription') })).toBeVisible();
    await expect(page.locator('.settings-nav-item')).toHaveCount(10);
    await page.locator('.settings-nav-item', { hasText: tr(lang, 'settings.sections.security') }).click();
    await expect(page.locator('.placeholder-msg')).toHaveCount(0);
    // Scoped to the section: the sidebar has its own change-password link with the same words in Arabic.
    const security = page.locator('.settings-content');
    await expect(security.getByRole('link', { name: tr(lang, 'settings.security.usersLink') })).toHaveAttribute('href', '/users');
    expect(await findUntranslated(page, lang, { data })).toEqual([]);
    await security.getByRole('link', { name: tr(lang, 'settings.security.passwordLink') }).click();
    await expect(page).toHaveURL(/\/change-password$/);

    expect(problems).toEqual([]);
  });
}
