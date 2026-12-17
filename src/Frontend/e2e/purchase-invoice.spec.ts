import { APIRequestContext, Page, expect, test } from '@playwright/test';
import { apiContext, registerTenant, Session, signInWithStorage } from './support/api';
import { Lang, tr } from './support/i18n';
import { findUntranslated, watchConsole } from './support/scanner';
import { field, rows } from './support/ui';

/**
 * Entering a supplier's invoice by scanning: a known barcode goes onto the invoice (scanned twice →
 * quantity 2), an unknown one opens "New item" and the new item goes onto the invoice, and "Save
 * and receive" puts it all into stock and owes the total to the supplier. The same supplier
 * invoice number can't be recorded twice. In English and Arabic, on a desktop and a phone.
 */

const run = Date.now().toString(36);
const VIEWPORTS = { desktop: { width: 1440, height: 900 }, phone: { width: 390, height: 844 } };

interface Shop { org: string; session: Session; api: APIRequestContext; storeId: string; supplier: string; barcode: string; sku: string }

async function ok<T>(p: ReturnType<APIRequestContext['get']>): Promise<T> {
  const r = await p;
  if (!r.ok()) throw new Error(`seed failed: ${r.status()} ${await r.text()}`);
  return ((await r.json()) as { data: T }).data;
}

/** A shop with one item (with a barcode, 3 in stock) and one supplier — Arabic data in both languages. */
async function seed(lang: Lang, size: string): Promise<Shop> {
  const tag = `${run}-${lang}-${size}`;
  const org = `فواتير ${tag}`;
  const session = await registerTenant({ lang, organizationName: org, storeName: 'الفرع الرئيسي' });
  const api = await apiContext(session.token);
  await ok(api.post('category', { data: { name: 'مشروبات' } }));
  const sku = `TEA-${tag}`;
  // Unique per tenant only, so the same barcode is fine in every run.
  const barcode = '6221031490017';
  await ok(api.post('product', { data: { name: 'شاي أخضر ٢٥ فتلة', category: 'مشروبات', sku, barcode, price: 45, cost: 30, status: 'active' } }));
  const storeId = (await ok<{ items: { id: string }[] }>(api.get('store'))).items[0].id;
  const variant = (await ok<{ items: { variantId: string; sku: string }[] }>(api.get(`inventory/stockable?storeId=${storeId}`))).items[0];
  await ok(api.post('inventory/adjust', { data: { variantId: variant.variantId, storeId, quantityChange: 3, reason: 'seed' } }));
  const supplier = 'شركة النيل للتوزيع';
  await ok(api.post('suppliers', { data: { name: supplier } }));
  return { org, session, api, storeId, supplier, barcode, sku };
}

async function onHand(shop: Shop, sku: string): Promise<number> {
  const items = (await ok<{ items: { sku: string; storeId: string; onHand: number }[] }>(
    shop.api.get(`inventory?search=${encodeURIComponent(sku)}&pageSize=50`))).items;
  return items.find(i => i.sku === sku && i.storeId === shop.storeId)?.onHand ?? 0;
}

async function scan(page: Page, lang: Lang, code: string) {
  const box = page.getByLabel(tr(lang, 'purchases.scan.label'));
  await expect(box).toBeEnabled();
  await box.fill(code);
  await box.press('Enter');
}

