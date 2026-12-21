import { APIRequestContext, Page, expect, test } from '@playwright/test';
import { apiContext, registerTenant, Session, signInWithStorage } from './support/api';
import { Lang, tr } from './support/i18n';
import { findUntranslated, watchConsole } from './support/scanner';

/**
 * Print labels from the Products screen (when a price changes, the stock already on the shelf needs
 * new labels; the barcode stays, the POS reads the new price):
 * - "Print labels" is always on the page and takes every item the filters match, on every page,
 *   one label per unit on hand at the branch picked in the dialog (0 for an item that is out there).
 * - "Price changed since <day>" keeps only items whose selling price changed since then (server-side),
 *   with the old price shown beside the new one, and the labels print the new price.
 * In Arabic and English, with Arabic data and two branches.
 */

const run = Date.now().toString(36);
const MAIN = 'الفرع الرئيسي';
const BRANCH = 'فرع المعادى';
const CATEGORY = 'ملابس';

interface Shop {
  org: string; session: Session; api: APIRequestContext;
  shirt: { name: string; sku: string; barcode: string };
  bag: { name: string; sku: string };
  scarf: { name: string; sku: string };
}

async function ok<T>(p: ReturnType<APIRequestContext['get']>): Promise<T> {
  const r = await p;
  if (!r.ok()) throw new Error(`seed failed: ${r.status()} ${await r.text()}`);
  return ((await r.json()) as { data: T }).data;
}

interface ListItem { id: string; variantId: string; sku: string }
interface Detail {
  name: string; category: string; basePrice: number; baseCost: number; status: string;
  variants: { id: string; sku: string; barcode?: string; costPrice: number; sellingPrice: number; isPrimary: boolean; isActive: boolean; attributeValues: Record<string, string> }[];
}

/**
 * A shirt (barcode, 100), a bag (no barcode, 80) and a scarf (60). Main branch: shirt 5, bag 3;
 * "فرع المعادى": shirt 2. Then the shirt's price goes 100 → 120 (a product edit).
 */
async function seed(lang: Lang): Promise<Shop> {
  const tag = `${run}-${lang}`;
  const org = `ملصقات المنتجات ${tag}`;
  const session = await registerTenant({ lang, organizationName: org, storeName: MAIN });
  const api = await apiContext(session.token);
  await ok(api.post('category', { data: { name: CATEGORY } }));
  const shirt = { name: 'قميص قطن أبيض', sku: `SHIRT-${tag}`, barcode: '6221234567891' };
  const bag = { name: 'شنطة جلد بني', sku: `BAG-${tag}` };
  const scarf = { name: 'كوفية صوف', sku: `SCARF-${tag}` };
  await ok(api.post('product', { data: { name: shirt.name, category: CATEGORY, sku: shirt.sku, barcode: shirt.barcode, price: 100, cost: 50, status: 'active' } }));
  await ok(api.post('product', { data: { name: bag.name, category: CATEGORY, sku: bag.sku, price: 80, cost: 40, status: 'active' } }));
  await ok(api.post('product', { data: { name: scarf.name, category: CATEGORY, sku: scarf.sku, price: 60, cost: 25, status: 'active' } }));
  await ok(api.post('store', { data: { name: BRANCH, isWarehouse: false, isActive: true } }));
  const stores = (await ok<{ items: { id: string; name: string }[] }>(api.get('store'))).items;
  const main = stores.find(s => s.name === MAIN)!;
  const branch = stores.find(s => s.name === BRANCH)!;
  const items = (await ok<{ items: ListItem[] }>(api.get('product?pageSize=200'))).items;
  const variant = (sku: string) => items.find(i => i.sku === sku)!;
  const adjust = (sku: string, storeId: string, quantityChange: number) =>
    ok(api.post('inventory/adjust', { data: { variantId: variant(sku).variantId, storeId, quantityChange, reason: 'رصيد افتتاحي' } }));
  await adjust(shirt.sku, main.id, 5);
  await adjust(bag.sku, main.id, 3);
  await adjust(shirt.sku, branch.id, 2);

  // The shirt's price changes on the product form's save endpoint.
  const id = variant(shirt.sku).id;
  const d = await ok<Detail>(api.get(`product/${id}`));
  await ok(api.put(`product/${id}`, {
    data: {
      name: d.name, category: d.category, price: 120, cost: d.baseCost, status: d.status,
      variants: d.variants.map(v => ({ ...v, sellingPrice: 120 })),
    },
  }));
  return { org, session, api, shirt, bag, scarf };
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
          (window as unknown as { printed: unknown }).printed = { labels: doc.querySelectorAll('.lbl').length, text: doc.body.innerText };
        };
      }
      return result;
    };
  });
}

