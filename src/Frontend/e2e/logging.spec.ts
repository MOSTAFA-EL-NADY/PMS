import { expect, test } from '@playwright/test';
import { registerTenant, signInWithStorage } from './support/api';
import { LANGS, tr } from './support/i18n';

/**
 * Logging (docs/logging-plan.md), in English and Arabic:
 * - an error the app didn't catch is sent to the server log (POST /api/client-logs) with the
 *   screen it happened on (no query string), and the server takes it;
 * - before sign-in nothing is sent;
 * - when the API fails unexpectedly, the message names the reference that finds it in the log.
 */

for (const lang of LANGS) {
  test(`an uncaught browser error reaches the server log (${lang})`, async ({ page }) => {
    const session = await registerTenant({ lang });
    await signInWithStorage(page, session);
    await page.goto('/sales?search=secret-search');
    await expect(page.locator('html')).toHaveAttribute('dir', lang === 'ar' ? 'rtl' : 'ltr');
    // The report names the screen it happened on, so that screen must be open first.
    await expect(page.getByRole('heading', { level: 1, name: tr(lang, 'sales.history.title') })).toBeVisible();

    const sent = page.waitForRequest(r => r.url().includes('/api/client-logs') && r.method() === 'POST');
    const answered = page.waitForResponse(r => r.url().includes('/api/client-logs'));
    // Thrown outside Angular, like a library's callback would.
    await page.evaluate(() => setTimeout(() => { throw new Error('e2e-logging-boom'); }));

    const body = (await sent).postDataJSON() as { errors: { message: string; route: string; language: string; count: number }[] };
    const error = body.errors.find(e => e.message.includes('e2e-logging-boom'));
    expect(error).toBeTruthy();
    expect(error!.route).toBe('/sales');
    expect(JSON.stringify(body)).not.toContain('secret-search');
    expect(error!.language).toBe(lang);
    expect((await answered).status()).toBe(200);
  });

  test(`an unexpected API failure shows its reference (${lang})`, async ({ page }) => {
    const session = await registerTenant({ lang });
    await signInWithStorage(page, session);
    const reference = 'e2eRef12345';
    await page.route(/\/api\/pos\/orders(\?|$)/, route => route.fulfill({
      status: 500,
      contentType: 'application/json',
      body: JSON.stringify({ success: false, errors: [{ code: 'COMMON.UNEXPECTED', devMessage: 'boom' }], traceId: reference }),
    }));

    await page.goto('/sales');

    const expected = tr(lang, 'errors.COMMON.UNEXPECTED_WITH_REFERENCE', { reference: 'REF' }).split('REF')[0].trim();
    const message = page.getByText(expected);
    await expect(message).toBeVisible();
    await expect(message).toContainText(reference);
  });
}

test('before sign-in, browser errors stay in the browser', async ({ page }) => {
  let sent = false;
  page.on('request', r => { if (r.url().includes('/api/client-logs')) sent = true; });
  await page.goto('/login');
  await page.evaluate(() => setTimeout(() => { throw new Error('e2e-logging-anonymous'); }));
  // Longer than the app's gathering delay (CLIENT_LOGS.flushDelayMs).
  await page.waitForTimeout(3000);
  expect(sent).toBe(false);
});