for (const lang of ['ar', 'en'] as const) {
  for (const [size, viewport] of Object.entries(VIEWPORTS)) {
    test(`purchase invoice: scan, add a new item, receive into stock (${lang}, ${size})`, async ({ browser }) => {
      test.setTimeout(180_000);
      const shop = await seed(lang, size);
      const context = await browser.newContext({ viewport });
      const page = await context.newPage();
      const problems = watchConsole(page);
      await signInWithStorage(page, shop.session);
      const t = (key: string, params: Record<string, string | number> = {}) => tr(lang, key, params);

      // From the purchases list, "Purchase invoice" opens the invoice screen, with the scan box focused.
      // Each "new" button says when to use it, visibly and as its accessible description.
      await page.goto('/purchases');
      const newPo = page.getByRole('link', { name: t('purchases.new'), exact: true });
      const newInvoice = page.getByRole('link', { name: t('purchases.invoice.new') });
      await expect(newPo).toHaveAccessibleDescription(t('purchases.newHint'));
      await expect(newInvoice).toHaveAccessibleDescription(t('purchases.invoice.newHint'));
      await expect(page.getByText(t('purchases.invoice.newHint'))).toBeVisible();
      expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(0);
      await newInvoice.click();
      await expect(page).toHaveURL(/\/purchases\/invoice$/);
      await expect(page.getByRole('heading', { name: t('purchases.invoice.title') })).toBeVisible();
      await expect(page.getByLabel(t('purchases.scan.label'))).toBeFocused();

      // The notice says stock goes in on save, naming the store (the only one, so already chosen).
      const notice = page.getByRole('note');
      await expect(notice).toContainText(t('purchases.invoice.noticeTitle', { store: 'الفرع الرئيسي' }));
      await field(page, t('purchases.supplier')).selectOption({ label: shop.supplier });
      await field(page, t('purchases.deliverTo')).selectOption({ index: 1 });
      await expect(notice).toContainText(t('purchases.invoice.noticeTitle', { store: 'الفرع الرئيسي' }));
      await field(page, t('purchases.invoice.number')).fill('ف-٧٧');

      // The same barcode twice → one line, quantity 2, at the item's last cost.
      await scan(page, lang, shop.barcode);
      await expect(rows(page)).toHaveCount(1);
      await scan(page, lang, shop.barcode);
      await expect(page.getByLabel(t('purchases.editor.quantityOf', { sku: shop.sku }))).toHaveValue('2');
      await expect(page.getByLabel(t('purchases.editor.costOf', { sku: shop.sku }))).toHaveValue('30');

      // A code no item has: "New item", prefilled with the code; name and category are required.
      const unknown = `0${Date.now()}`.slice(-13);
      await scan(page, lang, unknown);
      const dialog = page.locator('.quick-product');
      await expect(dialog).toBeVisible();
      await expect(dialog).toContainText(unknown);
      await expect(field(dialog, t('fields.barcode'))).toHaveValue(unknown);
      await expect(field(dialog, t('fields.sku'))).toHaveValue(unknown);
      await dialog.getByRole('button', { name: t('purchases.quickCreate.save') }).click();
      await expect(dialog.getByRole('alert')).toHaveText(t('purchases.quickCreate.errors.name'));
      await field(dialog, t('purchases.quickCreate.name')).fill('عصير مانجو ١ لتر');
      // One category exists, so it's already chosen; add a new one instead.
      await dialog.getByRole('button', { name: `+ ${t('purchases.quickCreate.newCategory')}` }).click();
      await dialog.getByPlaceholder(t('purchases.quickCreate.newCategoryPlaceholder')).fill('عصائر');
      await field(dialog, t('purchases.quickCreate.price')).fill('35');
      await field(dialog, t('purchases.unitCost')).fill('27.5');
      expect(await findUntranslated(page, lang, { data: [shop.org, 'الفرع الرئيسي', shop.supplier, 'شاي أخضر ٢٥ فتلة', shop.sku, 'ف-٧٧', 'عصير مانجو ١ لتر', 'عصائر', unknown] })).toEqual([]);
      await dialog.getByRole('button', { name: t('purchases.quickCreate.save') }).click();
      await expect(dialog).toHaveCount(0);
      await expect(rows(page)).toHaveCount(2);
      await expect(page.getByLabel(t('purchases.editor.costOf', { sku: unknown }))).toHaveValue('27.5');
      await expect(page.getByLabel(t('purchases.scan.label'))).toBeFocused();
      await page.getByLabel(t('purchases.editor.quantityOf', { sku: unknown })).fill('12');

      // 2 × 30 + 12 × 27.50 = 390.00; "Save and receive" asks first.
      await expect(page.locator('.po-totals .grand')).toContainText('390.00');
      await page.getByRole('button', { name: t('purchases.invoice.saveAndReceive') }).click();
      const confirm = page.getByRole('alertdialog', { name: t('purchases.invoice.confirmTitle') });
      await expect(confirm).toContainText(shop.supplier);
      await expect(confirm).toContainText('390.00');
      await confirm.getByRole('button', { name: t('purchases.invoice.receive'), exact: true }).click();

      // The detail page: received, with the supplier's invoice number; stock is in; it's owed.
      await expect(page.getByRole('heading', { name: /PO-\d+/ })).toContainText(t('purchases.status.Received'));
      await expect(page.locator('.facts-card')).toContainText('ف-٧٧');
      await expect(page.locator('.receipt')).toHaveCount(1);
      expect(await onHand(shop, shop.sku)).toBe(5);
      expect(await onHand(shop, unknown)).toBe(12);
      const suppliers = await ok<{ items: { name: string; owed: number }[] }>(shop.api.get('suppliers'));
      expect(suppliers.items.find(s => s.name === shop.supplier)?.owed).toBe(390);

      // A purchase order (goods not here yet) has no such notice.
      await page.goto('/purchases/new');
      await expect(page.getByRole('heading', { name: t('purchases.editor.newTitle') })).toBeVisible();
      await expect(page.getByRole('note')).toHaveCount(0);

      // The same invoice number from the same supplier is refused.
      await page.goto('/purchases/invoice');
      await field(page, t('purchases.supplier')).selectOption({ label: shop.supplier });
      await field(page, t('purchases.deliverTo')).selectOption({ index: 1 });
      await field(page, t('purchases.invoice.number')).fill('ف-٧٧');
      await scan(page, lang, shop.sku.toLowerCase());
      await expect(rows(page)).toHaveCount(1);
      await page.getByRole('button', { name: t('purchases.invoice.saveAndReceive') }).click();
      await page.getByRole('alertdialog').getByRole('button', { name: t('purchases.invoice.receive'), exact: true }).click();
      await expect(page.locator('.po-actions').locator('..').getByRole('alert'))
        .toHaveText(t('errors.PURCHASE.INVOICE_NUMBER_TAKEN', { number: 'ف-٧٧' }));
      expect(await onHand(shop, shop.sku)).toBe(5);

      // Nothing on the page is wider than the screen.
      expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(0);
      expect(problems).toEqual([]);
      await context.close();
      await shop.api.dispose();
    });
  }
}