/** Yesterday as `yyyy-MM-dd` (UTC): a day before the change in any business time zone. */
function yesterday(): string {
  return new Date(Date.now() - 24 * 60 * 60 * 1000).toISOString().slice(0, 10);
}

for (const lang of ['ar', 'en'] as const) {
  test(`print labels from the Products screen, all or only changed prices (${lang})`, async ({ browser }) => {
    test.setTimeout(180_000);
    const shop = await seed(lang);
    const context = await browser.newContext({ viewport: { width: 1440, height: 900 } });
    const page = await context.newPage();
    const problems = watchConsole(page);
    await signInWithStorage(page, shop.session);
    const t = (key: string, params: Record<string, string | number> = {}) => tr(lang, key, params);
    const countOf = (sku: string) => labels.getByLabel(t('labels.countOf', { sku }));

    await page.goto('/products');
    await expect(page.locator('.data-table tbody tr')).toHaveCount(3);

    // ---- No filter: every product, counted at the first branch (the main one). ----
    const open = page.getByTestId('products-print-labels');
    await expect(open).toHaveText(t('products.printLabels'));
    await open.click();
    const labels = page.locator('.labels-panel');
    await expect(labels.getByTestId('labels-scope')).toContainText(t('labels.scopeAll'));
    await expect(labels.locator('tbody tr')).toHaveCount(3);
    await expect(labels.getByTestId('labels-store').locator('option:checked')).toHaveText(MAIN);
    await expect(countOf(shop.shirt.sku)).toHaveValue('5');
    await expect(countOf(shop.bag.sku)).toHaveValue('3');
    await expect(countOf(shop.scarf.sku)).toHaveValue('0');
    await expect(labels.getByTestId('labels-summary')).toHaveText(t('labels.summary', { count: 8 }));
    // The shirt's old price is shown beside the new one.
    await expect(labels.locator('tr', { hasText: shop.shirt.name }).getByTestId('was-price')).toContainText('100.00');
    expect(await findUntranslated(page, lang, {
      data: [shop.org, MAIN, BRANCH, CATEGORY, shop.shirt.name, shop.shirt.sku, shop.bag.name, shop.bag.sku, shop.scarf.name, shop.scarf.sku],
    })).toEqual([]);

    // Another branch: the counts follow its stock.
    await labels.getByTestId('labels-store').selectOption({ label: BRANCH });
    await expect(countOf(shop.shirt.sku)).toHaveValue('2');
    await expect(countOf(shop.bag.sku)).toHaveValue('0');
    await expect(labels.getByTestId('labels-summary')).toHaveText(t('labels.summary', { count: 2 }));
    await labels.locator('.modal-close').click();
    await expect(labels).toHaveCount(0);

    // ---- Price changed since yesterday: only the shirt, on the list and in the dialog. ----
    await page.getByTestId('price-changed-since').fill(yesterday());
    await expect(page.locator('.data-table tbody tr')).toHaveCount(1);
    await expect(page.locator('.data-table tbody tr').first()).toContainText(shop.shirt.name);
    await expect(page.getByTestId('product-was-price')).toContainText('100.00');

    await open.click();
    await expect(labels.getByTestId('labels-scope')).not.toContainText(t('labels.scopeAll'));
    await expect(labels.locator('tbody tr')).toHaveCount(1);
    await expect(countOf(shop.shirt.sku)).toHaveValue('5');
    await expect(labels.locator('.preview-stage .lbl')).toContainText('120.00');

    await capturePrint(page);
    await labels.getByRole('button', { name: t('labels.print'), exact: true }).click();
    const printed = (await (await page.waitForFunction(() => (window as unknown as { printed?: unknown }).printed)).jsonValue()) as {
      labels: number; text: string;
    };
    expect(printed.labels).toBe(5);
    expect(printed.text).toContain(shop.shirt.name);
    expect(printed.text).toContain('120.00');
    expect(printed.text).not.toContain('100.00');
    expect(printed.text).not.toContain(shop.bag.name);
    await labels.locator('.modal-close').click();

    // Clearing the filter brings every product back.
    await page.getByRole('button', { name: t('products.clearPriceChanged') }).click();
    await expect(page.locator('.data-table tbody tr')).toHaveCount(3);

    expect(problems).toEqual([]);
    await context.close();
    await shop.api.dispose();
  });
}
