import { APIRequestContext, expect, test } from '@playwright/test';
import { apiContext, registerTenant, seedCatalog, signInWithStorage } from './support/api';
import { LANGS, Lang, tr } from './support/i18n';
import { findUntranslated, watchConsole } from './support/scanner';

/**
 * Settings → Receipts, in English and Arabic: the preview follows the form as it is typed, the
 * settings survive a reload, and the next sale's printed receipt carries the line under the name,
 * the branch address and the closing message, without the points. Notes are typed in the other
 * language on purpose: they print as typed, while the receipt's labels stay English.
 */

const run = Date.now().toString(36);

async function ok<T>(p: ReturnType<APIRequestContext['get']>): Promise<T> {
  const r = await p;
  if (!r.ok()) throw new Error(`request failed: ${r.status()} ${await r.text()}`);
  return ((await r.json()) as { data: T }).data;
}

for (const lang of LANGS) {
  const other: Lang = lang === 'ar' ? 'en' : 'ar';
  const headerNote = other === 'ar' ? 'الاستبدال خلال 14 يومًا' : 'Exchanges within 14 days';
  const footer = other === 'ar' ? `شكرًا لزيارتكم ${run}` : `See you soon ${run}`;
  const address = other === 'ar' ? '12 شارع الجلاء' : '12 Galaa Street';

  test(`receipt header, footer and what prints (${lang})`, async ({ page }) => {
    const problems = watchConsole(page);
    const session = await registerTenant({ lang });
    const catalog = { category: other === 'ar' ? 'مشروبات' : 'Drinks', product: other === 'ar' ? 'شاي أخضر' : 'Green tea', sku: `RC-${run}-${lang}` };
    await seedCatalog(session, catalog);
    const api = await apiContext(session.token);
    const stores = await ok<{ items: { id: string; name: string; isWarehouse: boolean }[] }>(api.get('store'));
    const shop = stores.items.find(s => !s.isWarehouse)!;
    await ok(api.put(`store/${shop.id}`, { data: { name: shop.name, address, isActive: true } }));
    const data = [session.user.tenantName, session.user.username, catalog.category, `${catalog.category} 2`, catalog.product, catalog.sku,
      shop.name, headerNote, footer, address];
    await signInWithStorage(page, session);

    await page.goto('/settings');
    await page.locator('.settings-nav-item', { hasText: tr(lang, 'settings.sections.receipts') }).click();
    const preview = page.getByTestId('receipt-preview');
    await expect(preview).toContainText('Thank you for your purchase!');
    await expect(page.getByTestId('preview-address')).toHaveText(address);
    await expect(page.getByTestId('preview-points')).toBeVisible();

    await page.locator('#receipt-header-note').fill(headerNote);
    await page.locator('#receipt-footer').fill(footer);
    await page.locator('#receipt-show-points').uncheck();
    // The preview follows before saving.
    await expect(page.getByTestId('preview-header')).toHaveText(headerNote);
    await expect(page.getByTestId('preview-footer')).toHaveText(footer);
    await expect(page.getByTestId('preview-points')).toHaveCount(0);
    expect(await findUntranslated(page, lang, { data })).toEqual([]);

    await page.locator('#save-receipt').click();
    await expect(page.getByText(tr(lang, 'settings.receipts.saved'))).toBeVisible();
    await page.reload();
    await page.locator('.settings-nav-item', { hasText: tr(lang, 'settings.sections.receipts') }).click();
    await expect(page.locator('#receipt-header-note')).toHaveValue(headerNote);
    await expect(page.locator('#receipt-show-points')).not.toBeChecked();

    // The next sale's receipt prints them.
    await page.goto('/pos');
    await page.locator('.product-tile', { hasText: catalog.product }).click();
    await page.locator('.pay-btn').click();
    const dialog = page.getByRole('dialog', { name: tr(lang, 'pos.payment') });
    await dialog.getByRole('radio', { name: tr(lang, 'sales.payment.card') }).click();
    await dialog.getByRole('button', { name: tr(lang, 'pos.completeSale') }).click();
    const receipt = page.locator('.success-screen .receipt-print');
    await expect(receipt).toContainText(headerNote);
    await expect(receipt).toContainText(address);
    await expect(receipt).toContainText(footer);
    await expect(receipt).not.toContainText('Thank you for your purchase!');
    await api.dispose();

    expect(problems).toEqual([]);
  });
}
