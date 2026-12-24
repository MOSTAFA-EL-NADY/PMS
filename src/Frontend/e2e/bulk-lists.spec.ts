import { APIRequestContext, Page, Request, expect, test } from '@playwright/test';
import { Session, apiContext, createStaff, registerTenant, signInWithStorage } from './support/api';
import { Lang, tr } from './support/i18n';
import { findUntranslated, watchConsole } from './support/scanner';
import { field, modal, rows } from './support/ui';

/**
 * Regression step 1 (the regression report of 2026-12-22), in each language with Arabic data:
 * - B01: the till downloads its offline copy in the background, one request at a time, so a scan
 *   during the download goes through at once; coming back, it asks only for what changed.
 * - B06: "Print labels" lists at most 1,000 items: more in stock is refused before any download, and
 *   a large catalog with few items in stock lists only those.
 * - B14: Inventory → Add item searches the items not stocked at the branch, on the server.
 * - B07: a cashier's New return starts at their own branch.
 * (The API side: BulkListTests.)
 */

async function ok<T>(p: ReturnType<APIRequestContext['get']>): Promise<T> {
  const r = await p;
  if (!r.ok()) throw new Error(`seed failed: ${r.status()} ${await r.text()}`);
  return ((await r.json()) as { data: T }).data;
}

const SNAPSHOT = (url: URL) => url.pathname.endsWith('/api/pos/items/snapshot');
/** How long each offline-copy page is held back, so the scan happens while the download runs. */
const SNAPSHOT_DELAY_MS = 3000;

