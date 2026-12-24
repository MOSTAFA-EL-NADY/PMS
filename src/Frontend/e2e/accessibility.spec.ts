import { APIRequestContext, Locator, Page, expect, test } from '@playwright/test';
import { Session, apiContext, registerTenant, signInWithStorage } from './support/api';
import { Lang, tr } from './support/i18n';
import { rows } from './support/ui';
import { watchConsole } from './support/scanner';

/**
 * The accessibility findings of the second regression pass (A-01…A-09), in Arabic and English:
 * colours that can be read, a way past the menu, a title per tab, less motion on request, focus that
 * follows a dialog's steps, and buttons a finger can hit.
 */

const TEXT_CONTRAST = 4.5;   // WCAG 1.4.3
const EDGE_CONTRAST = 3;     // WCAG 1.4.11
const TOUCH_TARGET = 44;

async function post<T = { id: string }>(api: APIRequestContext, url: string, data: object): Promise<T> {
  const r = await api.post(url, { data });
  if (!r.ok()) throw new Error(`${url}: ${r.status()} ${await r.text()}`);
  return (await r.json()).data as T;
}

/** Contrast of the element's text (or its border) against the colours painted behind it. */
const contrast = (el: Locator, what: 'text' | 'border' = 'text') => el.evaluate((node, kind) => {
  type C = [number, number, number, number];
  const parse = (s: string): C => { const n = s.match(/[\d.]+/g)!.map(Number); return [n[0], n[1], n[2], n[3] ?? 1]; };
  const over = (top: C, under: C): C => [0, 1, 2].map(i => top[i] * top[3] + under[i] * (1 - top[3])).concat(1) as C;
  const light = (c: C) => {
    const [r, g, b] = c.slice(0, 3).map(v => v / 255).map(v => v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4);
    return 0.2126 * r + 0.7152 * g + 0.0722 * b;
  };
  const layers: C[] = [];
  for (let e: Element | null = kind === 'border' ? node.parentElement : node; e; e = e.parentElement) layers.unshift(parse(getComputedStyle(e).backgroundColor));
  const back = layers.reduce((under, top) => over(top, under), [10, 10, 15, 1] as C);
  const style = getComputedStyle(node);
  const front = over(parse(kind === 'border' ? style.borderTopColor : style.color), back);
  const [a, b] = [light(front), light(back)].sort((x, y) => y - x);
  return (a + 0.05) / (b + 0.05);
}, what);

const focusIn = (page: Page, selector: string) =>
  page.evaluate(s => !!document.activeElement?.closest(s), selector);

