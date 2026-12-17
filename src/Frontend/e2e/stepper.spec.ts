import { APIRequestContext, Page, expect, test } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { apiContext, registerTenant, signInWithStorage } from './support/api';
import { Lang, tr } from './support/i18n';
import { watchConsole } from './support/scanner';

/**
 * The shared quantity stepper (<app-number-stepper>): − and + around the field, both stopping at the
 * bounds, typed values clamped only where the page asks for it (returns) and otherwise kept and
 * flagged (stock transfer), the arrow keys still working, and no browser spinner on any number
 * field. Checked on the return wizard and the stock adjustment and transfer dialogs, in both languages.
 */

const run = Date.now().toString(36);

async function ok<T>(p: ReturnType<APIRequestContext['get']>): Promise<T> {
  const r = await p;
  if (!r.ok()) throw new Error(`seed failed: ${r.status()} ${await r.text()}`);
  return ((await r.json()) as { data: T }).data;
}

/** Every number field on the page draws no browser spinner. */
async function expectNoNativeSpinners(page: Page): Promise<void> {
  const appearances = await page.locator('input[type=number]').evaluateAll(inputs =>
    inputs.map(i => getComputedStyle(i).appearance));
  expect(appearances.length).toBeGreaterThan(0);
  expect(appearances.every(a => a === 'textfield')).toBe(true);
}

for (const lang of ['ar', 'en'] as const satisfies readonly Lang[]) {
  const t = (key: string, params?: Record<string, string | number>) => tr(lang, key, params);

  test(`quantity stepper on returns and stock adjustment (${lang})`, async ({ page }) => {
    const problems = watchConsole(page);
    const session = await registerTenant({ lang, organizationName: `عداد ${run} ${lang}` });
    const api = await apiContext(session.token);
    await ok(api.post('category', { data: { name: 'ملابس' } }));
    const product = 'قميص قطن أبيض';
    await ok(api.post('product', { data: { name: product, category: 'ملابس', sku: `STP-${run}`, price: 100, cost: 40, status: 'active' } }));
    const storeId = (await ok<{ items: { id: string }[] }>(api.get('store'))).items[0].id;
    const [variant] = (await ok<{ items: { variantId: string }[] }>(api.get(`inventory/stockable?storeId=${storeId}`))).items;
    await ok(api.post('inventory/adjust', { data: { variantId: variant.variantId, storeId, quantityChange: 10, reason: 'seed' } }));
    const sale = await ok<{ number: string }>(api.post('pos/checkout', {
      data: { id: randomUUID(), storeId, lines: [{ variantId: variant.variantId, quantity: 3 }], payments: [{ method: 'card', amount: 300 }] },
    }));
    await api.dispose();
    await signInWithStorage(page, session);

    // Return wizard: 0..3, one row.
    await page.goto('/returns');
    await page.getByRole('button', { name: t('returns.new') }).click();
    const wizard = page.locator('.return-wizard');
    await wizard.getByLabel(t('returns.wizard.receiptNumber')).fill(`#${sale.number}`);
    await wizard.getByRole('button', { name: t('returns.wizard.find') }).click();
    const qty = wizard.getByRole('spinbutton', { name: t('returns.wizard.returnQtyFor', { product }) });
    const stepper = wizard.locator('app-number-stepper');
    const down = stepper.getByRole('button', { name: t('common.stepper.decrease') });
    const up = stepper.getByRole('button', { name: t('common.stepper.increase') });

    await expect(qty).toHaveValue('0');
    await expect(down).toBeDisabled();
    await expectNoNativeSpinners(page);

    // − sits at the inline start, + at the inline end, whatever the direction.
    const [downBox, upBox] = [await down.boundingBox(), await up.boundingBox()];
    expect(lang === 'ar' ? downBox!.x > upBox!.x : downBox!.x < upBox!.x).toBe(true);

    for (let i = 0; i < 3; i++) await up.click();
    await expect(qty).toHaveValue('3');
    await expect(up).toBeDisabled();
    await expect(down).toBeEnabled();
    await expect(wizard.locator('.wizard-total')).toContainText('300');

    await down.click();
    await expect(qty).toHaveValue('2');

    // Typed past the maximum: the return wizard clamps, back to 3 when the field is left.
    await qty.fill('9');
    await qty.press('Tab');
    await expect(qty).toHaveValue('3');

    // The field is still a spinbutton for the keyboard.
    await qty.press('ArrowDown');
    await expect(qty).toHaveValue('2');

    // Stock adjustment dialog: a labelled field with a minimum of 1.
    await page.goto('/inventory');
    await page.getByRole('button', { name: t('inventory.adjust'), exact: true }).first().click();
    const dialog = page.getByRole('dialog');
    const adjust = dialog.getByLabel(t('fields.quantity'), { exact: true });
    await expect(adjust).toHaveValue('1');
    await expect(dialog.getByRole('button', { name: t('common.stepper.decrease') })).toBeDisabled();
    await dialog.getByRole('button', { name: t('common.stepper.increase') }).click();
    await expect(adjust).toHaveValue('2');
    await expectNoNativeSpinners(page);
    // The dialog now has unsaved changes, so Escape is ignored: cancel it.
    await dialog.getByRole('button', { name: t('common.cancel'), exact: true }).click();
    await expect(dialog).toBeHidden();

    // Stock transfer: a typed amount over what's on hand (7) is kept and flagged, never quietly
    // lowered — the server's "not enough stock" message is what the user must see.
    await page.getByRole('button', { name: t('inventory.transfer'), exact: true }).first().click();
    const transfer = page.getByRole('dialog').getByLabel(t('fields.quantity'), { exact: false });
    await transfer.fill('50');
    await transfer.press('Tab');
    await expect(transfer).toHaveValue('50');
    await expect(transfer).toHaveAttribute('aria-invalid', 'true');
    await expect(page.getByRole('dialog').getByRole('button', { name: t('common.stepper.increase') })).toBeDisabled();

    expect(problems).toEqual([]);
  });
}

/**
 * Every other screen with a number field: the settings (tax rate, loyalty thresholds and points),
 * the product form, the expense form and the promotion form (the purchase editor is covered with its lines elsewhere). None of
 * them may draw the browser's own up/down spinner, in either language.
 */
for (const lang of ['ar', 'en'] as const satisfies readonly Lang[]) {
  test(`no browser spinner on any number field (${lang})`, async ({ page }) => {
    test.setTimeout(120_000);
    const t = (key: string) => tr(lang, key);
    const session = await registerTenant({ lang, organizationName: `أرقام ${run} ${lang}` });
    await signInWithStorage(page, session);
    const problems = watchConsole(page);

    const screens: [string, (() => Promise<void>)?][] = [
      ['/settings', () => page.getByRole('button', { name: t('settings.sections.taxes') }).click()],
      ['/settings', () => page.getByRole('button', { name: t('settings.sections.loyalty') }).click()],
      ['/products', () => page.getByRole('button', { name: t('products.add') }).click()],
      ['/expenses', () => page.getByRole('button', { name: t('expenses.add') }).first().click()],
      ['/pricing', () => page.getByRole('button', { name: t('pricing.new') }).first().click()],
    ];
    for (const [route, open] of screens) {
      await page.goto(route);
      await open?.();
      await expect(page.locator('input[type=number]').first(), `${route} shows a number field`).toBeVisible();
      await expectNoNativeSpinners(page);
    }
    expect(problems).toEqual([]);
  });
}
