import { APIRequestContext, Page, expect, test } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { apiContext, registerTenant, Session, signInWithStorage } from './support/api';
import { Lang } from './support/i18n';
import { watchConsole } from './support/scanner';

/**
 * User data is shown as typed, in any script, whatever the UI language. On an Arabic (RTL) page an
 * English name must still read in its own order ("Cotton T-Shirt (Blue)", brackets included) and must
 * line up with its column like the Arabic names around it; on an English page the same holds for an
 * Arabic name. Both come from the global `.data` rule in styles.scss (plaintext direction per string,
 * alignment pinned to the page) and from <bdi> around data inside translated text.
 *
 * Every visible `.data` element on each screen is checked:
 * - a block-level one has its text against the page's start edge (right in Arabic, left in English);
 * - a Latin string reads left to right (its first letter sits left of its last character), and an
 *   Arabic one right to left, so trailing brackets and dots stay where they were typed.
 */

const run = Date.now().toString(36);
const EN_NAME = 'Cotton T-Shirt (Blue)';
const AR_NAME = 'حزام جلد طبيعي (بني)';
const EDGE_TOLERANCE_PX = 2;

interface Seeded { session: Session; customerId: string; purchaseOrderId: string }

async function ok<T>(p: ReturnType<APIRequestContext['get']>): Promise<T> {
  const r = await p;
  if (!r.ok()) throw new Error(`seed failed: ${r.status()} ${await r.text()}`);
  return ((await r.json()) as { data: T }).data;
}

/** Names in both scripts on every list: products, categories, a store, a customer, a supplier, a sale, a PO. */
async function seed(lang: Lang): Promise<Seeded> {
  const session = await registerTenant({ lang, organizationName: `Bidi ${run} ${lang}`, storeName: 'Downtown Branch' });
  const api = await apiContext(session.token);
  await ok(api.post('category', { data: { name: "Men's Wear." } }));
  await ok(api.post('category', { data: { name: 'إكسسوارات' } }));
  const products = [[EN_NAME, "Men's Wear.", `TEE-${run}`, 250], [AR_NAME, 'إكسسوارات', `BLT-${run}`, 400]] as const;
  for (const [name, category, sku, price] of products)
    await ok(api.post('product', { data: { name, category, sku, price, cost: price / 2, status: 'active' } }));
  const storeId = (await ok<{ items: { id: string }[] }>(api.get('store'))).items[0].id;
  const variants = (await ok<{ items: { variantId: string; sku: string }[] }>(api.get(`inventory/stockable?storeId=${storeId}`))).items;
  for (const v of variants)
    await ok(api.post('inventory/adjust', { data: { variantId: v.variantId, storeId, quantityChange: 20, reason: 'seed' } }));

  const { id: customerId } = await ok<{ id: string }>(api.post('customers', { data: { name: 'John Smith (VIP)', phone: '+20 100 555 0102' } }));
  const tee = variants.find(v => v.sku === `TEE-${run}`)!;
  await ok(api.post('pos/checkout', {
    data: {
      id: randomUUID(), storeId, customerId,
      lines: [{ variantId: tee.variantId, quantity: 2 }],
      payments: [{ method: 'card', amount: 500 }],
    },
  }));
  const { id: supplierId } = await ok<{ id: string }>(api.post('suppliers', { data: { name: 'Cairo Textiles Co.' } }));
  const { id: purchaseOrderId } = await ok<{ id: string }>(api.post('purchase-orders', {
    data: { supplierId, storeId, lines: [{ variantId: tee.variantId, quantity: 5, unitCost: 120 }] },
  }));
  await api.dispose();
  return { session, customerId, purchaseOrderId };
}

const routes = (s: Seeded) => [
  'products', 'inventory', 'customers', `customers/${s.customerId}`, 'sales', 'purchases',
  `purchases/${s.purchaseOrderId}`, 'suppliers', 'categories', 'stores', 'dashboard',
];

