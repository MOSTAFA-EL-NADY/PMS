import { APIRequestContext, Locator, Page, expect, test } from '@playwright/test';
import { apiContext, registerTenant, Session, signInWithStorage } from './support/api';
import { Lang, tr } from './support/i18n';
import { Cell, XLSX_TYPE, encodeWindows1256, xlsxFile } from './support/import-files';
import { findUntranslated, watchConsole } from './support/scanner';
import { field, rows } from './support/ui';

/**
 * Importing a supplier's invoice file into the invoice screen: an .xlsx with the template's headers
 * in the user's language. Rows match by barcode and SKU; an unknown code becomes a new item; another
 * is matched by hand to an item already in the file at another cost, so the cost is chosen (the
 * weighted average); a row with a bad quantity is skipped. The lines land in the editor, the invoice
 * is received, and the next import of the same supplier matches both codes by themselves. Then a
 * Windows-1256 CSV (Arabic Excel's "CSV") with a decimal comma. English and Arabic; desktop and phone.
 */

const run = Date.now().toString(36);
const VIEWPORTS = { desktop: { width: 1440, height: 900 }, phone: { width: 390, height: 844 } };
const BARCODE = '6221031490017';

interface Shop { org: string; session: Session; api: APIRequestContext; storeId: string; supplier: string; supplierId: string; sku: string; coffee: string }

async function ok<T>(p: ReturnType<APIRequestContext['get']>): Promise<T> {
  const r = await p;
  if (!r.ok()) throw new Error(`seed failed: ${r.status()} ${await r.text()}`);
  return ((await r.json()) as { data: T }).data;
}

/** Tea (barcode, cost 30) and coffee (SKU only, cost 50), one supplier; Arabic data in both languages. */
async function seed(lang: Lang, size: string): Promise<Shop> {
  const tag = `${run}-${lang}-${size}`;
  const org = `استيراد ${tag}`;
  const session = await registerTenant({ lang, organizationName: org, storeName: 'الفرع الرئيسي' });
  const api = await apiContext(session.token);
  await ok(api.post('category', { data: { name: 'مشروبات' } }));
  const sku = `TEA-${tag}`;
  const coffee = `COF-${tag}`;
  await ok(api.post('product', { data: { name: 'شاي أخضر ٢٥ فتلة', category: 'مشروبات', sku, barcode: BARCODE, price: 45, cost: 30, status: 'active' } }));
  await ok(api.post('product', { data: { name: 'بن محوج', category: 'مشروبات', sku: coffee, price: 90, cost: 50, status: 'active' } }));
  const storeId = (await ok<{ items: { id: string }[] }>(api.get('store'))).items[0].id;
  const supplier = 'شركة النيل للتوزيع';
  const supplierId = (await ok<{ id: string }>(api.post('suppliers', { data: { name: supplier } }))).id;
  return { org, session, api, storeId, supplier, supplierId, sku, coffee };
}

async function onHand(shop: Shop, sku: string): Promise<number> {
  const items = (await ok<{ items: { sku: string; storeId: string; onHand: number }[] }>(
    shop.api.get(`inventory?search=${encodeURIComponent(sku)}&pageSize=50`))).items;
  return items.find(i => i.sku === sku && i.storeId === shop.storeId)?.onHand ?? 0;
}

function headers(lang: Lang): string[] {
  return ['supplierCode', 'barcode', 'sku', 'name', 'quantity', 'unitCost'].map(f => tr(lang, `purchases.import.fields.${f}`));
}

const row = (dialog: Locator, n: number) => dialog.getByTestId(`import-row-${n}`);

async function openImport(page: Page, lang: Lang, shop: Shop): Promise<Locator> {
  await page.goto('/purchases/invoice');
  await field(page, tr(lang, 'purchases.supplier')).selectOption({ label: shop.supplier });
  await page.getByTestId('import-open').click();
  const dialog = page.getByTestId('import-dialog');
  await expect(dialog).toBeVisible();
  return dialog;
}

const cases: [Lang, keyof typeof VIEWPORTS][] = [['ar', 'desktop'], ['en', 'desktop'], ['ar', 'phone']];

