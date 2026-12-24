import { APIRequestContext, expect, test } from '@playwright/test';
import { apiContext, registerTenant, signInWithStorage } from './support/api';
import { tr } from './support/i18n';
import { findUntranslated, watchConsole } from './support/scanner';
import { field, modal, rows } from './support/ui';

/**
 * Second regression pass (2026-12-24), in each language with Arabic data:
 * - NEW-02: "+ New item" on a supplier invoice, with nothing scanned and a category without attributes,
 *   builds the SKU from the item's name, so it saves without typing one;
 * - NEW-03: Adjust Stock and Transfer Stock close with Escape while the user has changed nothing (the
 *   dialog picking the first item isn't a change), and stay open once something was changed.
 */

async function ok<T>(p: ReturnType<APIRequestContext['get']>): Promise<T> {
  const r = await p;
  if (!r.ok()) throw new Error(`seed failed: ${r.status()} ${await r.text()}`);
  return ((await r.json()) as { data: T }).data;
}

for (const lang of ['ar', 'en'] as const) {
  const t = (key: string, params: Record<string, string | number> = {}) => tr(lang, key, params);
  const main = 'الفرع الرئيسي';
  const category = 'بقالة';
  const supplier = 'شركة النور للتوريدات';

  test(`a new item without a scan or attributes gets its SKU from its name (${lang})`, async ({ page }) => {
    const org = `سوبر ماركت ${Date.now().toString(36)}-${lang}`;
    const session = await registerTenant({ lang, organizationName: org, storeName: main });
    const api = await apiContext(session.token);
    await ok(api.post('category', { data: { name: category } }));
    await ok(api.post('suppliers', { data: { name: supplier } }));
    await api.dispose();
    const problems = watchConsole(page);
    await signInWithStorage(page, session);

    await page.goto('/purchases/invoice');
    await field(page, t('purchases.supplier')).selectOption({ label: supplier });
    await field(page, t('purchases.deliverTo')).selectOption({ label: main });
    await page.getByRole('button', { name: `+ ${t('purchases.quickCreate.open')}` }).click();
    const dialog = page.locator('.quick-product');
    await field(dialog, t('purchases.quickCreate.name')).fill('شاي أسود');
    await expect(field(dialog, t('fields.sku'))).toHaveValue('شاي-أسود');
    // It follows the name until the user types their own.
    await field(dialog, t('purchases.quickCreate.name')).fill('شاي أخضر');
    await expect(field(dialog, t('fields.sku'))).toHaveValue('شاي-أخضر');
    expect(await findUntranslated(page, lang, { data: [org, main, category, supplier, 'شاي أخضر', 'شاي-أخضر'] })).toEqual([]);

    await field(dialog, t('purchases.quickCreate.price')).fill('45');
    await dialog.getByRole('button', { name: t('purchases.quickCreate.save') }).click();
    await expect(dialog).toHaveCount(0);
    await expect(rows(page)).toHaveCount(1);
    await expect(page.getByLabel(t('purchases.editor.costOf', { sku: 'شاي-أخضر' }))).toBeVisible();
    expect(problems).toEqual([]);
  });

  test(`Adjust and Transfer close with Escape until something is changed (${lang})`, async ({ page }) => {
    const session = await registerTenant({ lang, organizationName: `مخزن ${Date.now().toString(36)}-${lang}`, storeName: main });
    const api = await apiContext(session.token);
    await ok(api.post('category', { data: { name: category } }));
    await ok(api.post('product', { data: { name: 'أرز مصري', category, sku: 'RICE', price: 40, cost: 30, status: 'active' } }));
    await ok(api.post('store', { data: { name: 'فرع المعادي', isActive: true } }));
    await api.dispose();
    const problems = watchConsole(page);
    await signInWithStorage(page, session);
    await page.goto('/inventory');

    for (const [button, select, quantity] of [
      ['inventory.adjustStock', '#adjust-item', '#adjust-quantity'],
      ['inventory.transferStock', '#transfer-item', '#transfer-quantity'],
    ]) {
      const open = page.getByRole('button', { name: t(button), exact: true });
      await open.click();
      // The first item has been picked for the user.
      await expect(modal(page).locator(`${select} option:checked`)).toContainText('أرز مصري');
      await page.keyboard.press('Escape');
      await expect(modal(page)).toHaveCount(0);

      await open.click();
      await expect(modal(page).locator(`${select} option:checked`)).toContainText('أرز مصري');
      await modal(page).locator(quantity).fill('3');
      await page.keyboard.press('Escape');
      await expect(modal(page)).toContainText(t('common.unsavedHint'));
      await modal(page).getByRole('button', { name: t('common.cancel') }).click();
      await expect(modal(page)).toHaveCount(0);
    }
    expect(problems).toEqual([]);
  });
}
