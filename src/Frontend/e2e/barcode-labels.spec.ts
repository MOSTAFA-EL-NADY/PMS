import { APIRequestContext, Page, expect, test } from '@playwright/test';
import { apiContext, registerTenant, Session, signInWithStorage } from './support/api';
import { Lang, tr } from './support/i18n';
import { findUntranslated, watchConsole } from './support/scanner';
import { field } from './support/ui';

/**
 * Barcodes and labels around a purchase invoice (phase 2):
 * - "Generate barcode" fills an empty barcode with the tenant's next internal EAN-13 (200…), on the
 *   product form and in the "new item" dialog; a typed or scanned barcode still works as before.
 * - On an invoice, a cost different from an item's current one offers a new selling price: keep
 *   it, take the suggested one (same margin ratio) or type another; the choice is saved with it.
 * - After receiving, "Print labels" prints a sticker per unit received (roll or A4), each with the
 *   item's name, price and barcode — the SKU where it has none.
 * In Arabic and English, with Arabic data.
 */

const run = Date.now().toString(36);
const VIEWPORTS = { desktop: { width: 1440, height: 900 }, phone: { width: 390, height: 844 } };

/** The first internal barcodes a tenant gets: 200 + 000000001 / 000000002 + check digit. */
const FIRST_INTERNAL = '2000000000015';
const SECOND_INTERNAL = '2000000000022';

interface Shop {
  org: string; session: Session; api: APIRequestContext; supplier: string;
  shirt: { name: string; sku: string; barcode: string };
  bag: { name: string; sku: string };
}

async function ok<T>(p: ReturnType<APIRequestContext['get']>): Promise<T> {
  const r = await p;
  if (!r.ok()) throw new Error(`seed failed: ${r.status()} ${await r.text()}`);
  return ((await r.json()) as { data: T }).data;
}

/** Two items — a shirt with a barcode (100, cost 50) and a bag without one (80, cost 40) — and a supplier. */
async function seed(lang: Lang, size: string): Promise<Shop> {
  const tag = `${run}-${lang}-${size}`;
  const org = `ملصقات ${tag}`;
  const session = await registerTenant({ lang, organizationName: org, storeName: 'الفرع الرئيسي' });
  const api = await apiContext(session.token);
  await ok(api.post('category', { data: { name: 'ملابس' } }));
  // A valid EAN-13 (check digit 1), so the shirt's labels print as EAN-13.
  const shirt = { name: 'قميص قطن أبيض', sku: `SHIRT-${tag}`, barcode: '6221234567891' };
  const bag = { name: 'شنطة جلد بني', sku: `BAG-${tag}` };
  await ok(api.post('product', { data: { name: shirt.name, category: 'ملابس', sku: shirt.sku, barcode: shirt.barcode, price: 100, cost: 50, status: 'active' } }));
  await ok(api.post('product', { data: { name: bag.name, category: 'ملابس', sku: bag.sku, price: 80, cost: 40, status: 'active' } }));
  const supplier = 'مصنع الدلتا للملابس';
  await ok(api.post('suppliers', { data: { name: supplier } }));
  return { org, session, api, supplier, shirt, bag };
}

interface Looked { sku: string; sellingPrice: number; costPrice: number }
const lookup = (shop: Shop, code: string) => ok<Looked>(shop.api.get(`purchase-orders/variants/lookup?code=${encodeURIComponent(code)}`));

async function scan(page: Page, lang: Lang, code: string) {
  const box = page.getByLabel(tr(lang, 'purchases.scan.label'));
  await expect(box).toBeEnabled();
  await box.fill(code);
  await box.press('Enter');
}

/** Captures what the label print frame would print, instead of opening the print dialog. */
async function capturePrint(page: Page) {
  await page.evaluate(() => {
    const append = Node.prototype.appendChild;
    Node.prototype.appendChild = function <T extends Node>(this: Node, child: T): T {
      const result = append.call(this, child) as T;
      if (child instanceof HTMLIFrameElement && child.contentWindow) {
        const frame = child;
        child.contentWindow.print = () => {
          const doc = frame.contentDocument!;
          (window as unknown as { printed: unknown }).printed = {
            labels: doc.querySelectorAll('.lbl').length,
            bars: Array.from(doc.querySelectorAll('svg')).map(s => s.getAttribute('data-symbology')),
            css: doc.querySelector('style')?.textContent ?? '',
            text: doc.body.innerText,
            dir: doc.documentElement.dir,
          };
        };
      }
      return result;
    };
  });
}

