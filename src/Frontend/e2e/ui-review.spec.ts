import { APIRequestContext, expect, test } from '@playwright/test';
import { apiContext, registerTenant, signInWithStorage, testPassword } from './support/api';
import { tr } from './support/i18n';
import { watchConsole } from './support/scanner';

/**
 * Follow-ups from the UI/UX review: the currency picked at registration (default EGP) and the
 * dashboard's low-stock card following the store picker.
 */

const ar = (key: string, params?: Record<string, string | number>) => tr('ar', key, params);
const en = (key: string, params?: Record<string, string | number>) => tr('en', key, params);

const run = `${Date.now().toString(36)}`;

/** Same Intl locale the app uses for Arabic (Western digits) — see LocaleFormatService. */
const AR_LOCALE = 'ar-EG-u-nu-latn';

test('registering in Arabic defaults the currency to EGP and amounts show in it', async ({ page }) => {
  const problems = watchConsole(page);
  await page.addInitScript(() => {
    if (!localStorage.getItem('pms_lang')) localStorage.setItem('pms_lang', 'ar');
  });

  await page.goto('/register');
  await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');

  // The picker defaults to EGP, named in the UI language by the browser's Intl data.
  const currency = page.locator('#currency');
  await expect(currency).toHaveValue('EGP');
  const egpName = await page.evaluate(locale => new Intl.DisplayNames(locale, { type: 'currency' }).of('EGP'), AR_LOCALE);
  await expect(currency.locator('option:checked')).toHaveText(`${egpName} (EGP)`);
  await expect(page.getByText(ar('auth.register.currencyHint'))).toBeVisible();
  await expect(page.locator('label[for="currency"]')).toHaveText(ar('auth.register.currency'));

  await page.locator('#org').fill(`متجر العملة ${run}`);
  await page.locator('#fullName').fill('منى أحمد');
  await page.locator('#email').fill(`e2e-currency-${run}@example.test`);
  await page.locator('#password').fill(testPassword());

  const registered = page.waitForResponse(r => r.url().endsWith('/api/auth/register') && r.request().method() === 'POST');
  await page.getByRole('button', { name: ar('auth.register.submit') }).click();
  const response = await registered;
  expect(response.ok()).toBe(true);
  expect((await response.json()).data.user.currencyCode).toBe('EGP');

  // A fresh tenant has no sales: the dashboard's net sales reads zero, formatted in EGP.
  await expect(page).toHaveURL(/\/dashboard$/);
  const [zeroEgp, zeroUsd] = await page.evaluate(locale => ['EGP', 'USD'].map(c =>
    new Intl.NumberFormat(locale, { style: 'currency', currency: c }).format(0)), AR_LOCALE);
  await expect(page.getByTestId('kpi-net-sales')).toHaveText(zeroEgp);
  expect(zeroEgp).not.toBe(zeroUsd);

  expect(problems).toEqual([]);
});

test('dashboard low-stock alerts follow the selected store', async ({ page }) => {
  const problems = watchConsole(page);
  const session = await registerTenant({ lang: 'en', organizationName: `Alerts ${run}`, storeName: 'Downtown' });
  const api = await apiContext(session.token);
  const ok = async <T>(p: ReturnType<APIRequestContext['get']>): Promise<T> => {
    const r = await p;
    if (!r.ok()) throw new Error(`seed failed: ${r.status()} ${await r.text()}`);
    return ((await r.json()) as { data: T }).data;
  };

  // Two products, each low (under the default reorder point) at a different store.
  await ok(api.post('category', { data: { name: 'Shoes' } }));
  for (const [name, sku] of [['Runner', `RUN-${run}`], ['Loafer', `LOF-${run}`]])
    await ok(api.post('product', { data: { name, category: 'Shoes', sku, price: 80, cost: 30, status: 'active' } }));
  await ok(api.post('store', { data: { name: 'Uptown', isWarehouse: false, isActive: true } }));
  const stores = (await ok<{ items: { id: string; name: string }[] }>(api.get('store'))).items;
  const downtown = stores.find(s => s.name === 'Downtown')!;
  const uptown = stores.find(s => s.name === 'Uptown')!;
  const variants = (await ok<{ items: { variantId: string; sku: string }[] }>(api.get(`inventory/stockable?storeId=${downtown.id}`))).items;
  const variant = (sku: string) => variants.find(v => v.sku === sku)!.variantId;
  for (const [sku, storeId, qty] of [[`RUN-${run}`, downtown.id, 3], [`LOF-${run}`, uptown.id, 4]] as const)
    await ok(api.post('inventory/adjust', { data: { variantId: variant(sku), storeId, quantityChange: qty, reason: 'seed' } }));
  await api.dispose();

  await signInWithStorage(page, session);
  await page.goto('/dashboard');
  const count = page.getByTestId('low-stock-count');
  const listed = () => page.locator('.alert-item').evaluateAll(items => items.map(i => i.getAttribute('data-sku')).sort());
  const storeSelect = page.getByRole('combobox', { name: en('pos.store') });

  // All stores: each item is low at one store and was never stocked at the other (out there).
  await expect(count).toHaveText('4');
  await expect.poll(listed).toEqual([`LOF-${run}`, `LOF-${run}`, `RUN-${run}`, `RUN-${run}`].sort());

  // One store at a time: only that store's alerts — its low item, and the other one at 0.
  await storeSelect.selectOption({ label: 'Uptown' });
  await expect(count).toHaveText('2');
  await expect.poll(listed).toEqual([`LOF-${run}`, `RUN-${run}`].sort());
  await expect(page.locator('.alert-item').filter({ hasText: 'Uptown' })).toHaveCount(2);
  await expect(page.locator('.alert-item').filter({ hasText: 'Downtown' })).toHaveCount(0);

  await storeSelect.selectOption({ label: 'Downtown' });
  await expect(count).toHaveText('2');
  await expect.poll(listed).toEqual([`LOF-${run}`, `RUN-${run}`].sort());

  await storeSelect.selectOption({ label: en('sales.history.allStores') });
  await expect(count).toHaveText('4');

  expect(problems).toEqual([]);
});