/** What's wrong with mixed-script data on the page, as readable strings (empty when all is well). */
async function bidiProblems(page: Page, tolerance: number): Promise<string[]> {
  return page.evaluate(tol => {
    const problems: string[] = [];
    const rtlPage = document.documentElement.dir === 'rtl';
    const latin = /^[^\p{L}]*\p{Script=Latin}/u;
    const arabic = /^[^\p{L}]*\p{Script=Arabic}/u;

    for (const el of document.querySelectorAll<HTMLElement>('.data')) {
      const text = el.textContent?.trim() ?? '';
      if (!text || !el.getClientRects().length) continue;
      const style = getComputedStyle(el);
      const label = `"${text.slice(0, 40)}" (${el.tagName.toLowerCase()}.${[...el.classList].join('.')})`;

      // Lines of text, as rectangles: one per visual line fragment.
      const range = document.createRange();
      range.selectNodeContents(el);
      const lines = [...range.getClientRects()].filter(r => r.width > 0);
      if (!lines.length) continue;

      // 1. Alignment: a block's text sits against the page's start edge, like the column header.
      //    Only text-only blocks: a block holding other blocks aligns those by their own rules.
      const textOnly = [...el.children].every(c => getComputedStyle(c).display === 'inline');
      if (textOnly && style.display !== 'inline' && !style.display.startsWith('inline-') && el.scrollWidth <= el.clientWidth + 1) {
        const box = el.getBoundingClientRect();
        const padStart = parseFloat(style.paddingLeft), padEnd = parseFloat(style.paddingRight);
        const first = lines[0];
        const gap = rtlPage ? (box.right - parseFloat(style.borderRightWidth) - padEnd) - first.right
                            : first.left - (box.left + parseFloat(style.borderLeftWidth) + padStart);
        if (Math.abs(gap) > tol) problems.push(`${label}: text is ${Math.round(gap)}px off the ${rtlPage ? 'right' : 'left'} edge`);
      }

      // 2. Reading order: on one line, a Latin string's first letter is left of its last character,
      //    an Arabic string's is right of it (so "(Blue)" doesn't turn into "(Blue" on the far side).
      if (lines.length === 1 && el.childElementCount === 0) {
        const node = el.firstChild;
        if (!(node instanceof Text)) continue;
        const raw = node.data;
        const start = raw.search(/\p{L}/u), end = raw.trimEnd().length - 1;
        if (start < 0 || end <= start) continue;
        const rectOf = (i: number) => { const r = document.createRange(); r.setStart(node, i); r.setEnd(node, i + 1); return r.getBoundingClientRect(); };
        const a = rectOf(start), b = rectOf(end);
        if (latin.test(text) && !(a.left < b.left)) problems.push(`${label}: English text reads right to left`);
        if (arabic.test(text) && !(a.left > b.left)) problems.push(`${label}: Arabic text reads left to right`);
      }
    }
    return problems;
  }, tolerance);
}

for (const lang of ['ar', 'en'] as const) {
  test(`names in either script read in their own order and line up with the page (${lang})`, async ({ page }, testInfo) => {
    test.setTimeout(180_000);
    const seeded = await seed(lang);
    const consoleProblems = watchConsole(page);
    await signInWithStorage(page, seeded.session);

    for (const route of routes(seeded)) {
      await page.goto(`/${route}`);
      await expect(page.locator('html')).toHaveAttribute('dir', lang === 'ar' ? 'rtl' : 'ltr');
      await expect(page.locator('.data:visible').first(), `/${route} shows user data`).toBeVisible();
      expect(await bidiProblems(page, EDGE_TOLERANCE_PX), `${lang} /${route}`).toEqual([]);
    }

    // The products table holds both names, and each reads as typed.
    await page.goto('/products');
    const enCell = page.locator('table.data-table .data', { hasText: EN_NAME });
    await expect(enCell).toBeVisible();
    await expect(page.locator('table.data-table .data', { hasText: AR_NAME })).toBeVisible();
    expect(await bidiProblems(page, EDGE_TOLERANCE_PX)).toEqual([]);
    await testInfo.attach(`products-${lang}`, { body: await page.screenshot({ fullPage: true }), contentType: 'image/png' });

    expect(consoleProblems).toEqual([]);
  });
}