for (const lang of ['ar', 'en'] as const) {
  test(`barcodes, new selling prices on an invoice and labels (${lang})`, async ({ browser }) => {
    test.setTimeout(180_000);
    const shop = await seed(lang, 'desktop');
    const context = await browser.newContext({ viewport: VIEWPORTS.desktop });
    const page = await context.newPage();
    const problems = watchConsole(page);
    await signInWithStorage(page, shop.session);
    const t = (key: string, params: Record<string, string | number> = {}) => tr(lang, key, params);

    // ---- Products: the bag has no barcode, so its row offers "Generate barcode". ----
    await page.goto('/products');
    await page.locator('tr', { hasText: shop.bag.name }).getByRole('button', { name: t('common.edit') }).click();
    const form = page.locator('.modal-panel');
    const generate = form.getByTestId('generate-barcode');
    await expect(generate).toHaveCount(1);
    await expect(generate).toHaveText(t('products.barcode.generate'));
    await generate.click();
    const barcodeBox = form.getByLabel(t('fields.barcode'), { exact: true });
    await expect(barcodeBox).toHaveValue(FIRST_INTERNAL);
    // The code is in the box and the button has gone; the box stays editable.
    await expect(generate).toHaveCount(0);
    await expect(barcodeBox).toBeEditable();
    await form.getByRole('button', { name: t('products.save') }).click();
    await expect(form).toHaveCount(0);
    expect((await lookup(shop, FIRST_INTERNAL)).sku).toBe(shop.bag.sku);

    // ---- Invoice: costs change, so each line offers a new selling price. ----
    await page.goto('/purchases/invoice');
    await field(page, t('purchases.supplier')).selectOption({ label: shop.supplier });
    await field(page, t('purchases.deliverTo')).selectOption({ index: 1 });
    await scan(page, lang, shop.shirt.barcode);
    await scan(page, lang, FIRST_INTERNAL);
    await expect(page.getByLabel(t('purchases.editor.costOf', { sku: shop.bag.sku }))).toBeVisible();
    await expect(page.locator('.price-row')).toHaveCount(0);

    // Shirt: 50 → 60. Kept by default; the suggestion keeps the margin ratio: 100 × 60 / 50 = 120.
    await page.getByLabel(t('purchases.editor.costOf', { sku: shop.shirt.sku })).fill('60');
    const shirtRow = page.getByTestId(`price-row-${shop.shirt.sku}`);
    await expect(shirtRow).toBeVisible();
    const shirtChoices = shirtRow.getByRole('radiogroup', { name: t('purchases.priceSuggest.groupLabel', { sku: shop.shirt.sku }) });
    await expect(shirtChoices.getByRole('radio', { name: new RegExp(t('purchases.priceSuggest.keep')) })).toBeChecked();
    await expect(shirtRow.locator('.choice', { hasText: t('purchases.priceSuggest.keep') })).toContainText('100.00');
    await expect(shirtRow.locator('.choice', { hasText: t('purchases.priceSuggest.suggested') })).toContainText('120.00');
    await shirtRow.locator('.choice', { hasText: t('purchases.priceSuggest.suggested') }).click();
    await expect(shirtChoices.getByRole('radio', { name: new RegExp(t('purchases.priceSuggest.suggested')) })).toBeChecked();

    // Bag: 40 → 50, and the shop types its own price. Below the new cost it warns; 0 is refused.
    await page.getByLabel(t('purchases.editor.costOf', { sku: shop.bag.sku })).fill('50');
    const bagRow = page.getByTestId(`price-row-${shop.bag.sku}`);
    await bagRow.locator('.choice-custom').click();
    const customPrice = bagRow.getByLabel(t('purchases.priceSuggest.customOf', { sku: shop.bag.sku }));
    await expect(customPrice).toHaveValue('100');
    await customPrice.fill('45');
    await expect(bagRow.getByText(t('purchases.priceSuggest.belowCost'))).toBeVisible();
    await customPrice.fill('0');
    await page.getByRole('button', { name: t('purchases.invoice.saveAndReceive') }).click();
    await expect(page.locator('.po-actions').locator('..').getByRole('alert')).toHaveText(t('purchases.editor.errors.newPrice'));
    await customPrice.fill('95');
    await expect(bagRow.getByText(t('purchases.priceSuggest.belowCost'))).toHaveCount(0);

    // Back to the old cost: no offer, and nothing to change.
    await page.getByLabel(t('purchases.editor.costOf', { sku: shop.shirt.sku })).fill('50');
    await expect(shirtRow).toHaveCount(0);
    await page.getByLabel(t('purchases.editor.costOf', { sku: shop.shirt.sku })).fill('60');
    await shirtRow.locator('.choice', { hasText: t('purchases.priceSuggest.suggested') }).click();

    // A new item from an unknown code: "Generate barcode" puts the next internal code in its box.
    const unknown = `NEW-${run}-${lang}`;
    await scan(page, lang, unknown);
    const dialog = page.locator('.quick-product');
    await expect(dialog).toBeVisible();
    await expect(field(dialog, t('fields.barcode'))).toHaveValue(unknown);
    await dialog.getByRole('button', { name: t('products.barcode.generate') }).click();
    await expect(field(dialog, t('fields.barcode'))).toHaveValue(SECOND_INTERNAL);
    await field(dialog, t('purchases.quickCreate.name')).fill('حزام جلد أسود');
    await field(dialog, t('purchases.quickCreate.price')).fill('30');
    await field(dialog, t('purchases.unitCost')).fill('20');
    await dialog.getByRole('button', { name: t('purchases.quickCreate.save') }).click();
    await expect(dialog).toHaveCount(0);
    await page.getByLabel(t('purchases.editor.quantityOf', { sku: shop.shirt.sku })).fill('2');
    await page.getByLabel(t('purchases.editor.quantityOf', { sku: unknown })).fill('3');

    expect(await findUntranslated(page, lang, {
      data: [shop.org, 'الفرع الرئيسي', shop.supplier, shop.shirt.name, shop.shirt.sku, shop.bag.name, shop.bag.sku, 'حزام جلد أسود', unknown],
    })).toEqual([]);

    // The confirmation says two selling prices change too.
    await page.getByRole('button', { name: t('purchases.invoice.saveAndReceive') }).click();
    const confirm = page.getByRole('alertdialog', { name: t('purchases.invoice.confirmTitle') });
    await expect(confirm).toContainText(t('purchases.priceSuggest.confirmPrices', { count: 2 }));
    await confirm.getByRole('button', { name: t('purchases.invoice.receive'), exact: true }).click();
    await expect(page.getByRole('heading', { name: /PO-\d+/ })).toContainText(t('purchases.status.Received'));

    // The prices went in with the invoice; the new item keeps the generated barcode.
    expect((await lookup(shop, shop.shirt.barcode)).sellingPrice).toBe(120);
    expect((await lookup(shop, shop.bag.sku)).sellingPrice).toBe(95);
    const belt = await lookup(shop, SECOND_INTERNAL);
    expect(belt.sku).toBe(unknown);
    expect(belt.sellingPrice).toBe(30);

    // ---- Labels: one per unit received, at the new prices. ----
    const open = page.getByTestId('print-labels');
    await expect(open).toHaveText(t('purchases.labels.open'));
    await expect(open).toHaveClass(/btn-primary/);
    await open.click();
    const labels = page.locator('.labels-panel');
    await expect(labels).toBeVisible();
    await expect(labels.locator('tbody tr')).toHaveCount(3);
    await expect(labels.getByLabel(t('purchases.labels.countOf', { sku: shop.shirt.sku }))).toHaveValue('2');
    await expect(labels.getByLabel(t('purchases.labels.countOf', { sku: shop.bag.sku }))).toHaveValue('1');
    await expect(labels.getByLabel(t('purchases.labels.countOf', { sku: unknown }))).toHaveValue('3');
    await expect(labels.getByTestId('labels-summary')).toHaveText(t('purchases.labels.summary', { count: 6 }));

    // The preview is the first item's sticker (lines come by name, so the belt): name, price, its EAN-13 drawn as bars.
    const preview = labels.locator('.preview-stage .lbl');
    await expect(preview).toHaveCount(1);
    await expect(preview).toContainText('حزام جلد أسود');
    await expect(preview).toContainText('30.00');
    await expect(preview).toContainText(SECOND_INTERNAL);
    await expect(preview.locator('svg')).toHaveAttribute('data-symbology', 'ean13');
    expect(await findUntranslated(page, lang, {
      data: [shop.org, 'الفرع الرئيسي', shop.supplier, shop.shirt.name, shop.shirt.sku, shop.bag.name, shop.bag.sku, 'حزام جلد أسود', unknown],
    })).toEqual([]);

    // Skip the bag (0), switch to A4: 5 labels on one sheet; the choice is kept for next time.
    await labels.getByLabel(t('purchases.labels.countOf', { sku: shop.bag.sku })).fill('0');
    await labels.locator('.size-option', { hasText: t('purchases.labels.a4') }).click();
    await expect(labels.getByTestId('labels-summary')).toHaveText(t('purchases.labels.summaryA4', { count: 5, sheets: 1 }));
    expect(await page.evaluate(() => localStorage.getItem('pms.labelSize'))).toBe('a4');

    // Too many labels for one print: refused with a reason.
    await labels.getByLabel(t('purchases.labels.countOf', { sku: unknown })).fill('1500');
    await expect(labels.getByRole('alert')).toHaveText(t('purchases.labels.tooMany', { max: '1,000' }) /* shown through appNumber */);
    await expect(labels.getByRole('button', { name: t('purchases.labels.print'), exact: true })).toBeDisabled();
    await labels.getByLabel(t('purchases.labels.countOf', { sku: unknown })).fill('3');

    // Print: 5 stickers on an A4 page, each with bars, in the user's language direction.
    await capturePrint(page);
    await labels.getByRole('button', { name: t('purchases.labels.print'), exact: true }).click();
    const printed = (await (await page.waitForFunction(() => (window as unknown as { printed?: unknown }).printed)).jsonValue()) as {
      labels: number; bars: string[]; css: string; text: string; dir: string;
    };
    expect(printed.labels).toBe(5);
    expect(printed.bars).toEqual(['ean13', 'ean13', 'ean13', 'ean13', 'ean13']);
    expect(printed.css).toContain('size: A4');
    expect(printed.text).toContain(shop.shirt.name);
    expect(printed.text).toContain(SECOND_INTERNAL);
    expect(printed.text).toContain('120.00'); // the shirt's new price, not the old 100
    expect(printed.text).not.toContain(shop.bag.name);
    expect(printed.dir).toBe(lang === 'ar' ? 'rtl' : 'ltr');
    // The rendered copy is gone from the page once handed to the printer.
    await expect(page.locator('.print-host')).toHaveCount(0);

    await labels.getByRole('button', { name: t('common.close'), exact: true }).last().click();
    await expect(labels).toHaveCount(0);
    expect(problems).toEqual([]);
    await context.close();
    await shop.api.dispose();
  });
}

