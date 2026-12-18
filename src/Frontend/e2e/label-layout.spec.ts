import { APIRequestContext, Page, expect, test } from '@playwright/test';
import { apiContext, registerTenant, Session, signInWithStorage } from './support/api';
import { Lang, tr } from './support/i18n';
import { findUntranslated, watchConsole } from './support/scanner';
import { field } from './support/ui';

/**
 * How a label is laid out when printed, on a roll (50 × 25 mm) and on A4, in Arabic and English:
 * - no text runs out of the sticker or under the bars (Arabic letters that dip below the line too);
 * - the code's digits sit centred under the bars and read left to right in both languages;
 * - the price has its own line; a long SKU wraps instead of being cut with "…";
 * - the print job is named "labels-PO-…" in plain ASCII, so a saved PDF gets a sensible name.
 * And the "new item" dialog: a new category with two Arabic attributes, whose values reach the labels.
 */

const run = Date.now().toString(36);

interface Shop { org: string; session: Session; api: APIRequestContext; storeId: string; supplierId: string; supplier: string }

async function ok<T>(p: ReturnType<APIRequestContext['get']>): Promise<T> {
  const r = await p;
  if (!r.ok()) throw new Error(`seed failed: ${r.status()} ${await r.text()}`);
  return ((await r.json()) as { data: T }).data;
}

async function seed(lang: Lang, tag: string): Promise<Shop> {
  const org = `تخطيط ${run}-${lang}-${tag}`;
  const session = await registerTenant({ lang, organizationName: org, storeName: 'الفرع الرئيسي' });
  const api = await apiContext(session.token);
  const storeId = (await ok<{ items: { id: string }[] }>(api.get('store'))).items[0].id;
  const supplier = 'شركة النيل للتوزيع';
  const { id: supplierId } = await ok<{ id: string }>(api.post('suppliers', { data: { name: supplier } }));
  return { org, session, api, storeId, supplierId, supplier };
}

/** What one printed sticker looks like, measured in the print frame (px; 1 mm ≈ 3.78 px). */
interface Measured {
  text: string;
  problems: string[];
}

/** Replaces the print dialog with a measurement of every sticker the frame would print. */
async function measurePrint(page: Page) {
  await page.evaluate(() => {
    const append = Node.prototype.appendChild;
    Node.prototype.appendChild = function <T extends Node>(this: Node, child: T): T {
      const result = append.call(this, child) as T;
      if (child instanceof HTMLIFrameElement && child.contentWindow) {
        const frame = child;
        child.contentWindow.print = () => {
          const doc = frame.contentDocument!;
          const tolerance = 0.5;
          const labels = Array.from(doc.querySelectorAll<HTMLElement>('.lbl')).map(lbl => {
            const problems: string[] = [];
            const box = lbl.getBoundingClientRect();
            const part = (sel: string) => lbl.querySelector<HTMLElement>(sel);
            const name = part('.lbl-name')!, attrs = part('.lbl-attrs'), code = part('.lbl-code')!, digits = part('.lbl-digits')!, price = part('.lbl-price')!;
            const r = (el: HTMLElement) => el.getBoundingClientRect();
            for (const [label, el] of [['name', name], ['attrs', attrs], ['bars', code], ['digits', digits], ['price', price]] as const) {
              if (!el) continue;
              const b = r(el);
              if (b.top < box.top - tolerance || b.bottom > box.bottom + tolerance || b.left < box.left - tolerance || b.right > box.right + tolerance)
                problems.push(`${label} runs out of the sticker`);
              if (el.scrollHeight > el.clientHeight + 1) problems.push(`${label} is cut vertically (${el.scrollHeight} > ${el.clientHeight})`);
            }
            // Text lines are tall enough for letters that dip below the line (Arabic descenders).
            for (const [label, el] of [['name', name], ['attrs', attrs]] as const) {
              if (!el) continue;
              const size = parseFloat(getComputedStyle(el).fontSize);
              if (r(el).height < size * 1.4) problems.push(`${label} line is too short for its font (${r(el).height} < ${size * 1.4})`);
            }
            const lastAbove = (attrs ?? name);
            if (r(lastAbove).bottom > r(code).top + tolerance) problems.push('the bars cover the text above them');
            if (r(digits).top < r(code).bottom - tolerance) problems.push('the digits overlap the bars');
            if (r(price).top < r(digits).bottom - tolerance) problems.push('the price overlaps the digits');
            const centre = (b: DOMRect) => (b.left + b.right) / 2;
            if (Math.abs(centre(r(digits)) - centre(r(code))) > 1) problems.push('the digits are not centred under the bars');
            if (getComputedStyle(digits).direction !== 'ltr') problems.push('the digits are not left-to-right');
            if (getComputedStyle(digits).textAlign !== 'center') problems.push('the digits are not centred');
            if (digits.scrollWidth > digits.clientWidth + 1 || /…/.test(digits.textContent ?? '')) problems.push('the code is cut short');
            if (r(code).height < 3 * 3.78) problems.push(`the bars are too short (${r(code).height}px)`);
            return { text: lbl.innerText, problems };
          });
          (window as unknown as { printed: unknown }).printed = {
            labels,
            css: doc.querySelector('style')?.textContent ?? '',
            frameTitle: doc.title,
            pageTitle: document.title,
          };
          // As after a real print: the frame goes and the page gets its title back.
          frame.contentWindow!.dispatchEvent(new Event('afterprint'));
        };
      }
      return result;
    };
  });
}