for (const lang of ['ar', 'en'] as Lang[]) {
  test.describe.serial(`accessibility, in ${lang}`, () => {
    const t = (key: string, params: Record<string, string | number> = {}) => tr(lang, key, params);
    let owner: Session;
    let page: Page;
    let problems: string[];

    test.beforeAll(async ({ browser }) => {
      owner = await registerTenant({ lang, fullName: 'صاحب المتجر', storeName: 'الفرع الرئيسي' });
      const api = await apiContext(owner.token);
      await post(api, 'category', { name: 'ملابس' });
      await post(api, 'product', { name: 'قميص أبيض', category: 'ملابس', sku: 'A11Y-1', price: 100, cost: 50, status: 'active' });
      await post(api, 'product', { name: 'حزام جلد', category: 'ملابس', sku: 'A11Y-2', price: 200, cost: 90, status: 'active' });
      const list = async (url: string) => (await (await api.get(url)).json()).data.items as { id: string; variantId: string; sku: string }[];
      const store = (await list('store'))[0].id;
      const shirt = (await list('product')).find(p => p.sku === 'A11Y-1')!;
      await post(api, 'inventory/adjust', { variantId: shirt.variantId, storeId: store, quantityChange: 50, reason: 'seed' });
      await post(api, 'pos/checkout', { storeId: store, lines: [{ variantId: shirt.variantId, quantity: 2 }], payments: [{ method: 'cash', amount: 200 }] });
      const supplier = await post(api, 'suppliers', { name: 'مورد القاهرة' });
      const order = await post(api, 'purchase-orders', { supplierId: supplier.id, storeId: store, lines: [{ variantId: shirt.variantId, quantity: 5, unitCost: 50 }] });
      await post(api, `purchase-orders/${order.id}/submit`, {}).catch(() => undefined);
      await api.dispose();
      page = await browser.newPage({ viewport: { width: 1440, height: 900 } });
      problems = watchConsole(page);
      await signInWithStorage(page, owner);
    });

    test.afterAll(async () => {
      expect(problems).toEqual([]);
      await page.close();
    });

    test('A-01, A-03: red and blue text can be read, fields have an edge', async () => {
      await page.goto('/inventory');
      const out = page.locator('.badge-error').first();
      await expect(out).toBeVisible();
      expect(await contrast(out)).toBeGreaterThanOrEqual(TEXT_CONTRAST);
      expect(await contrast(page.locator('.form-input, .form-select').first(), 'border')).toBeGreaterThanOrEqual(EDGE_CONTRAST);

      await page.goto('/purchases');
      const info = page.locator('.badge-info').first();
      await expect(info).toBeVisible();
      expect(await contrast(info)).toBeGreaterThanOrEqual(TEXT_CONTRAST);

      await page.goto('/sales');
      await rows(page).first().getByRole('button', { name: t('sales.history.view') }).click();
      const voidSale = page.locator('.void-start');
      await expect(voidSale).toBeVisible();
      expect(await contrast(voidSale)).toBeGreaterThanOrEqual(TEXT_CONTRAST);
      await voidSale.click();
      // A note's text keeps clear of the top edge.
      expect(await page.locator('#void-reason').evaluate(el => parseFloat(getComputedStyle(el).paddingTop))).toBeGreaterThanOrEqual(8);
    });

    test('A-02: what a role may not do can still be read', async () => {
      await page.goto('/users');
      await page.getByRole('button', { name: t('users.add') }).click();
      await page.locator('.role-option').last().click();
      const denied = page.locator('.grant-group li:not(.granted)').first();
      await expect(denied).toBeVisible();
      expect(await contrast(denied)).toBeGreaterThanOrEqual(TEXT_CONTRAST);
    });

    test('A-04: the first Tab offers a way past the menu', async () => {
      await page.goto('/products');
      await expect(rows(page).first()).toBeVisible();
      await page.keyboard.press('Tab');
      const skip = page.getByRole('link', { name: t('common.skipToContent') });
      await expect(skip).toBeFocused();
      await expect(skip).toBeInViewport();
      await page.keyboard.press('Enter');
      await expect(page.locator('main')).toBeFocused();
      expect(new URL(page.url()).pathname).toBe('/products');
      await page.keyboard.press('Tab');
      expect(await focusIn(page, 'main')).toBe(true);
    });

    test('A-05, A-06: each screen names its tab, and the POS has a heading', async () => {
      for (const [path, key] of Object.entries({ '/products': 'nav.products', '/sales': 'nav.sales', '/pos': 'nav.pos' })) {
        await page.goto(path);
        await expect(page).toHaveTitle(`${t(key)} · PMS`);
      }
      await expect(page.getByRole('heading', { level: 1, name: t('nav.pos') })).toBeAttached();
    });

    test('A-07: the background stands still when the device asks for less motion', async () => {
      const frame = () => page.locator('#particle-canvas').evaluate((c: HTMLCanvasElement) => c.toDataURL());
      const moves = async () => { const first = await frame(); await page.waitForTimeout(300); return first !== await frame(); };
      await page.emulateMedia({ reducedMotion: 'reduce' });
      await page.goto('/products');
      await expect(rows(page).first()).toBeVisible();
      expect(await moves()).toBe(false);
      await page.emulateMedia({ reducedMotion: 'no-preference' });
      expect(await moves()).toBe(true);
    });

    test('A-08: focus follows the steps of a return and of a sale', async () => {
      await page.goto('/sales');
      await rows(page).first().getByRole('button', { name: t('sales.history.view') }).click();
      await page.locator('.return-start').click();
      const wizard = page.locator('.return-wizard');
      await wizard.locator('.stepper-input').first().fill('1');
      const next = wizard.locator('.modal-footer .btn-primary');
      await next.focus();
      await page.keyboard.press('Enter');
      await expect(wizard.locator('#rw-note')).toBeVisible();
      await expect.poll(() => focusIn(page, '.return-wizard')).toBe(true);
      await page.keyboard.press('Escape');

      await page.goto('/pos');
      await page.locator('.barcode-input').fill('A11Y-1');
      await page.keyboard.press('Enter');
      await expect(page.locator('.cart-item')).toHaveCount(1);
      await page.keyboard.press('F4');
      await page.locator('#cash-tendered').fill('100');
      await page.locator('.modal-complete').focus();
      await page.keyboard.press('Enter');
      await expect(page.locator('.new-txn-btn')).toBeFocused();
    });

    test('A-09: on a touch screen the buttons fit a finger, and the page still fits', async ({ browser }) => {
      const phone = await browser.newPage({ viewport: { width: 390, height: 844 }, hasTouch: true, isMobile: true });
      await signInWithStorage(phone, owner);
      for (const path of ['/products', '/inventory', '/sales', '/purchases', '/users']) {
        await phone.goto(path);
        await expect(rows(phone).first(), path).toBeVisible();
        const small = await phone.locator('main :is(.btn-primary, .btn-secondary, .btn-danger, .btn-ghost, .filter-pill):visible')
          .evaluateAll((els, min) => els.map(e => ({ name: `${e.className} "${e.textContent?.trim()}"`, box: e.getBoundingClientRect() }))
            .filter(e => Math.round(e.box.height) < min || Math.round(e.box.width) < min)
            .map(e => `${e.name} ${e.box.width}x${e.box.height}`), TOUCH_TARGET);
        expect(small, path).toEqual([]);
        expect(await phone.evaluate(() => document.documentElement.scrollWidth - innerWidth), path).toBeLessThanOrEqual(1);
      }
      if (process.env['SHOT_DIR']) await phone.screenshot({ path: `${process.env['SHOT_DIR']}/touch-users-${lang}.png` });
      await phone.close();
    });

    test('small details: no "coming soon" buttons, barcode and SKU side by side', async () => {
      for (const path of ['/products', '/inventory']) {
        await page.goto(path);
        await expect(rows(page).first()).toBeVisible();
        await expect(page.locator('main .page-header-actions button:disabled')).toHaveCount(0);
        if (process.env['SHOT_DIR']) await page.screenshot({ path: `${process.env['SHOT_DIR']}/a11y${path.replace('/', '-')}-${lang}.png` });
      }
      await page.goto('/purchases/new');
      await page.locator('.new-item').click();
      const top = async (id: string) => (await page.locator(id).boundingBox())!.y;
      await expect(page.locator('#qp-sku')).toBeVisible();
      expect(Math.abs(await top('#qp-sku') - await top('#qp-barcode'))).toBeLessThanOrEqual(1);
      if (process.env['SHOT_DIR']) await page.screenshot({ path: `${process.env['SHOT_DIR']}/a11y-newitem-${lang}.png` });
    });
  });
}