test('labels: an item without a barcode prints its SKU as Code 128, on a roll (ar, phone)', async ({ browser }) => {
  test.setTimeout(120_000);
  const lang: Lang = 'ar';
  const shop = await seed(lang, 'phone');
  const t = (key: string, params: Record<string, string | number> = {}) => tr(lang, key, params);
  // The bag goes in by API with a higher cost; the invoice keeps its price.
  const bag = await lookup(shop, shop.bag.sku) as Looked & { variantId: string };
  const storeId = (await ok<{ items: { id: string }[] }>(shop.api.get('store'))).items[0].id;
  const supplierId = (await ok<{ items: { id: string; name: string }[] }>(shop.api.get('suppliers'))).items[0].id;
  const po = await ok<{ id: string }>(shop.api.post('purchase-orders/invoices', {
    data: { id: crypto.randomUUID(), supplierId, storeId, lines: [{ variantId: bag.variantId, quantity: 4, unitCost: 41 }] },
  }));

  const context = await browser.newContext({ viewport: VIEWPORTS.phone });
  const page = await context.newPage();
  const problems = watchConsole(page);
  await signInWithStorage(page, shop.session);
  await page.goto(`/purchases/${po.id}`);
  await page.getByTestId('print-labels').click();
  const labels = page.locator('.labels-panel');
  await expect(labels.getByText(t('purchases.labels.skuInstead'))).toBeVisible();
  await expect(labels.getByText(t('purchases.labels.withoutBarcode', { count: 1 }))).toBeVisible();
  await expect(labels.getByTestId('labels-summary')).toHaveText(t('purchases.labels.summary', { count: 4 }));
  await expect(labels.locator('.preview-stage .lbl svg')).toHaveAttribute('data-symbology', 'code128');
  await expect(labels.locator('.preview-stage .lbl')).toContainText(shop.bag.sku);
  await expect(labels.locator('.preview-stage .lbl')).toContainText('80.00');

  await capturePrint(page);
  await labels.getByRole('button', { name: t('purchases.labels.print'), exact: true }).click();
  const printed = (await (await page.waitForFunction(() => (window as unknown as { printed?: unknown }).printed)).jsonValue()) as {
    labels: number; css: string;
  };
  expect(printed.labels).toBe(4);
  expect(printed.css).toContain('size: 50mm 25mm');

  // Nothing is wider than the phone's screen.
  expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(0);
  expect(problems).toEqual([]);
  await context.close();
  await shop.api.dispose();
});