interface Printed { labels: Measured[]; css: string; frameTitle: string; pageTitle: string }

for (const lang of ['ar', 'en'] as const) {
  for (const size of ['roll', 'a4'] as const) {
    test(`labels fit their sticker: text clear of the bars, digits centred under them (${lang}, ${size})`, async ({ browser }) => {
      test.setTimeout(120_000);
      const shop = await seed(lang, size);
      const t = (key: string, params: Record<string, string | number> = {}) => tr(lang, key, params);

      // Three items: a long Arabic name with options, an EAN-13; a long SKU with no barcode (Code 128); a short English one.
      await ok(shop.api.post('category', { data: { name: 'مشروبات', attributes: [{ label: 'الحجم' }, { label: 'النكهة' }] } }));
      const longSku = `LONG-SKU-${run.toUpperCase()}-ABCDEFGHIJKLMNOPQR`;
      const items = [
        { name: 'عصير مانجو طبيعي بدون سكر مضاف — عبوة عائلية', sku: `MANGO-${run}-${lang}-${size}`, barcode: '6221031490017', values: { 'الحجم': '١ لتر', 'النكهة': 'مانجو' } },
        { name: 'شاي أخضر بالنعناع', sku: longSku, values: { 'الحجم': '٢٥ فتلة' } },
        { name: 'Water 600 ml', sku: `WATER-${run}-${lang}-${size}`, barcode: '6221234567891', values: {} },
      ];
      for (const item of items)
        await ok(shop.api.post('product', { data: {
          name: item.name, category: 'مشروبات', price: 123.45, cost: 60, status: 'active',
          variants: [{ sku: item.sku, barcode: item.barcode, sellingPrice: 123.45, costPrice: 60, isPrimary: true, isActive: true, attributeValues: item.values }],
        } }));
      const variants = (await ok<{ items: { variantId: string; sku: string }[] }>(shop.api.get(`inventory/stockable?storeId=${shop.storeId}`))).items;
      const po = await ok<{ id: string; number: string }>(shop.api.post('purchase-orders/invoices', { data: {
        id: crypto.randomUUID(), supplierId: shop.supplierId, storeId: shop.storeId,
        lines: variants.map(v => ({ variantId: v.variantId, quantity: 1, unitCost: 60 })),
      } }));

      const context = await browser.newContext({ viewport: { width: 1440, height: 900 } });
      const page = await context.newPage();
      const problems = watchConsole(page);
      await signInWithStorage(page, shop.session);
      await page.goto(`/purchases/${po.id}`);
      await page.getByTestId('print-labels').click();
      const labels = page.locator('.labels-panel');
      await labels.locator('.size-option', { hasText: t(size === 'a4' ? 'purchases.labels.a4' : 'purchases.labels.roll') }).click();

      await measurePrint(page);
      const titleBefore = await page.title();
      await labels.getByRole('button', { name: t('purchases.labels.print'), exact: true }).click();
      const printed = (await (await page.waitForFunction(() => (window as unknown as { printed?: unknown }).printed)).jsonValue()) as Printed;

      expect(printed.labels).toHaveLength(3);
      for (const label of printed.labels) expect(label.problems, label.text).toEqual([]);
      // The whole long SKU is printed (wrapped), the options and the price each on their line.
      const all = printed.labels.map(l => l.text).join('\n');
      expect(all.replace(/\s+/g, '')).toContain(longSku);
      expect(all).toContain('١ لتر / مانجو');
      expect(all).toContain('123.45');
      expect(printed.css).toContain(size === 'a4' ? 'size: A4' : 'size: 50mm 25mm');
      // A plain ASCII name for the print job (and a saved PDF), and the page's own title comes back.
      const fileTitle = `labels-PO-${po.number.padStart(6, '0')}`;
      expect(printed.frameTitle).toBe(fileTitle);
      expect(printed.pageTitle).toBe(fileTitle);
      await expect(page).toHaveTitle(titleBefore);

      expect(problems).toEqual([]);
      await context.close();
      await shop.api.dispose();
    });
  }
}