for (const lang of ['ar', 'en'] as Lang[]) {
  test.describe.serial(`regression step 1, in ${lang}`, () => {
    const t = (key: string, params: Record<string, string | number> = {}) => tr(lang, key, params);
    const run = `${Date.now().toString(36)}-${lang}`;
    const L = lang.toUpperCase();
    const category = 'بقالة';
    const mainStore = 'الفرع الرئيسي';
    const branch = 'فرع مدينة نصر';
    const rice = { name: 'أرز مصري', sku: `BL-${L}-RICE` };
    const sugar = { name: 'سكر أبيض', sku: `BL-${L}-SUG` };
    const oil = { name: 'زيت عباد الشمس', sku: `BL-${L}-OIL` }; // never stocked: for Add item
    const org = `بقالة ${run}`;
    const data = [org, 'صاحب البقالة', category, mainStore, branch, rice.name, rice.sku, sugar.name, sugar.sku, oil.name, oil.sku];

    let owner: Session;
    let stores: { id: string; name: string }[];

    test.beforeAll(async () => {
      owner = await registerTenant({ lang, organizationName: org, fullName: 'صاحب البقالة', storeName: mainStore });
      const api = await apiContext(owner.token);
      await ok(api.post('category', { data: { name: category } }));
      await ok(api.post('product', { data: { name: rice.name, category, sku: rice.sku, price: 40, cost: 30, status: 'active' } }));
      for (const p of [sugar, oil])
        await ok(api.post('product', { data: { name: p.name, category, sku: p.sku, price: 30, cost: 20, status: 'active' } }));
      await ok(api.post('store', { data: { name: branch, isActive: true } }));
      stores = (await ok<{ items: { id: string; name: string }[] }>(api.get('store'))).items;
      const main = stores.find(s => s.name === mainStore)!.id;
      for (const sku of [rice.sku, sugar.sku]) {
        const variantId = (await ok<{ variantId: string }>(api.get(`pos/items/scan?storeId=${main}&code=${encodeURIComponent(sku)}`))).variantId;
        await ok(api.post('inventory/adjust', { data: { variantId, storeId: main, quantityChange: 10, reason: 'seed' } }));
      }
      await api.dispose();
    });

    async function openAs(session: Session, browser: import('@playwright/test').Browser): Promise<{ page: Page; problems: string[] }> {
      const page = await browser.newPage({ viewport: { width: 1440, height: 900 } });
      const problems = watchConsole(page);
      await signInWithStorage(page, session);
      return { page, problems };
    }

    test('B01: a scan goes through while the offline copy downloads; coming back asks only for changes', async ({ browser }) => {
      const { page, problems } = await openAs(owner, browser);
      let inFlight = 0;
      let mostInFlight = 0;
      const snapshotRequests: Request[] = [];
      await page.route(SNAPSHOT, async route => {
        snapshotRequests.push(route.request());
        inFlight++;
        mostInFlight = Math.max(mostInFlight, inFlight);
        await new Promise(resolve => setTimeout(resolve, SNAPSHOT_DELAY_MS));
        try { await route.continue(); } finally { inFlight--; }
      });

      await page.goto('/pos');
      const scanBar = page.getByPlaceholder(t('pos.scanPlaceholder'));
      await expect(scanBar).toBeVisible();
      await expect.poll(() => snapshotRequests.length).toBeGreaterThan(0);
      const started = Date.now();
      await scanBar.pressSequentially(rice.sku, { delay: 5 });
      await scanBar.press('Enter');
      await expect(page.locator('.cart-item').filter({ hasText: rice.name })).toHaveCount(1);
      // In the cart before the held-back download page came back.
      expect(Date.now() - started).toBeLessThan(SNAPSHOT_DELAY_MS);

      // The copy is downloaded one request at a time, without a page number or a count.
      await expect.poll(() => inFlight, { timeout: 15_000 }).toBe(0);
      expect(mostInFlight).toBe(1);
      expect(snapshotRequests.every(r => !new URL(r.url()).searchParams.has('page'))).toBe(true);

      // Coming back to the till: the copy on the device is brought up to date with the changes only.
      const before = snapshotRequests.length;
      await page.getByRole('link', { name: t('nav.dashboard') }).click();
      await page.getByRole('link', { name: t('nav.pos') }).click();
      await expect(scanBar).toBeVisible();
      await expect.poll(() => snapshotRequests.length, { timeout: 10_000 }).toBeGreaterThan(before);
      expect(snapshotRequests.slice(before).every(r => new URL(r.url()).searchParams.has('changedSince'))).toBe(true);
      await expect.poll(() => inFlight, { timeout: 15_000 }).toBe(0);

      expect(await findUntranslated(page, lang, { data })).toEqual([]);
      expect(problems.filter(p => !p.includes('Failed to load resource'))).toEqual([]);
      await page.close();
    });

    test('B06: Print labels refuses more than 1,000 items, before downloading any', async ({ browser }) => {
      const { page, problems } = await openAs(owner, browser);
      // The server's own count is tested in BulkListTests; here it is made to read as a big shop's.
      let counts = { itemCount: 117_600, inStockItemCount: 98_300 };
      const downloads: string[] = [];
      await page.route(url => url.pathname.endsWith('/api/product/labels/summary'), async route => {
        const response = await route.fetch();
        const body = await response.json();
        await route.fulfill({ response, json: { ...body, data: counts } });
      });
      page.on('request', r => { if (r.url().includes('/api/product/bulk')) downloads.push(r.url()); });

      await page.goto('/products');
      await page.getByTestId('products-print-labels').click();
      const labels = page.locator('.labels-panel');
      await expect(labels.getByRole('alert')).toHaveText(t('labels.tooManyItems', { count: '98,300', max: '1,000' }));
      await expect(labels.getByRole('button', { name: t('labels.print'), exact: true })).toBeDisabled();
      expect(await findUntranslated(page, lang, { data })).toEqual([]);
      expect(downloads).toEqual([]);
      await labels.locator('.modal-close').click();

      // Many items but few in stock: only those are listed, and they can be printed.
      counts = { itemCount: 2500, inStockItemCount: 2 };
      await page.getByTestId('products-print-labels').click();
      await expect(labels.getByLabel(t('labels.countOf', { sku: rice.sku }))).toHaveValue('10');
      await expect(labels.getByLabel(t('labels.countOf', { sku: sugar.sku }))).toHaveValue('10');
      await expect(labels.locator('tbody tr')).toHaveCount(2); // the never-stocked oil is left out
      await expect(labels.getByRole('button', { name: t('labels.print'), exact: true })).toBeEnabled();
      await labels.locator('.modal-close').click();

      // Many items and none in stock: the dialog says so.
      counts = { itemCount: 2500, inStockItemCount: 0 };
      await page.getByTestId('products-print-labels').click();
      await expect(labels.locator('tbody')).toContainText(t('labels.noneInStock'));

      expect(problems.filter(p => !p.includes('Failed to load resource'))).toEqual([]);
      await page.close();
    });

    test('B14: Add item finds an item to stock by searching, in Arabic', async ({ browser }) => {
      const { page, problems } = await openAs(owner, browser);
      await page.goto('/inventory');
      await page.getByRole('button', { name: t('inventory.addItem'), exact: true }).click();
      const add = modal(page);
      await field(add, t('fields.storeId')).selectOption({ label: mainStore });

      const search = add.getByRole('searchbox', { name: t('inventory.picker.search') });
      await search.fill('عباد');
      await expect(field(add, t('fields.productId')).locator('option')).toHaveText([`${oil.name} — ${oil.sku}`]);
      await search.fill('لا يوجد صنف بهذا الاسم');
      await expect(add).toContainText(t('inventory.picker.noMatch'));
      await search.fill(oil.sku.toLowerCase());
      await expect(field(add, t('fields.productId')).locator('option:checked')).toHaveText(`${oil.name} — ${oil.sku}`);
      expect(await findUntranslated(page, lang, { data })).toEqual([]);

      await field(add, t('inventory.add.initialQuantity')).fill('7');
      await add.getByRole('button', { name: t('inventory.add.submit') }).click();
      await expect(page.locator('.modal-overlay')).toHaveCount(0);
      await expect(rows(page).filter({ hasText: oil.sku }).filter({ hasText: mainStore })).toHaveCount(1);

      expect(problems.filter(p => !p.includes('Failed to load resource'))).toEqual([]);
      await page.close();
    });

    test("B07: a cashier's New return starts at their own branch", async ({ browser }) => {
      const cashier = await createStaff(owner, {
        role: 'Cashier', name: 'كاشير مدينة نصر', lang, storeId: stores.find(s => s.name === branch)!.id,
      });
      const { page, problems } = await openAs(cashier, browser);
      await page.goto('/returns');
      await page.getByRole('button', { name: t('returns.new') }).click();
      await expect(page.locator('#rw-store option:checked')).toHaveText(branch);
      expect(await findUntranslated(page, lang, { data: [...data, 'كاشير مدينة نصر'] })).toEqual([]);
      expect(problems.filter(p => !p.includes('Failed to load resource'))).toEqual([]);
      await page.close();
    });
  });
}
