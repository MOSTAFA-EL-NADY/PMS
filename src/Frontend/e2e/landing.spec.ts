import { expect, test } from '@playwright/test';
import { registerTenant, signInWithStorage } from './support/api';
import { Lang, tr } from './support/i18n';

/**
 * The public landing page (web edition). A visitor at `/` reads what PMS does and the plan; the
 * "Start your free trial" link carries the cycle to the sign-up, which shows it. A signed-in user
 * at `/` still lands on their own screen. English and Arabic, and a phone's width. The prices
 * themselves, as the admin sets them, are checked in e2e/admin/admin-landing.spec.ts.
 */
for (const lang of ['en', 'ar'] as Lang[]) {
  test.describe(`landing page (${lang})`, () => {
    test.beforeEach(async ({ page }) => {
      await page.addInitScript(l => localStorage.setItem('pms_lang', l), lang);
    });

    test('a visitor reads what PMS does and starts a trial', async ({ page }) => {
      await page.goto('/');
      await expect(page).toHaveURL(/\/$/);
      await expect(page.locator('html')).toHaveAttribute('dir', lang === 'ar' ? 'rtl' : 'ltr');
      await expect(page.locator('h1')).toHaveText(tr(lang, 'landing.hero.title'));
      await expect(page).toHaveTitle(new RegExp(tr(lang, 'landing.title')));
      await expect(page.locator('#features h3')).toHaveCount(4);
      // The plan's panel shows the price from the API, or says the prices are being set.
      const panel = page.getByTestId('price-panel');
      await expect(panel).toHaveAttribute('aria-busy', 'false');
      await expect(panel.getByTestId('plan-price').or(panel.getByTestId('price-soon')).first()).toBeVisible();

      // A question opens.
      await page.getByText(tr(lang, 'landing.faq.offline.q')).click();
      await expect(page.getByText(tr(lang, 'landing.faq.offline.a'))).toBeVisible();

      // The hero's button goes to sign-up; with a cycle, the sign-up says which.
      await page.getByTestId('hero-start').click();
      await expect(page).toHaveURL(/\/register(\?cycle=(monthly|yearly))?$/);
      await page.goto('/register?cycle=yearly');
      await expect(page.getByTestId('chosen-cycle')).toHaveText(tr(lang, 'auth.register.chosenCycle.yearly'));
    });

    test('fits a phone and keeps the sign-in one tap away', async ({ page }) => {
      await page.setViewportSize({ width: 390, height: 844 });
      await page.goto('/');
      await expect(page.locator('h1')).toBeVisible();
      const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
      expect(overflow, 'the page scrolls sideways on a phone').toBeLessThanOrEqual(1);
      await page.getByTestId('landing-sign-in').click();
      await expect(page).toHaveURL(/\/login$/);
    });

    test('a signed-in user at / lands on their own screen', async ({ page }) => {
      const owner = await registerTenant({ lang });
      await signInWithStorage(page, owner);
      await page.goto('/');
      await expect(page).toHaveURL(/\/dashboard$/);
    });
  });
}