for (const lang of ['ar', 'en'] as const) {
  test(`new item with a new category and two Arabic attributes, through to its labels (${lang})`, async ({ browser }) => {
    test.setTimeout(150_000);
    const shop = await seed(lang, 'attrs');
    const t = (key: string, params: Record<string, string | number> = {}) => tr(lang, key, params);
    await ok(shop.api.post('category', { data: { name: 'ملابس' } }));

    const context = await browser.newContext({ viewport: { width: 1440, height: 900 } });
    const page = await context.newPage();
    const problems = watchConsole(page);
    await signInWithStorage(page, shop.session);
    await page.goto('/purchases/invoice');
    await field(page, t('purchases.supplier')).selectOption({ label: shop.supplier });

    const code = `JUICE-${run}-${lang}`;
    const box = page.getByLabel(t('purchases.scan.label'));
    await box.fill(code);
    await box.press('Enter');
    const dialog = page.locator('.quick-product');
    await expect(dialog).toBeVisible();
    await field(dialog, t('purchases.quickCreate.name')).fill('عصير جوافة');

    // A new category with two attributes, each with this item's value.
    await dialog.getByRole('button', { name: `+ ${t('purchases.quickCreate.newCategory')}` }).click();
    await dialog.getByPlaceholder(t('purchases.quickCreate.newCategoryPlaceholder')).fill('عصائر طازجة');
    await dialog.getByRole('button', { name: `+ ${t('purchases.quickCreate.addAttribute')}` }).click();
    await dialog.getByRole('button', { name: `+ ${t('purchases.quickCreate.addAttribute')}` }).click();
    await dialog.getByRole('button', { name: `+ ${t('purchases.quickCreate.addAttribute')}` }).click();
    await expect(dialog.locator('.attribute-row')).toHaveCount(3);
    // A row can be removed again.
    await dialog.getByRole('button', { name: t('purchases.quickCreate.removeAttribute', { n: 3 }) }).click();
    await expect(dialog.locator('.attribute-row')).toHaveCount(2);
    // The same name twice is caught before anything is sent.
    await dialog.getByLabel(t('purchases.quickCreate.attributeNameN', { n: 1 })).fill('الحجم');
    await dialog.getByLabel(t('purchases.quickCreate.attributeNameN', { n: 2 })).fill('الحجم');
    await field(dialog, t('purchases.quickCreate.price')).fill('40');
    await field(dialog, t('purchases.unitCost')).fill('25');
    await dialog.getByRole('button', { name: t('purchases.quickCreate.save') }).click();
    await expect(dialog.getByRole('alert')).toHaveText(t('purchases.quickCreate.errors.attributeDuplicate'));
    await dialog.getByLabel(t('purchases.quickCreate.attributeNameN', { n: 2 })).fill('العبوة');
    await dialog.getByLabel(t('purchases.quickCreate.attributeValueN', { n: 1 })).fill('١ لتر');
    await dialog.getByLabel(t('purchases.quickCreate.attributeValueN', { n: 2 })).fill('زجاج');
    expect(await findUntranslated(page, lang, { data: [shop.org, 'الفرع الرئيسي', shop.supplier, 'عصير جوافة', 'عصائر طازجة', 'الحجم', 'العبوة', '١ لتر', 'زجاج', code] })).toEqual([]);
    await dialog.getByRole('button', { name: t('purchases.quickCreate.save') }).click();
    await expect(dialog).toHaveCount(0);

    // The category was saved with both attributes.
    const categories = await ok<{ items: { name: string; attributes: { key: string; label: string }[] }[] }>(shop.api.get('category?pageSize=200'));
    const created = categories.items.find(c => c.name === 'عصائر طازجة')!;
    expect(created.attributes.map(a => a.label).sort()).toEqual(['الحجم', 'العبوة'].sort());

    // The next new item in that category gets a value field per attribute.
    const code2 = `JUICE2-${run}-${lang}`;
    await box.fill(code2);
    await box.press('Enter');
    await expect(dialog).toBeVisible();
    await dialog.locator('#qp-category').selectOption({ label: 'عصائر طازجة' });
    await expect(field(dialog, 'الحجم')).toBeVisible();
    await expect(field(dialog, 'العبوة')).toBeVisible();
    await field(dialog, t('purchases.quickCreate.name')).fill('عصير برتقال');
    await field(dialog, 'الحجم').fill('٢ لتر');
    await field(dialog, t('purchases.quickCreate.price')).fill('50');
    await dialog.getByRole('button', { name: t('purchases.quickCreate.save') }).click();
    await expect(dialog).toHaveCount(0);

    // Receive, then the labels carry the options.
    await page.getByRole('button', { name: t('purchases.invoice.saveAndReceive') }).click();
    await page.getByRole('alertdialog').getByRole('button', { name: t('purchases.invoice.receive'), exact: true }).click();
    await expect(page.getByRole('heading', { name: /PO-\d+/ })).toContainText(t('purchases.status.Received'));
    await page.getByTestId('print-labels').click();
    const labels = page.locator('.labels-panel');
    await measurePrint(page);
    await labels.getByRole('button', { name: t('purchases.labels.print'), exact: true }).click();
    const printed = (await (await page.waitForFunction(() => (window as unknown as { printed?: unknown }).printed)).jsonValue()) as Printed;
    const text = printed.labels.map(l => l.text).join('\n');
    expect(text).toContain('عصير جوافة');
    expect(text).toMatch(/١ لتر \/ زجاج|زجاج \/ ١ لتر/);
    expect(text).toContain('٢ لتر');
    for (const label of printed.labels) expect(label.problems, label.text).toEqual([]);

    expect(problems).toEqual([]);
    await context.close();
    await shop.api.dispose();
  });
}
