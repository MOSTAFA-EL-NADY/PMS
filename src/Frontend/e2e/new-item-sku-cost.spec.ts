import { randomUUID } from 'crypto';
import { APIRequestContext, Locator, Page, expect, test } from '@playwright/test';
import { apiContext, registerTenant, Session, signInWithStorage } from './support/api';
import { Lang, tr } from './support/i18n';
import { findUntranslated, watchConsole } from './support/scanner';
import { field, rows } from './support/ui';

/**
 * Three purchase fixes, in English and Arabic:
 * - the "New item" dialog scrolls: with category attributes added, the prices below them and the
 *   footer's Save button can still be reached, on a short desktop window and on a phone;
 * - an item added with attributes gets a SKU built from its name and their values, in the dialog
 *   and on the product form, until the user types a SKU of their own — every word in its own place,
 *   in Arabic as in English ("بنطلون-ميلتون-L-كحلي"), and an older SKU keeps its root;
 * - receiving at another cost moves the item's cost to the weighted average of the stock on hand
 *   and the units received, while a sale made before keeps the cost it was sold at.
 */

const run = Date.now().toString(36);
const VIEWPORTS = { desktop: { width: 1366, height: 600 }, phone: { width: 390, height: 664 } };

interface Shop { org: string; session: Session; api: APIRequestContext; storeId: string; supplier: string }

async function ok<T>(p: ReturnType<APIRequestContext['get']>): Promise<T> {
  const r = await p;
  if (!r.ok()) throw new Error(`seed failed: ${r.status()} ${await r.text()}`);
  return ((await r.json()) as { data: T }).data;
}

async function seed(lang: Lang, tag: string): Promise<Shop> {
  const org = `مشتريات ${run}-${lang}-${tag}`;
  const session = await registerTenant({ lang, organizationName: org, storeName: 'الفرع الرئيسي' });
  const api = await apiContext(session.token);
  const storeId = (await ok<{ items: { id: string }[] }>(api.get('store'))).items[0].id;
  const supplier = 'مصنع الدلتا للملابس';
  await ok(api.post('suppliers', { data: { name: supplier } }));
  // One category to start with, so "New category" is a choice in the dialog.
  await ok(api.post('category', { data: { name: 'مشروبات' } }));
  return { org, session, api, storeId, supplier };
}

/** A category with one attribute ("المقاس"), as the categories screen would make it. */
async function categoryWithSize(shop: Shop, name: string): Promise<void> {
  const id = await ok<string>(shop.api.post('category', { data: { name } }));
  await ok(shop.api.post(`category/${id}/attributes`, { data: { key: 'size', label: 'المقاس' } }));
}

async function openInvoice(page: Page, lang: Lang, shop: Shop) {
  await page.goto('/purchases/invoice');
  await field(page, tr(lang, 'purchases.supplier')).selectOption({ label: shop.supplier });
  await field(page, tr(lang, 'purchases.deliverTo')).selectOption({ index: 1 });
}

async function scan(page: Page, lang: Lang, code: string) {
  const box = page.getByLabel(tr(lang, 'purchases.scan.label'));
  await expect(box).toBeEnabled();
  await box.fill(code);
  await box.press('Enter');
}

/** The panel fits the window, its body scrolls, and the footer stays on screen. */
async function expectScrollableDialog(page: Page, dialog: Locator, save: Locator) {
  const panel = await dialog.boundingBox();
  const viewport = page.viewportSize()!;
  expect(panel!.y + panel!.height).toBeLessThanOrEqual(viewport.height + 1);
  const body = dialog.locator('.modal-body');
  const sizes = await body.evaluate(el => ({ scroll: el.scrollHeight, client: el.clientHeight, overflow: getComputedStyle(el).overflowY }));
  expect(sizes.overflow).toBe('auto');
  expect(sizes.scroll).toBeGreaterThan(sizes.client);
  await expect(save).toBeInViewport();
}