for (const [lang, size] of cases) {
  test(`invoice import: xlsx → review → lines → received, codes learned (${lang}, ${size})`, async ({ browser }) => {
    test.setTimeout(240_000);
    const shop = await seed(lang, size);
    const context = await browser.newContext({ viewport: VIEWPORTS[size] });
    const page = await context.newPage();
    const problems = watchConsole(page);
    await signInWithStorage(page, shop.session);
    const t = (key: string, params: Record<string, string | number> = {}) => tr(lang, key, params);

    // The button needs the supplier: without one it says so.
    await page.goto('/purchases/invoice');
    await page.getByTestId('import-open').click();
    await expect(page.getByRole('alert')).toHaveText(t('purchases.import.needSupplier'));

    const dialog = await openImport(page, lang, shop);
    await expect(dialog.locator('.modal-title')).toHaveText(t('purchases.import.title'));
    await expect(dialog.locator('[aria-current="step"]')).toContainText(t('purchases.import.steps.columns'));

    // A file that isn't .xlsx/.csv is refused.
    await dialog.getByTestId('import-file').setInputFiles({ name: 'invoice.pdf', mimeType: 'application/pdf', buffer: Buffer.from('%PDF') });
    await expect(dialog.getByRole('alert')).toHaveText(t('purchases.import.errors.fileType'));

    const newCode = `NEW-${run}`;
    const file: Cell[][] = [
      headers(lang),
      ['ق-1', BARCODE, null, 'شاي أخضر', 10, 31],                       // row 2: by barcode
      [null, null, shop.coffee.toLowerCase(), 'بن', 4, '50'],           // row 3: by SKU, any case
      [newCode, null, null, 'بسكويت بالشوكولاتة', 6, 12.5],             // row 4: not found → new item
      ['K-9', null, null, 'Tea box', '٥', '٣٢٫٥'],                       // row 5: not found → picked: tea at a 2nd cost
      ['Z-1', null, null, 'خطأ', 'abc', 1],                              // row 6: bad quantity → skipped
    ];
    await dialog.getByTestId('import-file').setInputFiles({ name: 'فاتورة-النيل.xlsx', mimeType: XLSX_TYPE, buffer: await xlsxFile(file) });

    // Step 1: the file, its rows, and the columns guessed from the template's headers.
    await expect(dialog.locator('.drop-title')).toHaveText('فاتورة-النيل.xlsx');
    await expect(dialog.locator('.drop-meta')).toContainText(t('purchases.import.file.rows', { count: 5 }));
    for (const [f, column] of [['supplierCode', 0], ['barcode', 1], ['sku', 2], ['name', 3], ['quantity', 4], ['unitCost', 5]] as const)
      await expect(dialog.getByTestId(`import-col-${f}`)).toHaveValue(new RegExp(`${column}$`));
    await expect(dialog.locator('.preview tbody tr')).toHaveCount(5);
    if (size === 'desktop')
      expect(await findUntranslated(page, lang, { data: [shop.org, shop.supplier, 'الفرع الرئيسي', 'فاتورة-النيل.xlsx', 'فاتورة', ...file.flat().filter(Boolean).map(String)] })).toEqual([]);

    // Without quantity, no next step.
    await dialog.getByTestId('import-col-quantity').selectOption({ index: 0 });
    await dialog.getByTestId('import-next').click();
    await expect(dialog.getByRole('alert')).toHaveText(t('purchases.import.errors.requiredColumns'));
    await dialog.getByTestId('import-col-quantity').selectOption({ label: `${t('purchases.import.columns.column', { n: 5 })}: ${headers(lang)[4]}` });
    await dialog.getByTestId('import-next').click();

    // Step 2: opens on the rows that need a decision.
    await expect(dialog.locator('[aria-current="step"]')).toContainText(t('purchases.import.steps.review'));
    await expect(dialog.getByTestId('import-filter-attention')).toHaveAttribute('aria-pressed', 'true');
    await expect(dialog.locator('.footer-reason')).toHaveText(t('purchases.import.pending', { count: 3 }));
    await expect(dialog.getByTestId('import-next')).toBeDisabled();
    await dialog.getByTestId('import-filter-all').click();
    await expect(row(dialog, 2).locator('.status-chip')).toHaveText(t('purchases.import.matchedBy.Barcode'));
    await expect(row(dialog, 3).locator('.status-chip')).toHaveText(t('purchases.import.matchedBy.Sku'));
    await expect(row(dialog, 4).locator('.status-chip')).toHaveText(t('purchases.import.status.notFound'));
    await expect(row(dialog, 6).locator('.status-chip')).toHaveText(t('purchases.import.status.invalid'));
    await expect(dialog.locator('.note-error')).toBeVisible();

    // Row 6: skip it.
    await row(dialog, 6).getByTestId('import-skip').click();
    await expect(row(dialog, 6).locator('.status-chip')).toHaveText(t('purchases.import.status.skipped'));

    // Row 4: a new item, prefilled from the row.
    await row(dialog, 4).getByTestId('import-create').click();
    const quick = page.locator('.quick-product');
    await expect(quick).toBeVisible();
    await expect(field(quick, t('purchases.quickCreate.name'))).toHaveValue('بسكويت بالشوكولاتة');
    await expect(field(quick, t('fields.sku'))).toHaveValue(newCode);
    await expect(field(quick, t('purchases.unitCost'))).toHaveValue('12.5');
    await field(quick, t('purchases.quickCreate.price')).fill('20');
    await quick.getByRole('button', { name: t('purchases.quickCreate.save') }).click();
    await expect(quick).toHaveCount(0);
    await expect(row(dialog, 4).locator('.status-chip')).toHaveText(t('purchases.import.status.created'));
    await expect(dialog).toContainText(t('purchases.import.learnHint', { code: newCode }));

    // Row 5: find the tea by hand. Tea is now in the file at 31 and 32.5: choose the cost.
    await row(dialog, 5).getByTestId('import-find').click();
    await dialog.getByTestId('import-search').fill(shop.sku);
    await dialog.locator('.search-results .picker-item').first().click();
    await expect(row(dialog, 5).locator('.status-chip')).toHaveText(t('purchases.import.status.duplicate'));
    const conflict = dialog.getByTestId('import-conflict-2');
    await expect(conflict).toContainText('شاي أخضر ٢٥ فتلة');
    await expect(dialog.locator('.footer-reason')).toHaveText(t('purchases.import.pending', { count: 2 }));
    // (31 × 10 + 32.5 × 5) ÷ 15 = 31.5
    await expect(conflict.locator('.choice')).toHaveCount(3);
    await conflict.locator('.choice').last().click();
    await expect(dialog.locator('.footer-reason')).toHaveCount(0);
    if (size === 'desktop')
      expect(await findUntranslated(page, lang, { data: [shop.org, shop.supplier, 'الفرع الرئيسي', 'شاي أخضر ٢٥ فتلة', 'بن محوج', 'بسكويت بالشوكولاتة', shop.sku, shop.coffee, ...file.flat().filter(Boolean).map(String)] })).toEqual([]);
    await dialog.getByTestId('import-next').click();

    // Step 3: 3 lines, 10+5 + 4 + 6 = 25 units, 2 codes to learn, 1 row skipped.
    const summary = dialog.getByTestId('import-summary');
    await expect(summary.locator('.figure').nth(0)).toContainText('3');
    await expect(summary.locator('.figure').nth(1)).toContainText('25');
    await expect(summary.locator('.figure').nth(3)).toContainText('2');
    await expect(dialog.locator('.codes li')).toHaveCount(2);
    await dialog.getByTestId('import-add').click();
    await expect(dialog).toHaveCount(0);

    // In the editor: tea 15 at 31.5, coffee 4 at 50, the new item 6 at 12.5 → 472.50 + 200 + 75 = 747.50.
    await expect(page.getByTestId('import-notice')).toHaveText(t('purchases.import.added', { count: 3, file: 'فاتورة-النيل.xlsx' }));
    await expect(rows(page).filter({ has: page.locator('app-number-stepper') })).toHaveCount(3);
    await expect(page.getByLabel(t('purchases.editor.quantityOf', { sku: shop.sku }))).toHaveValue('15');
    await expect(page.getByLabel(t('purchases.editor.costOf', { sku: shop.sku }))).toHaveValue('31.5');
    await expect(page.locator('.po-totals .grand')).toContainText('747.50');
    await page.getByRole('button', { name: t('purchases.invoice.saveAndReceive') }).click();
    await page.getByRole('alertdialog').getByRole('button', { name: t('purchases.invoice.receive'), exact: true }).click();
    await expect(page.getByRole('heading', { name: /PO-\d+/ })).toContainText(t('purchases.status.Received'));
    expect(await onHand(shop, shop.sku)).toBe(15);
    expect(await onHand(shop, newCode)).toBe(6);

    // The supplier's codes were learned: they now match by themselves.
    const matches = await ok<{ status: string; matchedBy: string; item: { sku: string } }[]>(shop.api.post('purchase-orders/invoices/import/match', {
      data: { supplierId: shop.supplierId, rows: [{ supplierCode: 'k-9' }, { supplierCode: newCode }] },
    }));
    expect(matches.map(m => [m.status, m.matchedBy, m.item.sku])).toEqual([['Matched', 'SupplierCode', shop.sku], ['Matched', 'SupplierCode', newCode]]);

    // No horizontal scroll on the phone.
    expect(await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth)).toBeLessThanOrEqual(0);
    expect(problems).toEqual([]);
    await context.close();
  });
}

