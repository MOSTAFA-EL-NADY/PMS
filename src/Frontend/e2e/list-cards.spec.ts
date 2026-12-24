import { APIRequestContext, Page, expect, test } from '@playwright/test';
import { Session, apiContext, registerTenant, signInWithStorage } from './support/api';
import { Lang, tr } from './support/i18n';
import { rows } from './support/ui';
import { watchConsole } from './support/scanner';

/**
 * Lists on narrow screens (UX-05), in Arabic and English with long Arabic data: cards on a phone,
 * with every value named and the actions in reach; on a small laptop the table fits without
 * scrolling sideways. And the labels dialog shows its price and count columns whole (UX-06).
 */

const LONG = 'تيشيرت قطن مصري بأكمام طويلة';

async function post<T = { id: string }>(api: APIRequestContext, url: string, data: object): Promise<T> {
  const r = await api.post(url, { data });
  if (!r.ok()) throw new Error(`${url}: ${r.status()} ${await r.text()}`);
  return (await r.json()).data as T;
}

/** What sticks out of the table's own scroll box, in pixels. */
const overflow = (page: Page) => page.locator('.table-scroll').first().evaluate(el => el.scrollWidth - el.clientWidth);
const pageOverflow = (page: Page) => page.evaluate(() => document.documentElement.scrollWidth - innerWidth);

for (const lang of ['ar', 'en'] as Lang[]) {
  test.describe.serial(`lists on narrow screens, in ${lang}`, () => {
    const t = (key: string, params: Record<string, string | number> = {}) => tr(lang, key, params);
    let owner: Session;
    let page: Page;
    let problems: string[];

    test.beforeAll(async ({ browser }) => {
      owner = await registerTenant({ lang, fullName: 'صاحب المتجر', storeName: 'الفرع الرئيسي' });
      const api = await apiContext(owner.token);
      await post(api, 'category', { name: 'ملابس رجالي' });
      for (let i = 1; i <= 3; i++) {
        await post(api, 'product', { name: `${LONG} ${i}`, category: 'ملابس رجالي', sku: `CARD-LONG-SKU-${i}`, price: 1249.5, cost: 700, status: 'active' });
      }
      const list = async (url: string) => (await (await api.get(url)).json()).data.items as { id: string; variantId: string }[];
      const store = (await list('store'))[0].id;
      const variants = await list('product');
      for (const v of variants) {
        await post(api, 'inventory/adjust', { variantId: v.variantId, storeId: store, quantityChange: 50, reason: 'seed' });
      }
      const customer = await post(api, 'customers', { name: 'منى خالد عبد الرحمن السيد', phone: '01005550001', email: 'mona.khaled@example.test' });
      const order = await post<{ id: string; totalAmount: number; lines: { id: string }[] }>(api, 'pos/checkout', {
        storeId: store, customerId: customer.id, lines: [{ variantId: variants[0].variantId, quantity: 2 }], payments: [{ method: 'cash', amount: 2499 }],
      });
      await post(api, 'returns', {
        orderId: order.id, storeId: store, reason: 'changedMind', refundMethod: 'cash',
        lines: [{ orderLineId: order.lines[0].id, quantity: 1, condition: 'good', restock: true }],
      });
      const supplier = await post(api, 'suppliers', { name: 'شركة النيل للملابس الجاهزة والتوريدات', contactName: 'سارة أحمد', phone: '+201000000000' });
      await post(api, 'purchase-orders', {
        supplierId: supplier.id, storeId: store, expectedDate: '2027-01-15', lines: [{ variantId: variants[0].variantId, quantity: 100, unitCost: 700 }],
      });
      await api.dispose();
      page = await browser.newPage();
      problems = watchConsole(page);
      await signInWithStorage(page, owner);
    });

    test.afterAll(async () => {
      expect(problems).toEqual([]);
      await page.close();
    });

    test('UX-05: cards on a phone, every value with its name', async () => {
      await page.setViewportSize({ width: 390, height: 844 });
      for (const path of ['/products', '/inventory', '/customers', '/sales', '/purchases', '/returns', '/suppliers', '/users', '/stores']) {
        await page.goto(path);
        const card = rows(page).first();
        await expect(card, path).toBeVisible();
        expect(await overflow(page).catch(() => 0), `${path}: the list scrolls sideways`).toBeLessThanOrEqual(1);
        expect(await pageOverflow(page), `${path}: the page scrolls sideways`).toBeLessThanOrEqual(1);
        const cells = await card.locator('td').evaluateAll(tds => tds
          .filter(td => !td.matches('.cell-title, .cell-actions'))
          .map(td => ({ label: getComputedStyle(td, '::before').content, box: td.getBoundingClientRect() }))
          .map(c => ({ label: c.label, inside: c.box.left >= 0 && c.box.right <= innerWidth })));
        expect(cells.length, path).toBeGreaterThan(2);
        for (const c of cells) {
          expect(c.label, path).toMatch(/^".+"$/);
          expect(c.inside, path).toBe(true);
        }
        if (process.env['SHOT_DIR']) await page.screenshot({ path: `${process.env['SHOT_DIR']}/card${path.replace('/', '-')}-${lang}.png` });
      }
    });

    test('UX-05: a card list still sorts, and its actions work', async () => {
      await page.goto('/products');
      const answered = page.waitForResponse(r => r.url().includes('sort=-price'));
      await page.getByRole('button', { name: t('fields.price'), exact: true }).click();
      expect((await answered).status()).toBe(200);
      await rows(page).first().getByRole('button', { name: t('common.edit') }).click();
      await expect(page.locator('.modal-panel')).toBeVisible();
    });

    test('UX-05: on a small laptop the tables fit', async () => {
      for (const width of [1024, 1280]) {
        await page.setViewportSize({ width, height: 800 });
        for (const path of ['/products', '/inventory', '/customers', '/sales', '/purchases', '/returns', '/suppliers']) {
          await page.goto(path);
          await expect(rows(page).first(), path).toBeVisible();
          // The card styles stay on the phone: here the first column is an ordinary cell.
          const sizes = await rows(page).first().locator('td').evaluateAll(tds => tds.slice(0, 2).map(td => getComputedStyle(td).fontSize));
          expect.soft(sizes[0], `${path} at ${width}`).toBe(sizes[1]);
          if (process.env['SHOT_DIR']) await page.screenshot({ path: `${process.env['SHOT_DIR']}/w${width}${path.replace('/', '-')}-${lang}.png` });
          expect.soft(await overflow(page), `${path} at ${width}`).toBeLessThanOrEqual(1);
        }
      }
    });

    test('UX-06: the labels dialog shows its columns whole', async () => {
      for (const [name, size] of Object.entries({ desktop: { width: 1440, height: 900 }, phone: { width: 390, height: 844 } })) {
        await page.setViewportSize(size);
        await page.goto('/products');
        await page.getByRole('button', { name: t('labels.title') }).click();
        const items = page.locator('.labels-items .table-scroll');
        await expect(items.locator('tbody .stepper-input').first()).toBeVisible();
        expect(await items.evaluate(el => el.scrollWidth - el.clientWidth), name).toBeLessThanOrEqual(1);
        if (process.env['SHOT_DIR']) await page.screenshot({ path: `${process.env['SHOT_DIR']}/labels-${name}-${lang}.png` });
      }
    });
  });
}
