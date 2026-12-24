import { APIRequestContext, Page, expect, test } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { apiContext, registerTenant, Session, signInWithStorage } from './support/api';
import { Lang } from './support/i18n';
import { watchConsole } from './support/scanner';

/**
 * Every list table shares one header style (styles.scss `.data-table`): a header band whose cells
 * have the same inline padding and alignment as the cells under them, one-line labels, and a table
 * that scrolls inside its card instead of widening the page. Checked on every screen with a table,
 * in English and Arabic (RTL), on a desktop and a phone.
 * A list that turns into cards on a phone is checked there for its width only.
 */

const run = Date.now().toString(36);
const VIEWPORTS = { desktop: { width: 1440, height: 900 }, phone: { width: 390, height: 844 } };

interface Seeded { session: Session; customerId: string; purchaseOrderId: string }

async function ok<T>(p: ReturnType<APIRequestContext['get']>): Promise<T> {
  const r = await p;
  if (!r.ok()) throw new Error(`seed failed: ${r.status()} ${await r.text()}`);
  return ((await r.json()) as { data: T }).data;
}

/** One of everything a list shows, with long Arabic names so headers and cells get tested on real data. */
async function seed(lang: Lang): Promise<Seeded> {
  const session = await registerTenant({ lang, organizationName: `جداول ${run} ${lang}`, storeName: 'الفرع الرئيسي' });
  const api = await apiContext(session.token);
  await ok(api.post('category', { data: { name: 'ملابس' } }));
  const products = [['قميص قطن أبيض طويل الأكمام', `TEE-${run}`, 250], ['Leather Belt', `BLT-${run}`, 400]] as const;
  for (const [name, sku, price] of products)
    await ok(api.post('product', { data: { name, category: 'ملابس', sku, price, cost: price / 2, status: 'active' } }));
  const storeId = (await ok<{ items: { id: string }[] }>(api.get('store'))).items[0].id;
  const variants = (await ok<{ items: { variantId: string; sku: string }[] }>(api.get(`inventory/stockable?storeId=${storeId}`))).items;
  for (const v of variants)
    await ok(api.post('inventory/adjust', { data: { variantId: v.variantId, storeId, quantityChange: 20, reason: 'seed' } }));

  const { id: customerId } = await ok<{ id: string }>(api.post('customers', { data: { name: 'أحمد علي', phone: '+20 100 555 0101' } }));
  const tee = variants.find(v => v.sku === `TEE-${run}`)!;
  const sale = await ok<{ id: string; lines: { id: string }[] }>(api.post('pos/checkout', {
    data: {
      id: randomUUID(), storeId, customerId,
      lines: [{ variantId: tee.variantId, quantity: 2 }],
      payments: [{ method: 'card', amount: 500 }],
    },
  }));
  await ok(api.post('returns', {
    data: {
      orderId: sale.id, storeId, reason: 'changedMind', refundMethod: 'card',
      lines: [{ orderLineId: sale.lines[0].id, quantity: 1, condition: 'good', restock: true }],
    },
  }));

  const { id: supplierId } = await ok<{ id: string }>(api.post('suppliers', { data: { name: 'مورد القاهرة للملابس' } }));
  const { id: purchaseOrderId } = await ok<{ id: string }>(api.post('purchase-orders', {
    data: { supplierId, storeId, lines: [{ variantId: tee.variantId, quantity: 5, unitCost: 120 }] },
  }));
  await ok(api.post('expenses', { data: { date: new Date().toISOString().slice(0, 10), amount: 150, category: 'rent', storeId } }));
  await api.dispose();
  return { session, customerId, purchaseOrderId };
}

const routes = (s: Seeded) => [
  'products', 'inventory', 'customers', `customers/${s.customerId}`, 'sales', 'returns', 'purchases',
  `purchases/${s.purchaseOrderId}`, 'suppliers', 'users', 'categories', 'expenses', 'stores', 'reports', 'dashboard',
];

/** What's wrong with the tables on the page, as readable strings (empty when all is well). */
async function tableProblems(page: Page): Promise<string[]> {
  return page.evaluate(() => {
    const problems: string[] = [];
    // `start` in RTL and `right` (data cells pin their side for mixed-script text) are the same edge.
    const side = (style: CSSStyleDeclaration) => {
      const rtl = style.direction === 'rtl';
      return ({ start: rtl ? 'right' : 'left', end: rtl ? 'left' : 'right' } as Record<string, string>)[style.textAlign] ?? style.textAlign;
    };
    const doc = document.documentElement;
    if (doc.scrollWidth > doc.clientWidth) problems.push(`page is ${doc.scrollWidth - doc.clientWidth}px wider than the screen`);

    let band: string | undefined;
    document.querySelectorAll<HTMLTableElement>('table.data-table').forEach((table, n) => {
      const heads = [...table.querySelectorAll<HTMLTableCellElement>('thead tr:first-child th')];
      if (!heads.length || !table.getClientRects().length) return;
      const card = (table.closest('.card') ?? table).getBoundingClientRect();
      if (card.left < 0 || card.right > doc.clientWidth + 0.5) problems.push(`table ${n}: its card is cut off (${Math.round(card.left)}–${Math.round(card.right)})`);

      // On a phone a list table is cards, with no header row to line up (e2e/list-cards.spec.ts checks them).
      if (table.matches('.cards') && getComputedStyle(table).display === 'block') return;

      for (const th of heads) {
        const style = getComputedStyle(th);
        band ??= style.backgroundColor;
        if (style.backgroundColor === 'rgba(0, 0, 0, 0)' || style.backgroundColor !== band)
          problems.push(`table ${n} "${th.textContent?.trim()}": header band is ${style.backgroundColor}, expected ${band}`);
        if (style.whiteSpace !== 'nowrap') problems.push(`table ${n} "${th.textContent?.trim()}": header label can wrap`);
      }

      const row = [...table.querySelectorAll<HTMLTableRowElement>('tbody tr')].find(r => r.cells.length === heads.length);
      if (!row) return;
      heads.forEach((th, i) => {
        const h = getComputedStyle(th), c = getComputedStyle(row.cells[i]);
        const label = `table ${n} "${th.textContent?.trim()}"`;
        if (side(h) !== side(c)) problems.push(`${label}: header ${side(h)}, cells ${side(c)}`);
        if (h.paddingInlineStart !== c.paddingInlineStart || h.paddingInlineEnd !== c.paddingInlineEnd)
          problems.push(`${label}: header padding ${h.paddingInlineStart}/${h.paddingInlineEnd}, cells ${c.paddingInlineStart}/${c.paddingInlineEnd}`);
      });
    });
    return problems;
  });
}

for (const lang of ['ar', 'en'] as const) {
  test(`table headers line up with their columns and stay on screen (${lang})`, async ({ browser }) => {
    test.setTimeout(240_000);
    const seeded = await seed(lang);

    for (const [size, viewport] of Object.entries(VIEWPORTS)) {
      const context = await browser.newContext({ viewport });
      const page = await context.newPage();
      const problems = watchConsole(page);
      await signInWithStorage(page, seeded.session);

      for (const route of routes(seeded)) {
        await page.goto(`/${route}`);
        await expect(page.locator('html')).toHaveAttribute('dir', lang === 'ar' ? 'rtl' : 'ltr');
        const table = page.locator('table.data-table tbody tr').first();
        await expect(table, `/${route} shows a table row`).toBeVisible();
        expect(await tableProblems(page), `${size} ${lang} /${route}`).toEqual([]);
      }
      expect(problems).toEqual([]);
      await context.close();
    }
  });
}