test('invoice import: a Windows-1256 CSV with Arabic headers and a decimal comma (ar)', async ({ browser }) => {
  test.setTimeout(120_000);
  const lang: Lang = 'ar';
  const shop = await seed(lang, 'csv');
  const context = await browser.newContext({ viewport: VIEWPORTS.desktop });
  const page = await context.newPage();
  await signInWithStorage(page, shop.session);
  const t = (key: string, params: Record<string, string | number> = {}) => tr(lang, key, params);

  const dialog = await openImport(page, lang, shop);
  const csv = 'الباركود;البيان;الكمية;السعر\r\n' + `${BARCODE};شاي أخضر;12;"29,75"\r\n` + '\r\n' + 'ك-7;صنف غير معروف;3;10\r\n';
  await dialog.getByTestId('import-file').setInputFiles({ name: 'invoice.csv', mimeType: 'text/csv', buffer: encodeWindows1256(csv) });
  await expect(dialog.locator('.drop-meta')).toContainText(t('purchases.import.file.rows', { count: 2 }));
  await expect(dialog.locator('.preview')).toContainText('شاي أخضر');
  await expect(dialog.getByTestId('import-col-barcode')).toHaveValue(/0$/);
  await expect(dialog.getByTestId('import-col-name')).toHaveValue(/1$/);
  await expect(dialog.getByTestId('import-col-quantity')).toHaveValue(/2$/);
  await expect(dialog.getByTestId('import-col-unitCost')).toHaveValue(/3$/);
  await expect(dialog.getByTestId('import-col-supplierCode')).toHaveValue(/-1$/);
  await dialog.getByTestId('import-next').click();

  // Row numbers are the file's: the blank line 3 is counted.
  await dialog.getByTestId('import-filter-all').click();
  await expect(row(dialog, 2).locator('.status-chip')).toHaveText(t('purchases.import.matchedBy.Barcode'));
  await expect(row(dialog, 2)).toContainText('12');
  await expect(row(dialog, 2)).toContainText('29.75');
  await expect(row(dialog, 4).locator('.status-chip')).toHaveText(t('purchases.import.status.notFound'));
  await row(dialog, 4).getByTestId('import-skip').click();
  await dialog.getByTestId('import-next').click();
  await dialog.getByTestId('import-add').click();
  await expect(page.getByLabel(t('purchases.editor.quantityOf', { sku: shop.sku }))).toHaveValue('12');
  await expect(page.getByLabel(t('purchases.editor.costOf', { sku: shop.sku }))).toHaveValue('29.75');
  await context.close();
});