for (const lang of ['ar', 'en'] as const) {
  for (const [size, viewport] of Object.entries(VIEWPORTS)) {
    test(`new item: the dialog scrolls and the SKU comes from the attributes (${lang}, ${size})`, async ({ browser }) => {
      test.setTimeout(150_000);
      const shop = await seed(lang, `dlg-${size}`);
      const t = (key: string, params: Record<string, string | number> = {}) => tr(lang, key, params);
      const context = await browser.newContext({ viewport });
      const page = await context.newPage();
      const problems = watchConsole(page);
      await signInWithStorage(page, shop.session);
      await openInvoice(page, lang, shop);

      const code = `62${Date.now()}`.slice(0, 13);
      await scan(page, lang, code);
      const dialog = page.locator('.quick-product');
      const save = dialog.getByRole('button', { name: t('purchases.quickCreate.save') });
      await expect(dialog).toBeVisible();
      // No attributes yet: the scanned code is the SKU.
      await expect(field(dialog, t('fields.sku'))).toHaveValue(code);

      // The case from the report: a new category with three attribute rows.
      await field(dialog, t('purchases.quickCreate.name')).fill('بنطلون ميلتون');
      await dialog.getByRole('button', { name: `+ ${t('purchases.quickCreate.newCategory')}` }).click();
      await dialog.getByPlaceholder(t('purchases.quickCreate.newCategoryPlaceholder')).fill('بناطيل');
      for (let i = 0; i < 3; i++) await dialog.getByRole('button', { name: `+ ${t('purchases.quickCreate.addAttribute')}` }).click();
      await dialog.getByLabel(t('purchases.quickCreate.attributeNameN', { n: 1 })).fill('المقاس');
      await dialog.getByLabel(t('purchases.quickCreate.attributeValueN', { n: 1 })).fill('L');
      await dialog.getByLabel(t('purchases.quickCreate.attributeNameN', { n: 2 })).fill('اللون');
      await dialog.getByLabel(t('purchases.quickCreate.attributeValueN', { n: 2 })).fill('كحلي');

      // The prices and the barcode/SKU sit below the attributes: the body scrolls to them and the
      // Save button never leaves the screen.
      await expectScrollableDialog(page, dialog, save);
      const cost = field(dialog, t('purchases.unitCost'));
      await cost.scrollIntoViewIfNeeded();
      await expect(cost).toBeInViewport();
      await field(dialog, t('purchases.quickCreate.price')).fill('250');
      await cost.fill('180');

      // SKU: the name, then each value, in the rows' order.
      const sku = field(dialog, t('fields.sku'));
      await sku.scrollIntoViewIfNeeded();
      await expect(sku).toHaveValue('بنطلون-ميلتون-L-كحلي');
      await expect(field(dialog, t('fields.barcode'))).toHaveValue(code);
      // A SKU of one's own is kept when a value changes; clearing it brings the built one back.
      await sku.fill('PNT-NAVY');
      await dialog.getByLabel(t('purchases.quickCreate.attributeValueN', { n: 1 })).fill('XL');
      await expect(sku).toHaveValue('PNT-NAVY');
      await sku.fill('');
      await expect(sku).toHaveValue('بنطلون-ميلتون-XL-كحلي');
      await dialog.getByRole('button', { name: t('purchases.quickCreate.removeAttribute', { n: 2 }) }).click();
      await expect(sku).toHaveValue('بنطلون-ميلتون-XL');

      expect(await findUntranslated(page, lang, {
        data: [shop.org, 'الفرع الرئيسي', shop.supplier, 'مشروبات', 'بنطلون ميلتون', 'بناطيل', 'المقاس', 'اللون', 'كحلي', 'XL', 'بنطلون-ميلتون-XL', code],
      })).toEqual([]);
      await save.scrollIntoViewIfNeeded();
      await save.click();
      await expect(dialog).toHaveCount(0);
      await expect(rows(page)).toHaveCount(1);
      await expect(page.getByLabel(t('purchases.editor.costOf', { sku: 'بنطلون-ميلتون-XL' }))).toHaveValue('180');

      // The next item in that category: one value field, and the SKU follows it.
      const code2 = `63${Date.now()}`.slice(0, 13);
      await scan(page, lang, code2);
      await expect(dialog).toBeVisible();
      await dialog.locator('#qp-category').selectOption({ label: 'بناطيل' });
      await field(dialog, t('purchases.quickCreate.name')).fill('بنطلون جينز');
      await field(dialog, 'المقاس').fill('32');
      await expect(field(dialog, t('fields.sku'))).toHaveValue('بنطلون-جينز-32');
      await field(dialog, t('purchases.quickCreate.price')).fill('300');
      await save.scrollIntoViewIfNeeded();
      await save.click();
      await expect(dialog).toHaveCount(0);
      await expect(rows(page)).toHaveCount(2);

      expect(problems).toEqual([]);
      await context.close();
      await shop.api.dispose();
    });
  }

  test(`product form: a new variant's SKU follows the name and its attribute values (${lang})`, async ({ browser }) => {
    test.setTimeout(120_000);
    const shop = await seed(lang, 'form');
    await categoryWithSize(shop, 'قمصان');
    const t = (key: string, params: Record<string, string | number> = {}) => tr(lang, key, params);
    const context = await browser.newContext({ viewport: { width: 1440, height: 900 } });
    const page = await context.newPage();
    const problems = watchConsole(page);
    await signInWithStorage(page, shop.session);
    await page.goto('/products');
    await page.getByRole('button', { name: t('products.add') }).click();
    const form = page.locator('.product-modal');
    await field(form, t('products.name')).fill('قميص كتان');
    await form.locator('#product-category').selectOption({ label: 'قمصان' });
    await form.locator('#product-price').fill('120');
    const skuBox = form.getByRole('textbox', { name: t('fields.sku'), exact: true }).first();
    const sizeBox = form.getByRole('textbox', { name: 'المقاس', exact: true }).first();
    await expect(skuBox).toHaveValue('');
    await sizeBox.fill('XL');
    await expect(skuBox).toHaveValue('قميص-كتان-XL');

    // A second row with the same value doesn't collide.
    await form.getByRole('button', { name: `+ ${t('products.addVariant')}` }).click();
    await form.getByRole('textbox', { name: 'المقاس', exact: true }).nth(1).fill('XL');
    await expect(form.getByRole('textbox', { name: t('fields.sku'), exact: true }).nth(1)).toHaveValue('قميص-كتان-XL-2');
    await form.getByRole('textbox', { name: 'المقاس', exact: true }).nth(1).fill('M');
    await expect(form.getByRole('textbox', { name: t('fields.sku'), exact: true }).nth(1)).toHaveValue('قميص-كتان-M');

    // Typed by hand, the SKU stays.
    await skuBox.fill('SHIRT-XL');
    await sizeBox.fill('XXL');
    await expect(skuBox).toHaveValue('SHIRT-XL');

    expect(await findUntranslated(page, lang, {
      data: [shop.org, 'الفرع الرئيسي', 'قميص كتان', 'قمصان', 'مشروبات', 'المقاس', 'SHIRT-XL', 'قميص-كتان-M'],
    })).toEqual([]);
    await form.getByRole('button', { name: t('products.save'), exact: true }).click();
    await expect(form).toHaveCount(0);
    const list = await ok<{ items: { sku: string }[] }>(shop.api.get('product?pageSize=200'));
    expect(list.items.map(i => i.sku).sort()).toEqual(['SHIRT-XL', 'قميص-كتان-M'].sort());

    expect(problems).toEqual([]);
    await context.close();
    await shop.api.dispose();
  });

  test(`product form: every word of the name and the values keeps its place, and an older SKU keeps its family (${lang})`, async ({ browser }) => {
    test.setTimeout(120_000);
    const shop = await seed(lang, 'words');
    await categoryWithSize(shop, 'قمصان');
    // Saved before words were separated: its next variants keep the same root.
    await ok(shop.api.post('product', { data: {
      name: 'بنطلون ميلتون', category: 'قمصان', price: 200, cost: 90, status: 'active',
      variants: [{ sku: 'بنطلونميلتون-L', sellingPrice: 200, costPrice: 90, isPrimary: true, isActive: true, attributeValues: { size: 'L' } }],
    } }));
    const t = (key: string, params: Record<string, string | number> = {}) => tr(lang, key, params);
    const context = await browser.newContext({ viewport: { width: 1440, height: 900 } });
    const page = await context.newPage();
    const problems = watchConsole(page);
    await signInWithStorage(page, shop.session);
    await page.goto('/products');

    await page.getByRole('button', { name: t('products.add') }).click();
    const form = page.locator('.product-modal');
    const skuBox = form.getByRole('textbox', { name: t('fields.sku'), exact: true }).first();
    const sizeBox = form.getByRole('textbox', { name: 'المقاس', exact: true }).first();
    await field(form, t('products.name')).fill('Cotton Shirt');
    await form.locator('#product-category').selectOption({ label: 'قمصان' });
    await form.locator('#product-price').fill('120');
    await sizeBox.fill('Extra Large');
    await expect(skuBox).toHaveValue('COTTON-SHIRT-EXTRA-LARGE');
    expect(await skuBox.evaluate(el => el.matches(':dir(ltr)'))).toBe(true);
    // The report's case: an Arabic name of several words, and a value of two words.
    await field(form, t('products.name')).fill('قميص كتان مصري');
    await sizeBox.fill('كبير جدا');
    await expect(skuBox).toHaveValue('قميص-كتان-مصري-كبير-جدا');
    // An Arabic SKU reads right to left, so its words stay in the order they were typed.
    expect(await skuBox.evaluate(el => el.matches(':dir(rtl)'))).toBe(true);

    expect(await findUntranslated(page, lang, {
      data: [shop.org, 'الفرع الرئيسي', 'قميص كتان مصري', 'قمصان', 'مشروبات', 'المقاس', 'كبير جدا', 'قميص-كتان-مصري-كبير-جدا', 'بنطلون ميلتون', 'بنطلونميلتون-L',
        // The seeded product's attribute badge in the list behind the form: key "size" as the API stored it.
        'size: L'],
    })).toEqual([]);
    await form.getByRole('button', { name: t('products.save'), exact: true }).click();
    await expect(form).toHaveCount(0);

    // Editing the older product: the generator takes its root from the SKU it already has.
    await rows(page).filter({ hasText: 'بنطلون ميلتون' }).getByRole('button', { name: t('common.edit') }).click();
    await expect(form).toBeVisible();
    await form.getByRole('button', { name: t('products.matrix.show') }).click();
    await expect(form.locator('#matrix-sku-prefix')).toHaveValue('بنطلونميلتون');
    await form.locator('.matrix-axis', { hasText: 'المقاس' }).locator('input').fill('M');
    await form.getByRole('button', { name: t('products.matrix.generate'), exact: true }).click();
    const skus = form.locator(`.variant-table input[placeholder="${t('fields.sku')}"]`);
    await expect(skus).toHaveCount(2);
    await expect(skus.nth(0)).toHaveValue('بنطلونميلتون-L');
    await expect(skus.nth(1)).toHaveValue('بنطلونميلتون-M');
    await form.getByRole('button', { name: t('products.save'), exact: true }).click();
    await expect(form).toHaveCount(0);

    const list = await ok<{ items: { sku: string }[] }>(shop.api.get('product?pageSize=200'));
    expect(list.items.map(i => i.sku).sort()).toEqual(['بنطلونميلتون-L', 'بنطلونميلتون-M', 'قميص-كتان-مصري-كبير-جدا'].sort());

    expect(problems).toEqual([]);
    await context.close();
    await shop.api.dispose();
  });

  test(`receiving at another cost averages the item's cost; earlier sales keep theirs (${lang})`, async ({ browser }) => {
    test.setTimeout(150_000);
    const shop = await seed(lang, 'cost');
    const t = (key: string, params: Record<string, string | number> = {}) => tr(lang, key, params);
    const sku = `TEA-${run}-${lang}`;
    await ok(shop.api.post('product', { data: { name: 'شاي أخضر', category: 'مشروبات', sku, price: 50, cost: 30, status: 'active' } }));
    const variant = (await ok<{ items: { variantId: string; sku: string }[] }>(shop.api.get(`inventory/stockable?storeId=${shop.storeId}`))).items[0];
    await ok(shop.api.post('inventory/adjust', { data: { variantId: variant.variantId, storeId: shop.storeId, quantityChange: 6, reason: 'seed' } }));
    // One sold at 30 before the new delivery: 5 left.
    const sale = await ok<{ id: string }>(shop.api.post('pos/checkout', {
      data: { id: randomUUID(), storeId: shop.storeId, lines: [{ variantId: variant.variantId, quantity: 1 }], payments: [{ method: 'card', amount: 50 }] },
    }));

    const context = await browser.newContext({ viewport: { width: 1440, height: 900 } });
    const page = await context.newPage();
    const problems = watchConsole(page);
    await signInWithStorage(page, shop.session);
    await openInvoice(page, lang, shop);
    await expect(page.getByText(t('purchases.invoice.intro'))).toBeVisible();
    await scan(page, lang, sku);
    await expect(page.getByLabel(t('purchases.editor.costOf', { sku }))).toHaveValue('30');
    await page.getByLabel(t('purchases.editor.quantityOf', { sku })).fill('5');
    await page.getByLabel(t('purchases.editor.costOf', { sku })).fill('40');
    await page.getByRole('button', { name: t('purchases.invoice.saveAndReceive') }).click();
    await page.getByRole('alertdialog').getByRole('button', { name: t('purchases.invoice.receive'), exact: true }).click();
    await expect(page.getByRole('heading', { name: /PO-\d+/ })).toContainText(t('purchases.status.Received'));

    // (5 × 30 + 5 × 40) / 10 = 35 — on the product form, as its default cost and its variant's cost.
    await page.goto('/products');
    await page.getByRole('row').filter({ hasText: 'شاي أخضر' }).getByRole('button', { name: t('common.edit') }).click();
    const form = page.locator('.product-modal');
    await expect(form.locator('#product-cost')).toHaveValue('35');
    await expect(form.getByRole('spinbutton', { name: t('fields.cost'), exact: true })).toHaveValue('35');
    expect(await findUntranslated(page, lang, { data: [shop.org, 'الفرع الرئيسي', 'شاي أخضر', 'مشروبات', sku] })).toEqual([]);

    // A sale now records 35; the one before keeps 30, so the profit adds both up: 30 + 35.
    await ok(shop.api.post('pos/checkout', {
      data: { id: randomUUID(), storeId: shop.storeId, lines: [{ variantId: variant.variantId, quantity: 1 }], payments: [{ method: 'card', amount: 50 }] },
    }));
    const now = Date.now();
    const iso = (ms: number) => encodeURIComponent(new Date(ms).toISOString());
    const summary = await ok<{ current: { costOfGoods: number; grossProfit: number } }>(
      shop.api.get(`report/summary?from=${iso(now - 3_600_000)}&to=${iso(now + 3_600_000)}`));
    expect(summary.current.costOfGoods).toBe(65);
    expect(summary.current.grossProfit).toBe(35);
    expect(sale.id).toBeTruthy();

    expect(problems).toEqual([]);
    await context.close();
    await shop.api.dispose();
  });
}
