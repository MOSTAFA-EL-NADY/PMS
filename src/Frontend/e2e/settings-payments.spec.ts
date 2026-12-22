import { APIRequestContext, expect, test } from '@playwright/test';
import { apiContext, registerTenant, seedCatalog, signInWithStorage } from './support/api';
import { LANGS, Lang, tr } from './support/i18n';
import { findUntranslated, watchConsole } from './support/scanner';

/**
 * Settings → Payment methods, in English and Arabic: cash is always on, the owner turns the card off
 * (it survives a reload), and the till then offers cash and wallet only; the API refuses a card sale
 * with a coded error. Data is typed in the other language on purpose: it shows as typed.
 */

const run = Date.now().toString(36);

async function ok<T>(p: ReturnType<APIRequestContext['get']>): Promise<T> {
  const r = await p;
  if (!r.ok()) throw new Error(`request failed: ${r.status()} ${await r.text()}`);
  return ((await r.json()) as { data: T }).data;
}

for (const lang of LANGS) {
  const other: Lang = lang === 'ar' ? 'en' : 'ar';

  test(`turning the card off takes it off the till (${lang})`, async ({ page }) => {
    const problems = watchConsole(page);
    const session = await registerTenant({ lang });
    const catalog = { category: other === 'ar' ? 'مشروبات' : 'Drinks', product: other === 'ar' ? 'قهوة تركي' : 'Turkish coffee', sku: `PM-${run}-${lang}` };
    await seedCatalog(session, catalog);
    const data = [session.user.tenantName, session.user.username, catalog.category, `${catalog.category} 2`, catalog.product, catalog.sku];
    await signInWithStorage(page, session);
    const api = await apiContext(session.token);

    await page.goto('/settings');
    await page.locator('.settings-nav-item', { hasText: tr(lang, 'settings.sections.payments') }).click();
    await expect(page.locator('.placeholder-msg')).toHaveCount(0);
    const card = page.locator('#pm-card');
    await expect(card).toBeChecked();
    await expect(page.locator('#pm-wallet')).toBeChecked();
    await expect(page.getByText(tr(lang, 'settings.payments.cashHint'))).toBeVisible();
    expect(await findUntranslated(page, lang, { data })).toEqual([]);

    await card.uncheck();
    await page.locator('#save-payment-methods').click();
    await expect(page.getByText(tr(lang, 'settings.payments.saved'))).toBeVisible();
    await page.reload();
    await page.locator('.settings-nav-item', { hasText: tr(lang, 'settings.sections.payments') }).click();
    await expect(page.locator('#pm-card')).not.toBeChecked();
    await expect(page.locator('#pm-wallet')).toBeChecked();
    const settings = await ok<{ cardEnabled: boolean; walletEnabled: boolean }>(api.get('pos/settings'));
    expect([settings.cardEnabled, settings.walletEnabled]).toEqual([false, true]);

    // The till: cash and wallet only.
    await page.goto('/pos');
    await page.locator('.product-tile', { hasText: catalog.product }).click();
    await page.locator('.pay-btn').click();
    const methods = page.getByRole('dialog', { name: tr(lang, 'pos.payment') }).locator('.payment-methods [role="radio"]');
    await expect(methods).toHaveText([tr(lang, 'sales.payment.cash'), tr(lang, 'sales.payment.wallet')]);
    expect(await findUntranslated(page, lang, { data })).toEqual([]);

    // The API refuses a card sale too.
    // The branch that sells: seedCatalog also adds a warehouse, which never sells (and may sort first).
    const stores = await ok<{ items: { id: string; isWarehouse: boolean }[] }>(api.get('store'));
    const till = stores.items.find(s => !s.isWarehouse)!;
    const item = await ok<{ variantId: string }>(api.get(`pos/items/scan?storeId=${till.id}&code=${encodeURIComponent(catalog.sku)}`));
    const refused = await api.post('pos/checkout', { data: {
      storeId: till.id, lines: [{ variantId: item.variantId, quantity: 1 }], payments: [{ method: 'card', amount: 120 }],
    } });
    expect(refused.status()).toBe(400);
    expect(((await refused.json()) as { errors: { code: string }[] }).errors[0].code).toBe('PAYMENT.METHOD_DISABLED');
    await api.dispose();

    expect(problems).toEqual([]);
  });
}
