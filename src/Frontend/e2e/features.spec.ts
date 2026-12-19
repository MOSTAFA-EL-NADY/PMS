import { Browser, Page, expect, test } from '@playwright/test';
import { apiContext, testPassword } from './support/api';
import { tr } from './support/i18n';
import { watchConsole } from './support/scanner';
import { cell, field, modal, rows } from './support/ui';

/**
 * The implemented features, end to end, as an Arabic-speaking admin entering Arabic data:
 * registration, categories/attributes, products with a variant matrix, stores, inventory
 * (add, adjust, transfer, history, reorder point), server + client errors in Arabic, and the
 * per-user language preference surviving reloads and re-login.
 */

const ar = (key: string, params?: Record<string, string | number>) => tr('ar', key, params);
const en = (key: string, params?: Record<string, string | number>) => tr('en', key, params);

const run = `${Date.now().toString(36)}`;
const account = { email: `e2e-features-${run}@example.test`, password: testPassword() };
const org = `متجر النخبة ${run}`;
const admin = 'أحمد محمد';
const mainStore = 'الفرع الرئيسي';
const branch = 'فرع المعادي';
const category = 'ملابس';
const product = 'تيشيرت قطن';

test.describe.serial('implemented features in Arabic with Arabic data', () => {
  let browser: Browser;
  let page: Page;
  let consoleProblems: string[];
  /** The variant stocked in the inventory test (35 left at the main store afterwards). */
  let stockedSku = '';

  test.beforeAll(async ({ browser: b }) => {
    browser = b;
    page = await browser.newPage({ viewport: { width: 1440, height: 900 }, ignoreHTTPSErrors: true });
    consoleProblems = watchConsole(page);
    await page.addInitScript(() => {
      if (!localStorage.getItem('pms_lang')) localStorage.setItem('pms_lang', 'ar');
    });
  });

  test.afterAll(async () => {
    expect(consoleProblems.filter(p => !p.includes('Failed to load resource'))).toEqual([]);
    await page.close();
  });

  test('register a new organization in Arabic', async () => {
    await page.goto('/login');
    await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
    await page.getByRole('link', { name: ar('auth.login.createOrganization') }).click();

    // Client-side validation is translated (browser bubbles are disabled with novalidate).
    await page.getByRole('button', { name: ar('auth.register.submit') }).click();
    await expect(page.getByText(ar('auth.register.missingFields'))).toBeVisible();

    await page.locator('#org').fill(org);
    await page.locator('#fullName').fill(admin);
    await page.locator('#email').fill(account.email);
    await page.locator('#password').fill(account.password);
    await page.locator('#store').fill(mainStore);
    await page.getByRole('button', { name: ar('auth.register.submit') }).click();

    await expect(page).toHaveURL(/\/dashboard$/);
    await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
    await expect(page.locator('.sidebar-footer-name')).toHaveText(admin);
    await expect(page.locator('.sidebar-footer-role')).toHaveText(ar('roles.Admin'));
    await expect(page.locator('.sidebar-brand-sub')).toHaveText(org);
    await expect(page.locator('.sidebar-footer-avatar')).toHaveText('أم');
  });

  test('categories and attributes accept Arabic names and keys', async () => {
    await page.getByRole('link', { name: ar('nav.categories') }).click();
    await page.getByRole('button', { name: ar('categories.add') }).first().click();
    await field(modal(page), ar('categories.name')).fill(category);
    await modal(page).getByRole('button', { name: ar('common.create') }).click();
    await expect(page.locator('.cats-item-name', { hasText: category })).toBeVisible();

    for (const [key, label] of [['مقاس', 'المقاس'], ['لون', 'اللون']]) {
      await field(page, ar('categories.attributeKey')).fill(key);
      await field(page, ar('categories.attributeLabel')).fill(label);
      await page.getByRole('button', { name: ar('categories.addAttribute') }).click();
      await expect(rows(page).filter({ hasText: label })).toContainText(key);
    }
    await expect(page.locator('.cats-item-sub')).toHaveText(ar('categories.attributeCount', { count: 2 }));
  });

  test('a product with an Arabic variant matrix (Arabic comma separators)', async () => {
    await page.getByRole('link', { name: ar('nav.products') }).click();
    await page.getByRole('button', { name: ar('products.add') }).click();
    const m = modal(page);

    await field(m, ar('products.name')).fill(product);
    await field(m, ar('fields.category')).selectOption(category);
    await field(m, ar('products.defaultPrice', { currency: 'EGP' })).fill('150');
    await field(m, ar('products.defaultCost', { currency: 'EGP' })).fill('60');

    await m.getByRole('button', { name: ar('products.matrix.show') }).click();
    await m.locator('.matrix-axis', { hasText: 'المقاس' }).locator('input').fill('صغير، كبير');
    await m.locator('.matrix-axis', { hasText: 'اللون' }).locator('input').fill('أحمر');
    await expect(m.getByText(ar('products.matrix.combinations', { count: 2 }))).toBeVisible();
    await m.getByRole('button', { name: ar('products.matrix.generate'), exact: true }).click();

    // Arabic values survive into the generated SKUs instead of collapsing to empty parts.
    const skus = m.locator(`.variant-table input[placeholder="${ar('fields.sku')}"]`);
    await expect(skus).toHaveCount(2);
    const values = await skus.evaluateAll(inputs => inputs.map(i => (i as HTMLInputElement).value));
    expect(values.some(v => v.includes('صغير'))).toBe(true);
    expect(values.some(v => v.includes('كبير'))).toBe(true);
    expect(new Set(values).size).toBe(2);

    await m.getByRole('button', { name: ar('products.save') }).click();
    await expect(page.locator('.modal-overlay')).toHaveCount(0);

    const productRows = rows(page).filter({ hasText: product });
    await expect(productRows).toHaveCount(2);
    await expect(productRows.first()).toContainText(category);
    await expect(productRows.filter({ hasText: 'صغير' })).toContainText('مقاس: صغير');
    await expect(productRows.first()).toContainText('150.00');
    await expect(productRows.first()).toContainText(ar('products.status.active'));

    // Search by Arabic text.
    const search = page.getByPlaceholder(ar('inventory.searchPlaceholder'));
    await search.fill('تيشيرت');
    await expect(rows(page).filter({ hasText: product })).toHaveCount(2);
    await search.fill('غير موجود');
    await expect(page.getByText(ar('products.noMatches'))).toBeVisible();
    await search.fill('');
  });

  test('the product dialog keeps unsaved changes on an outside click or Escape', async () => {
    const overlay = page.locator('.modal-overlay');
    const hint = modal(page).getByText(ar('common.unsavedHint'));

    // Untouched: an outside click closes it.
    await page.getByRole('button', { name: ar('products.add') }).click();
    await expect(modal(page)).toBeVisible();
    await overlay.click({ position: { x: 5, y: 5 } });
    await expect(overlay).toHaveCount(0);

    // Typed into: neither an outside click nor Escape closes it; the footer says why.
    await page.getByRole('button', { name: ar('products.add') }).click();
    await field(modal(page), ar('products.name')).fill('منتج لم يُحفظ');
    await overlay.click({ position: { x: 5, y: 5 } });
    await expect(modal(page)).toBeVisible();
    await expect(hint).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(modal(page)).toBeVisible();
    await expect(field(modal(page), ar('products.name'))).toHaveValue('منتج لم يُحفظ');

    // Cancel still closes and discards.
    await modal(page).getByRole('button', { name: ar('common.cancel'), exact: true }).click();
    await expect(overlay).toHaveCount(0);
    await expect(rows(page).filter({ hasText: 'منتج لم يُحفظ' })).toHaveCount(0);
  });

  test('a duplicate SKU is reported in Arabic with the SKU interpolated', async () => {
    const existingSku = (await cell(rows(page).filter({ hasText: product }).first(), 1).innerText()).trim();

    await page.getByRole('button', { name: ar('products.add') }).click();
    const m = modal(page);
    await field(m, ar('products.name')).fill('بنطلون جينز');
    await field(m, ar('fields.category')).selectOption(category);
    await m.locator(`.variant-table input[placeholder="${ar('fields.sku')}"]`).first().fill(existingSku);
    await m.getByRole('button', { name: ar('products.save') }).click();

    await expect(page.getByText(ar('errors.PRODUCT.SKU_TAKEN', { sku: existingSku }))).toBeVisible();
    await page.locator('.modal-close').click();
  });

  test('stores: create an Arabic-named branch; duplicates are rejected in Arabic', async () => {
    await page.getByRole('link', { name: ar('nav.stores') }).click();
    await expect(rows(page).filter({ hasText: mainStore })).toHaveCount(1);

    await page.getByRole('button', { name: ar('stores.add') }).click();
    await field(modal(page), ar('stores.name')).fill(branch);
    await field(modal(page), ar('stores.address')).fill('القاهرة');
    await modal(page).getByRole('button', { name: ar('stores.save') }).click();
    await expect(rows(page).filter({ hasText: branch })).toContainText('القاهرة');

    await page.getByRole('button', { name: ar('stores.add') }).click();
    await field(modal(page), ar('stores.name')).fill(branch);
    await modal(page).getByRole('button', { name: ar('stores.save') }).click();
    await expect(modal(page).getByText(ar('errors.STORE.NAME_TAKEN', { name: branch }))).toBeVisible();
    await page.locator('.modal-close').click();
  });

  test('inventory: add, adjust, transfer, history and reorder point', async () => {
    await page.getByRole('link', { name: ar('nav.inventory') }).click();

    // Add to stock — the default reason is pre-filled in the user's language.
    await page.getByRole('button', { name: ar('inventory.addItem'), exact: true }).click();
    const add = modal(page);
    await expect(field(add, ar('inventory.reason'))).toHaveValue(ar('inventory.add.defaultReason'));
    const variantLabel = (await field(add, ar('fields.productId')).locator('option:checked').innerText()).trim();
    const sku = variantLabel.split('—').pop()!.trim();
    stockedSku = sku;
    await field(add, ar('inventory.add.initialQuantity')).fill('50');
    await add.getByRole('button', { name: ar('inventory.add.submit') }).click();
    await expect(page.locator('.modal-overlay')).toHaveCount(0);

    const mainRow = rows(page).filter({ hasText: sku }).filter({ hasText: mainStore });
    await expect(cell(mainRow, 3)).toHaveText('50');
    await expect(cell(mainRow, 5)).toContainText(ar('inventory.status.in-stock'));

    // Adjust: remove 10 with an Arabic reason.
    await mainRow.getByRole('button', { name: ar('inventory.adjust'), exact: true }).click();
    await field(modal(page), ar('inventory.adjustForm.direction')).selectOption('remove');
    await field(modal(page), ar('fields.quantity')).fill('10');
    await field(modal(page), ar('inventory.reason')).fill('تصحيح جرد');
    await modal(page).getByRole('button', { name: ar('inventory.adjustForm.submit') }).click();
    await expect(cell(mainRow, 3)).toHaveText('40');

    // Server-side business rule, reported in Arabic.
    await mainRow.getByRole('button', { name: ar('inventory.adjust'), exact: true }).click();
    await field(modal(page), ar('inventory.adjustForm.direction')).selectOption('remove');
    await field(modal(page), ar('fields.quantity')).fill('1000');
    await modal(page).getByRole('button', { name: ar('inventory.adjustForm.submit') }).click();
    await expect(modal(page).getByText(ar('errors.INVENTORY.NEGATIVE_STOCK'))).toBeVisible();
    await page.locator('.modal-close').click();

    // Transfer 5 to the Arabic-named branch.
    await mainRow.getByRole('button', { name: ar('inventory.transfer'), exact: true }).click();
    await expect(field(modal(page), ar('inventory.to'))).toHaveValue(/.+/);
    await expect(field(modal(page), ar('inventory.to')).locator('option:checked')).toHaveText(branch);
    await field(modal(page), ar('fields.quantity'), { exact: false }).fill('1000');
    await modal(page).getByRole('button', { name: ar('inventory.transfer'), exact: true }).click();
    await expect(modal(page).getByText(ar('errors.INVENTORY.INSUFFICIENT_STOCK', { available: 40, requested: 1000 }))).toBeVisible();
    await field(modal(page), ar('fields.quantity'), { exact: false }).fill('5');
    await field(modal(page), ar('inventory.notes')).fill('تحويل تجريبي');
    await modal(page).getByRole('button', { name: ar('inventory.transfer'), exact: true }).click();
    await expect(page.locator('.modal-overlay')).toHaveCount(0);

    await expect(cell(mainRow, 3)).toHaveText('35');
    const branchRow = rows(page).filter({ hasText: sku }).filter({ hasText: branch });
    await expect(cell(branchRow, 3)).toHaveText('5');

    // History shows the transfer, its translated status and the Arabic note.
    await page.getByRole('button', { name: ar('inventory.transferHistory') }).click();
    const historyRow = modal(page).locator('tbody tr').filter({ hasText: branch }).first();
    await expect(historyRow).toContainText(mainStore);
    await expect(historyRow).toContainText(ar('inventory.transferStatus.Completed'));
    await historyRow.getByRole('button', { name: ar('inventory.history.items') }).click();
    await expect(modal(page).getByText('تحويل تجريبي')).toBeVisible();
    await page.locator('.modal-close').click();

    // Reorder point: client-side validation first, then a value that flags low stock.
    await mainRow.getByTitle(ar('inventory.reorder.editFor', { sku })).click();
    await field(modal(page), ar('fields.reorderPoint')).fill('-1');
    await modal(page).getByRole('button', { name: ar('common.save'), exact: true }).click();
    await expect(modal(page).getByText(ar('inventory.validation.reorderWholeNumber'))).toBeVisible();
    await field(modal(page), ar('fields.reorderPoint')).fill('40');
    await modal(page).getByRole('button', { name: ar('common.save'), exact: true }).click();
    await expect(cell(mainRow, 5)).toContainText(ar('inventory.status.low'));
    await expect(cell(mainRow, 6)).toHaveText(/\d{4}/); // localized date with Western digits
  });

  test('settings: the default tax rate is saved with an Arabic name', async () => {
    await page.getByRole('link', { name: ar('nav.settings') }).click();
    await page.locator('.settings-nav-item', { hasText: ar('settings.sections.taxes') }).click();
    await field(page, ar('settings.taxes.name')).fill('ضريبة القيمة المضافة');
    await field(page, ar('settings.taxes.defaultRate')).fill('14');
    await page.getByRole('button', { name: ar('common.save'), exact: true }).click();
    await expect(page.getByText(ar('settings.taxes.saved'))).toBeVisible();

    await page.reload();
    await page.locator('.settings-nav-item', { hasText: ar('settings.sections.taxes') }).click();
    await expect(field(page, ar('settings.taxes.name'))).toHaveValue('ضريبة القيمة المضافة');
    await expect(field(page, ar('settings.taxes.defaultRate'))).toHaveValue('14');
  });

  test('POS: scan, search, stock limits, taxed cash sale with change', async () => {
    await page.getByRole('link', { name: ar('nav.pos') }).click();
    const scanBar = page.getByPlaceholder(ar('pos.scanPlaceholder'));
    await expect(scanBar).toBeFocused();

    // Unknown code → translated error naming the code.
    await scanBar.fill('غير-موجود');
    await scanBar.press('Enter');
    await expect(page.locator('.pos-notice')).toHaveText(ar('errors.POS.ITEM_NOT_FOUND', { code: 'غير-موجود' }));

    // The unstocked variant can't be sold here.
    const token = await page.evaluate(() => localStorage.getItem('pms_token'));
    const api = await apiContext(token!);
    const variants = (await (await api.get('product?pageSize=50')).json()).data.items as { sku: string; name: string }[];
    await api.dispose();
    const unstockedSku = variants.find(v => v.name === product && v.sku !== stockedSku)!.sku;
    await scanBar.fill(unstockedSku);
    await scanBar.press('Enter');
    await expect(page.locator('.pos-notice')).toHaveText(ar('pos.notEnoughStock', { sku: unstockedSku, onHand: 0 }));

    // Scan by SKU in lower case (SKUs match case-insensitively), then add another from the grid.
    await scanBar.fill(stockedSku.toLowerCase());
    await scanBar.press('Enter');
    await expect(page.locator('.cart-item')).toHaveCount(1);
    await expect(page.locator('.cart-item')).toContainText(product);
    await expect(scanBar).toHaveValue('');

    await scanBar.fill('تيشيرت');
    const tile = page.locator('.product-tile:not(.out)', { hasText: product }).first();
    await expect(tile.locator('.tile-stock')).toHaveText('35');
    // Only the stocked variant is on the grid: the unstocked one isn't shown.
    await expect(page.locator('.product-tile', { hasText: product })).toHaveCount(1);
    await tile.click();
    await expect(page.locator('.qty-value')).toHaveText('2');

    // 2 × 150 = 300 + 14% tax 42 = 342 (tax-exclusive, Western digits in Arabic).
    const totals = page.locator('.cart-totals');
    await expect(totals).toContainText('300.00');
    await expect(totals).toContainText('42.00');
    await expect(totals.locator('.grand')).toContainText('342.00');

    // Pay cash 400 → change 58.
    await page.keyboard.press('F4');
    await expect(page.getByText(ar('pos.totalDue'))).toBeVisible();
    await page.locator('.cash-input').fill('400');
    await expect(page.locator('.change-value')).toContainText('58.00');
    await page.getByRole('button', { name: ar('pos.completeSale') }).click();

    const success = page.locator('.success-screen');
    await expect(success).toContainText(ar('pos.success'));
    await expect(success.locator('.success-order')).toHaveText(/\d+/);
    await expect(success).toContainText('342.00');
    await expect(success.locator('.success-change')).toContainText('58.00');
    await page.getByRole('button', { name: ar('pos.newTransaction') }).click();
    await expect(page.locator('.cart-item')).toHaveCount(0);

    // Stock went down at the store: the grid now shows 33.
    await scanBar.fill('تيشيرت');
    await expect(page.locator('.product-tile:not(.out)', { hasText: product }).first().locator('.tile-stock')).toHaveText('33');
  });

  test('POS: card payment, English receipt, sales history and void', async () => {
    const scanBar = page.getByPlaceholder(ar('pos.scanPlaceholder'));
    await scanBar.fill(stockedSku);
    await scanBar.press('Enter');
    await expect(page.locator('.cart-item')).toHaveCount(1);

    // 150 + 14% = 171.00, all by card (one tender pays the sale; no split).
    await page.keyboard.press('F4');
    await page.getByRole('radio', { name: ar('sales.payment.card') }).click();
    await page.getByLabel(ar('pos.reference')).fill('AUTH-77');
    await page.getByRole('button', { name: ar('pos.completeSale') }).click();

    const success = page.locator('.success-screen');
    await expect(success).toContainText(ar('pos.success'));
    await expect(success).toContainText('171.00');
    // Arabic shows "طلب رقم 2" (no "#"); receipts and the history list show "#2".
    const cardNumber = '#' + (await success.locator('.success-order').innerText()).match(/\d+/)![0];

    // The printed receipt is English whatever the UI language; product names print as entered.
    const receipt = success.locator('.receipt-print');
    await expect(receipt).toHaveAttribute('lang', 'en');
    await expect(receipt).toContainText(cardNumber);
    await expect(receipt).toContainText(product);
    for (const text of ['Receipt', 'Cashier', 'TOTAL', 'Card (AUTH-77)', '171.00', 'Thank you']) {
      await expect(receipt).toContainText(text);
    }
    await page.getByRole('button', { name: ar('pos.printReceipt') }).click();
    await page.getByRole('button', { name: ar('pos.newTransaction') }).click();

    // Sales history: today's two sales, newest first, searchable by Arabic product name.
    await page.getByRole('link', { name: ar('nav.sales') }).click();
    await expect(page.getByRole('heading', { name: ar('sales.history.title') })).toBeVisible();
    await expect(rows(page)).toHaveCount(2);
    await expect(rows(page).first()).toContainText(cardNumber);
    await expect(rows(page).first()).toContainText(ar('sales.payment.card'));
    // "#n" matches that receipt number only.
    await page.getByPlaceholder(ar('sales.history.searchPlaceholder')).fill(cardNumber);
    await expect(rows(page)).toHaveCount(1);
    await page.getByPlaceholder(ar('sales.history.searchPlaceholder')).fill('قطن');
    await expect(rows(page)).toHaveCount(2);

    // Void the earlier 342.00 cash sale (2 units): a reason is required, then stock goes back.
    const cashSale = rows(page).filter({ hasText: '342.00' });
    await cashSale.click();
    await expect(modal(page)).toContainText(product);
    await page.getByRole('button', { name: ar('sales.void.action') }).click();
    await page.getByRole('button', { name: ar('sales.void.confirm') }).click();
    await expect(modal(page).getByRole('alert')).toHaveText(ar('sales.void.reasonRequired'));
    await page.getByLabel(ar('sales.void.reason')).fill('العميل غيّر رأيه');
    await page.getByRole('button', { name: ar('sales.void.confirm') }).click();

    await expect(modal(page).locator('.void-banner')).toContainText(ar('sales.void.voidedBanner'));
    await expect(modal(page).locator('.void-banner')).toContainText('العميل غيّر رأيه');
    await expect(page.getByRole('button', { name: ar('sales.void.action') })).toHaveCount(0);
    await expect(modal(page).locator('.receipt-print')).toContainText('*** VOIDED ***');
    await page.locator('.modal-close').click();
    await expect(cashSale.locator('.badge')).toHaveText(ar('sales.status.Voided'));

    // 35 stocked − 2 − 1 sold + 2 voided = 34.
    await page.getByRole('link', { name: ar('nav.pos') }).click();
    await page.getByPlaceholder(ar('pos.scanPlaceholder')).fill('تيشيرت');
    await expect(page.locator('.product-tile:not(.out)', { hasText: product }).first().locator('.tile-stock')).toHaveText('34');
  });

  test('returns: take back the card sale, English return slip, returns list', async () => {
    await page.getByRole('link', { name: ar('nav.sales') }).click();
    const cardSale = rows(page).filter({ hasText: '171.00' });
    await cardSale.click();
    await page.getByRole('button', { name: ar('sales.history.returnItems') }).click();

    // Items: the condition decides the default for restocking; the cashier can override it.
    const wizard = page.locator('.return-wizard');
    await expect(wizard).toContainText(product);
    await wizard.getByRole('button', { name: ar('returns.wizard.continue') }).click();
    await expect(wizard.getByRole('alert')).toHaveText(ar('returns.wizard.selectItems'));
    await wizard.getByLabel(ar('returns.wizard.returnQtyFor', { product })).fill('1');
    await wizard.getByLabel(ar('returns.condition')).selectOption('damaged');
    const restock = wizard.getByRole('checkbox', { name: ar('returns.wizard.restockShort') });
    await expect(restock).not.toBeChecked();
    await restock.check();
    await expect(wizard.locator('.wizard-total')).toContainText('171.00');
    await wizard.getByRole('button', { name: ar('returns.wizard.continue') }).click();

    // Refund: a reason is required; the method defaults to the sale's tender (card).
    await wizard.getByRole('button', { name: ar('returns.wizard.confirm') }).click();
    await expect(wizard.getByRole('alert')).toHaveText(ar('returns.wizard.reasonRequired'));
    await expect(wizard.getByRole('radio', { name: ar('sales.payment.card') })).toHaveAttribute('aria-checked', 'true');
    await wizard.getByLabel(ar('returns.wizard.reason')).selectOption('wrongSize');
    await wizard.getByLabel(ar('returns.wizard.note')).fill('المقاس صغير');
    await wizard.getByRole('radio', { name: ar('sales.payment.card') }).click();
    await wizard.getByRole('button', { name: ar('returns.wizard.confirm') }).click();

    await expect(wizard.locator('.return-done')).toContainText(ar('returns.wizard.doneTitle', { number: '1' }));
    await expect(wizard.locator('.done-amount')).toContainText('171.00');
    // The slip is English whatever the UI language; names and the note print as entered.
    const slip = wizard.locator('.receipt-print');
    await expect(slip).toHaveAttribute('lang', 'en');
    for (const text of ['*** RETURN ***', 'R-1', 'Wrong size', 'Damaged', 'REFUND', '171.00', 'Card', product, 'المقاس صغير']) {
      await expect(slip).toContainText(text);
    }
    await wizard.getByRole('button', { name: ar('returns.printSlip') }).click();
    await wizard.getByRole('button', { name: ar('returns.wizard.done') }).click();
    await expect(wizard).toHaveCount(0);

    // The sale is now fully returned: refunded total shown, no more returns or voids.
    await expect(modal(page).locator('.refunded')).toContainText('171.00');
    await expect(modal(page)).toContainText(ar('sales.history.returnedQty', { count: '1' }));
    await expect(page.getByRole('button', { name: ar('sales.history.returnItems') })).toHaveCount(0);
    await page.locator('.modal-close').click();
    await expect(cardSale.locator('.badge')).toHaveText(ar('sales.status.Returned'));

    // Returns screen: the return, its totals, Arabic search and detail.
    await page.getByRole('link', { name: ar('nav.returns') }).click();
    await expect(page.getByRole('heading', { name: ar('returns.title') })).toBeVisible();
    await expect(rows(page)).toHaveCount(1);
    await expect(rows(page).first()).toContainText('R-1');
    await expect(rows(page).first()).toContainText(ar('returns.reasons.wrongSize'));
    await expect(rows(page).first()).toContainText(ar('sales.payment.card'));
    await expect(page.locator('.ret-summary')).toContainText('171.00');
    await page.getByPlaceholder(ar('returns.searchPlaceholder')).fill('قطن');
    await expect(rows(page)).toHaveCount(1);
    await page.getByPlaceholder(ar('returns.searchPlaceholder')).fill('R-9');
    await expect(page.getByText(ar('returns.empty'))).toBeVisible();
    await page.getByPlaceholder(ar('returns.searchPlaceholder')).fill('');
    await rows(page).first().click();
    await expect(modal(page)).toContainText('المقاس صغير');
    await expect(modal(page)).toContainText(ar('returns.conditions.damaged'));
    await expect(modal(page)).toContainText(ar('returns.restocked'));
    await page.locator('.modal-close').click();

    // Restocked: 34 + 1 = 35.
    await page.getByRole('link', { name: ar('nav.pos') }).click();
    await page.getByPlaceholder(ar('pos.scanPlaceholder')).fill('تيشيرت');
    await expect(page.locator('.product-tile:not(.out)', { hasText: product }).first().locator('.tile-stock')).toHaveText('35');
  });

  test('purchasing: an Arabic supplier, a purchase order, a partial receipt raises stock', async () => {
    const supplier = 'شركة الأقمشة الحديثة';
    await page.getByRole('link', { name: ar('nav.inventory') }).click();
    const stockRow = rows(page).filter({ hasText: stockedSku }).filter({ hasText: mainStore });
    const before = Number((await cell(stockRow, 3).innerText()).trim());

    // Suppliers: client-side validation, then an Arabic supplier; a duplicate name is refused in Arabic.
    await page.getByRole('link', { name: ar('nav.suppliers') }).click();
    await page.getByRole('button', { name: ar('suppliers.add') }).click();
    await modal(page).getByRole('button', { name: ar('common.save'), exact: true }).click();
    await expect(modal(page).getByRole('alert')).toHaveText(ar('suppliers.form.nameRequired'));
    await field(modal(page), ar('suppliers.form.name')).fill(supplier);
    await field(modal(page), ar('suppliers.form.contactName')).fill('سارة أحمد');
    await field(modal(page), ar('suppliers.form.phone')).fill('+20 100 000 0000');
    await modal(page).getByRole('button', { name: ar('common.save'), exact: true }).click();
    await expect(page.locator('.modal-overlay')).toHaveCount(0);
    await expect(rows(page).filter({ hasText: supplier })).toContainText('سارة أحمد');

    await page.getByRole('button', { name: ar('suppliers.add') }).click();
    await field(modal(page), ar('suppliers.form.name')).fill(supplier);
    await modal(page).getByRole('button', { name: ar('common.save'), exact: true }).click();
    await expect(modal(page).getByRole('alert')).toHaveText(ar('errors.SUPPLIER.NAME_TAKEN', { name: supplier }));
    await page.locator('.modal-close').click();

    // A purchase order for 10 of the stocked item at 12.50, delivered to the main store.
    await page.getByRole('link', { name: ar('nav.purchases') }).click();
    await page.getByRole('link', { name: ar('purchases.new') }).click();
    await page.getByRole('button', { name: ar('purchases.editor.saveAndOrder') }).click();
    await expect(page.getByRole('alert')).toHaveText(ar('purchases.editor.errors.supplierRequired'));
    await field(page, ar('purchases.supplier')).selectOption({ label: supplier });
    await field(page, ar('purchases.deliverTo')).selectOption({ label: mainStore });
    await page.getByPlaceholder(ar('purchases.editor.searchItems')).fill(stockedSku);
    await page.locator('.picker-item').filter({ hasText: stockedSku }).first().click();
    await page.getByLabel(ar('purchases.editor.quantityOf', { sku: stockedSku })).fill('10');
    await page.getByLabel(ar('purchases.editor.costOf', { sku: stockedSku })).fill('12.5');
    await expect(page.locator('.po-totals .grand')).toContainText('125.00');

    // "Save and order" asks first, naming the supplier, the line count and the total; Cancel sends nothing.
    await page.getByRole('button', { name: ar('purchases.editor.saveAndOrder') }).click();
    const confirmOrder = page.getByRole('alertdialog', { name: ar('purchases.editor.confirmOrderTitle') });
    await expect(confirmOrder).toContainText(supplier);
    await expect(confirmOrder).toContainText('125.00');
    await confirmOrder.getByRole('button', { name: ar('common.cancel'), exact: true }).click();
    await expect(confirmOrder).toHaveCount(0);
    await expect(page).toHaveURL(/\/purchases\/new$/);
    await expect(page.getByRole('heading', { name: ar('purchases.editor.newTitle') })).toBeVisible();
    await page.getByRole('button', { name: ar('purchases.editor.saveAndOrder') }).click();
    await confirmOrder.getByRole('button', { name: ar('purchases.editor.placeOrder'), exact: true }).click();

    await expect(page.getByRole('heading', { name: /PO-\d+/ })).toContainText(ar('purchases.status.Ordered'));
    await expect(page.locator('.facts-card')).toContainText(supplier);

    // Receive 4: more than what's left is refused before it reaches the server.
    await page.getByRole('button', { name: ar('purchases.detail.receive') }).click();
    const receive = modal(page);
    // Once a quantity is changed, an outside click or Escape keeps the dialog and says why.
    await receive.getByLabel(ar('purchases.editor.quantityOf', { sku: stockedSku })).fill('3');
    await page.locator('.modal-overlay').click({ position: { x: 5, y: 5 } });
    await expect(receive.getByText(ar('common.unsavedHint'))).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(receive).toBeVisible();
    await receive.getByLabel(ar('purchases.editor.quantityOf', { sku: stockedSku })).fill('11');
    await receive.getByRole('button', { name: ar('purchases.receive.confirm'), exact: true }).click();
    await expect(receive.getByRole('alert')).toHaveText(ar('purchases.receive.errors.quantity'));
    await receive.getByLabel(ar('purchases.editor.quantityOf', { sku: stockedSku })).fill('4');
    await receive.getByRole('button', { name: ar('purchases.receive.confirm'), exact: true }).click();
    await expect(page.locator('.modal-overlay')).toHaveCount(0);

    await expect(page.getByRole('heading', { name: /PO-\d+/ })).toContainText(ar('purchases.status.PartiallyReceived'));
    await expect(page.locator('.receipt')).toHaveCount(1);
    await expect(page.locator('.po-totals .grand')).toContainText('50.00');

    // The list shows it under its status tile; the stock rose by 4.
    await page.getByRole('complementary').getByRole('link', { name: ar('nav.purchases') }).click();
    await page.locator('.summary-tile', { hasText: ar('purchases.status.PartiallyReceived') }).click();
    await expect(rows(page)).toHaveCount(1);
    await expect(rows(page).first()).toContainText(supplier);
    await page.getByRole('complementary').getByRole('link', { name: ar('nav.inventory') }).click();
    await expect(cell(stockRow, 3)).toHaveText(String(before + 4));
  });

  test('purchasing: pay part of the order, the supplier shows what is owed, pay the rest', async () => {
    const supplier = 'شركة الأقمشة الحديثة';
    const sidebar = page.getByRole('complementary');

    // The order from the previous test: 10 × 12.50 = 125.00, 4 received, nothing paid.
    await sidebar.getByRole('link', { name: ar('nav.purchases') }).click();
    await rows(page).filter({ hasText: supplier }).first().click();
    const payCard = page.locator('.pay-card');
    await expect(payCard).toContainText(ar('purchases.paymentStatus.Unpaid'));
    await expect(payCard).toContainText('125.00');

    // Pay part: more than what's left is refused in Arabic; then 50 with an Arabic note.
    await page.getByRole('button', { name: ar('purchases.payment.payPart') }).click();
    await field(modal(page), ar('purchases.payment.amount')).fill('500');
    await modal(page).getByRole('button', { name: ar('purchases.payment.confirm'), exact: true }).click();
    await expect(modal(page).getByRole('alert')).toHaveText(ar('purchases.payment.errors.tooMuch'));
    await field(modal(page), ar('purchases.payment.amount')).fill('50');
    await field(modal(page), ar('purchases.notes')).fill('دفعة أولى نقدًا');
    await modal(page).getByRole('button', { name: ar('purchases.payment.confirm'), exact: true }).click();
    await expect(page.locator('.modal-overlay')).toHaveCount(0);
    await expect(payCard).toContainText(ar('purchases.paymentStatus.PartiallyPaid'));
    await expect(payCard.locator('.pay-value.owed')).toContainText('75.00');
    await expect(page.locator('.pay-history')).toContainText('دفعة أولى نقدًا');

    // The supplier shows what is owed; its link lists the orders still to pay.
    await sidebar.getByRole('link', { name: ar('nav.suppliers') }).click();
    const supplierRow = rows(page).filter({ hasText: supplier });
    await expect(supplierRow.locator('.owed')).toContainText('75.00');
    await page.getByLabel(ar('suppliers.owedOnly')).check();
    await expect(rows(page)).toHaveCount(1);
    await supplierRow.locator('.owed').click();
    await expect(rows(page)).toHaveCount(1);
    await expect(rows(page).first()).toContainText(ar('purchases.paymentStatus.PartiallyPaid'));

    // Pay the rest in one click.
    await rows(page).first().click();
    await expect(page.locator('.pay-actions .btn-primary')).toContainText('75.00');
    await page.locator('.pay-actions .btn-primary').click();
    await expect(field(modal(page), ar('purchases.payment.amount'))).toHaveValue('75');
    await modal(page).getByRole('button', { name: ar('purchases.payment.confirm'), exact: true }).click();
    await expect(payCard).toContainText(ar('purchases.paymentStatus.Paid'));
    await expect(page.locator('.pay-actions')).toHaveCount(0);

    await sidebar.getByRole('link', { name: ar('nav.suppliers') }).click();
    await expect(rows(page).filter({ hasText: supplier }).locator('.owed')).toHaveCount(0);
  });

  test('dashboard and reports: the voided sale is left out, the return comes off, stock is valued', async () => {
    // Today so far: a 342.00 cash sale (voided), a 171.00 card sale of one 150.00 tee, and that
    // tee taken back (171.00 refunded, 150.00 of it before tax). So one sale and nothing net.
    const sidebar = page.getByRole('complementary');
    await sidebar.getByRole('link', { name: ar('nav.dashboard') }).click();
    await expect(page.getByRole('heading', { name: ar('nav.dashboard') })).toBeVisible();
    await expect(page.getByTestId('kpi-sale-count')).toHaveText('1');
    await expect(page.getByTestId('kpi-net-sales')).toHaveText(/(^|[^\d,.])0\.00/);
    await expect(page.getByTestId('kpi-refunds')).toContainText('171.00');
    await expect(page.getByText(ar('dashboard.returnCount', { count: 1 }))).toBeVisible();
    const recent = page.locator('.card', { hasText: ar('dashboard.recentSales') });
    await expect(recent.locator('tbody tr')).toHaveCount(2);
    await expect(recent).toContainText(ar('sales.status.Voided'));
    await expect(page.locator('.card', { hasText: ar('dashboard.topProducts') })).toContainText(product);

    await page.getByRole('link', { name: ar('dashboard.viewReports') }).click();
    await expect(page.getByRole('heading', { name: ar('reports.title') })).toBeVisible();
    await page.getByRole('button', { name: ar('reports.periods.today'), exact: true }).click();
    await expect(page.getByTestId('report-sale-count')).toHaveText('1');
    await expect(page.getByTestId('report-refunds')).toContainText('171.00');
    const strip = page.locator('.stat-strip');
    await expect(strip.locator('.stat', { hasText: ar('reports.stats.grossSales') })).toContainText('150.00');
    await expect(strip.locator('.stat', { hasText: ar('reports.stats.tax') })).toContainText('21.00');
    await expect(strip.locator('.stat', { hasText: ar('reports.stats.itemsReturned') })).toContainText('1');
    await expect(page.locator('.cat-row', { hasText: category })).toBeVisible();
    await expect(page.locator('.card', { hasText: ar('reports.salesByStore') })).toContainText(mainStore);

    // An impossible custom range is caught before it reaches the server.
    await page.getByRole('button', { name: ar('reports.periods.custom'), exact: true }).click();
    await page.getByLabel(ar('reports.from'), { exact: true }).fill('2026-03-10');
    await page.getByLabel(ar('reports.to'), { exact: true }).fill('2026-03-01');
    await page.getByLabel(ar('reports.to'), { exact: true }).dispatchEvent('change');
    await expect(page.locator('.report-message')).toHaveText(ar('reports.invalidRange'));

    await page.getByRole('button', { name: ar('reports.periods.today'), exact: true }).click();
    await page.getByRole('tab', { name: ar('reports.tabs.products') }).click();
    const tee = rows(page).filter({ hasText: product });
    await expect(tee).toHaveCount(1);
    await expect(cell(tee, 2)).toHaveText('0');    // one sold, one returned
    await page.getByLabel(ar('reports.sortBy')).selectOption('quantity');
    await expect(tee).toHaveCount(1);

    await page.getByRole('tab', { name: ar('reports.tabs.inventory') }).click();
    await expect(page.getByText(ar('reports.stockIsNow'))).toBeVisible();
    await expect(page.locator('.card', { hasText: ar('reports.stock.valuation') }).locator('tbody tr', { hasText: stockedSku })).toHaveCount(1);
  });

  test('expenses: a one-off and a monthly expense in Arabic, and the profit report takes them off', async () => {
    // The currency sign can hold dots and marks (EGP in Arabic is "ج.م.‏"), so take the number itself.
    const amountIn = async (testId: string) => {
      const text = (await page.getByTestId(testId).innerText()).replace(/,/g, '');
      const value = Number(text.match(/\d+(\.\d+)?/)?.[0]);
      return /[-\u2212]/.test(text) ? -value : value;
    };
    const sidebar = page.getByRole('complementary');
    await sidebar.getByRole('link', { name: ar('nav.expenses') }).click();
    await expect(page.getByRole('heading', { name: ar('nav.expenses') })).toBeVisible();
    await expect(page.getByText(ar('expenses.empty'))).toBeVisible();

    // The form checks itself first, then saves a store's rent in Arabic.
    await page.getByRole('button', { name: ar('expenses.add') }).click();
    await modal(page).getByRole('button', { name: ar('common.save'), exact: true }).click();
    await expect(modal(page).getByRole('alert')).toHaveText(ar('expenses.errors.amountRequired'));
    await field(modal(page), ar('expenses.fields.amount')).fill('500');
    await field(modal(page), ar('expenses.fields.category')).fill('إيجار المحل');
    await field(modal(page), ar('pos.store')).selectOption({ label: mainStore });
    await field(modal(page), ar('expenses.fields.note')).fill('شهر نوفمبر');
    await modal(page).getByRole('button', { name: ar('common.save'), exact: true }).click();
    await expect(modal(page)).toHaveCount(0);
    const rent = page.locator('.exp-row', { hasText: 'إيجار المحل' });
    await expect(rent).toContainText(mainStore);
    await expect(rent).toContainText('شهر نوفمبر');
    await expect(page.getByTestId('expenses-total')).toContainText('500.00');

    // Monthly salaries from today: today's date becomes an expense at once.
    await page.getByRole('tab', { name: ar('expenses.tabs.recurring') }).click();
    await page.getByRole('button', { name: ar('expenses.recurring.add') }).click();
    await field(modal(page), ar('expenses.fields.category')).fill('رواتب');
    await field(modal(page), ar('expenses.fields.amount')).fill('1000');
    await expect(field(modal(page), ar('expenses.fields.frequency'))).toHaveValue('monthly');
    await modal(page).getByRole('button', { name: ar('common.save'), exact: true }).click();
    await expect(modal(page)).toHaveCount(0);
    const salaries = page.locator('.rec-row', { hasText: 'رواتب' });
    await expect(salaries).toContainText(ar('expenses.frequency.monthly'));
    await expect(salaries).toContainText(ar('expenses.recurring.active'));
    await salaries.getByRole('button', { name: ar('expenses.recurring.pause') }).click();
    await expect(salaries).toContainText(ar('expenses.recurring.paused'));
    await salaries.getByRole('button', { name: ar('expenses.recurring.resume') }).click();
    await expect(salaries).toContainText(ar('expenses.recurring.active'));

    await page.getByRole('tab', { name: ar('expenses.tabs.expenses') }).click();
    await expect(page.locator('.exp-row')).toHaveCount(2);
    await expect(page.locator('.exp-row', { hasText: 'رواتب' })).toContainText(ar('expenses.recurringBadge'));
    await expect(page.getByTestId('expenses-total')).toContainText('1,500.00');

    // Profit for today: gross profit − 1,500 of expenses, listed by category.
    await sidebar.getByRole('link', { name: ar('nav.reports') }).click();
    await page.getByRole('tab', { name: ar('reports.tabs.profit') }).click();
    await page.getByRole('button', { name: ar('reports.periods.today'), exact: true }).click();
    await expect(page.getByTestId('profit-expenses')).toContainText('1,500.00');
    const gross = await amountIn('profit-gross');
    await expect.poll(() => amountIn('profit-net')).toBeCloseTo(gross - 1500, 2);
    const statement = page.getByTestId('profit-statement');
    await expect(statement.locator('.pl-expense')).toHaveCount(2);
    await expect(statement.locator('.pl-expense').first()).toContainText('رواتب');   // biggest first
    await expect(statement).toContainText(ar('reports.profit.purchasesNote'));

    // One store: only its own rent counts.
    await page.getByRole('combobox', { name: ar('pos.store') }).selectOption({ label: mainStore });
    await expect(page.getByText(ar('reports.profit.storeExpensesOnly'))).toBeVisible();
    await expect(page.getByTestId('profit-expenses')).toContainText('500.00');
  });

  test('reports: the suppliers tab shows the Arabic supplier, its delivery, payments and nothing left owed', async () => {
    const supplier = 'شركة الأقمشة الحديثة';   // from the purchasing tests above
    const sidebar = page.getByRole('complementary');
    await sidebar.getByRole('link', { name: ar('nav.reports') }).click();
    await page.getByRole('tab', { name: ar('reports.tabs.suppliers') }).click();
    await page.getByRole('button', { name: ar('reports.periods.today'), exact: true }).click();
    const row = page.getByTestId('supplier-rows').locator('tbody tr', { hasText: supplier });
    await expect(row).toHaveCount(1);
    await expect(row.locator('td').nth(1)).toHaveText('1');                     // one partial delivery
    await expect(row.locator('td').nth(5)).toHaveText(/(^|[^\d,.])0\.00/);      // paid in full earlier
    await expect(page.getByTestId('suppliers-owed')).toHaveText(/(^|[^\d,.])0\.00/);
    await expect(page.getByTestId('supplier-aging')).toContainText(ar('reports.suppliers.aging.empty'));
    await expect(page.getByText(ar('reports.suppliers.owedIsNow'))).toBeVisible();
  });

  test('customers and loyalty: an Arabic customer earns points at the POS, an adjustment takes the balance below zero', async () => {
    const customer = 'منى خالد';
    const sidebar = page.getByRole('complementary');

    // Loyalty is off until it is switched on: 1 point per 10.00 paid.
    await sidebar.getByRole('link', { name: ar('nav.settings') }).click();
    await page.locator('.settings-nav-item', { hasText: ar('settings.sections.loyalty') }).click();
    const loyalty = page.locator('app-loyalty-settings');
    await expect(loyalty.locator('input[name=isEnabled]')).not.toBeChecked();
    await loyalty.locator('input[name=isEnabled]').check();
    await field(loyalty, ar('settings.loyalty.threshold', { tier: ar('customers.tier.Gold') })).fill('100');
    await loyalty.getByRole('button', { name: ar('common.save'), exact: true }).click();
    await expect(loyalty.getByRole('alert')).toHaveText(ar('errors.LOYALTY.THRESHOLDS_ORDER', { max: '100000000' }));
    await field(loyalty, ar('settings.loyalty.threshold', { tier: ar('customers.tier.Gold') })).fill('2000');
    await loyalty.getByRole('button', { name: ar('common.save'), exact: true }).click();
    await expect(loyalty.getByRole('status')).toHaveText(ar('settings.loyalty.saved'));

    // A customer with an Arabic name and a phone typed in Arabic-Indic digits.
    await sidebar.getByRole('link', { name: ar('nav.customers') }).click();
    await expect(page.getByText(ar('customers.empty'))).toBeVisible();
    await page.getByRole('button', { name: ar('customers.add') }).click();
    await field(modal(page), ar('customers.form.name')).fill(customer);
    await modal(page).getByRole('button', { name: ar('common.save'), exact: true }).click();
    await expect(modal(page).getByRole('alert')).toHaveText(ar('errors.CUSTOMER.CONTACT_REQUIRED'));
    await field(modal(page), ar('customers.form.phone')).fill('٠١٠٠٥٥٥١٢٣٤');
    await modal(page).getByRole('button', { name: ar('common.save'), exact: true }).click();
    await expect(modal(page)).toHaveCount(0);
    const row = rows(page).filter({ hasText: customer });
    await expect(row).toContainText(ar('customers.tier.Bronze'));

    // The same number in Western digits is the same phone: refused, in Arabic.
    await page.getByRole('button', { name: ar('customers.add') }).click();
    await field(modal(page), ar('customers.form.name')).fill('عميل آخر');
    await field(modal(page), ar('customers.form.phone')).fill('01005551234');
    await modal(page).getByRole('button', { name: ar('common.save'), exact: true }).click();
    await expect(modal(page).getByRole('alert')).toHaveText(ar('errors.CUSTOMER.PHONE_TAKEN', { phone: '01005551234' }));
    await modal(page).getByRole('button', { name: ar('common.cancel') }).click();

    // POS: find her by the Western digits, sell one item: 150 + 14% = 171.00 → 17 points.
    await sidebar.getByRole('link', { name: ar('nav.pos') }).click();
    await page.getByRole('button', { name: ar('pos.customer.add') }).click();
    const picker = page.getByRole('dialog', { name: ar('pos.customer.pickTitle') });
    await picker.getByRole('searchbox').fill('5551234');
    await picker.locator('.result', { hasText: customer }).click();
    await expect(page.getByTestId('sale-customer')).toContainText(customer);
    const scanBar = page.getByPlaceholder(ar('pos.scanPlaceholder'));
    await scanBar.fill(stockedSku);
    await scanBar.press('Enter');
    await expect(page.locator('.cart-totals .grand')).toContainText('171.00');
    await page.keyboard.press('F4');
    await page.getByRole('button', { name: ar('pos.exact') }).click();
    await page.getByRole('button', { name: ar('pos.completeSale') }).click();
    const success = page.locator('.success-screen');
    await expect(success.locator('.success-points')).toContainText(ar('pos.customer.earned', { customer }));
    await expect(success.locator('.success-points')).toContainText('17');
    await expect(success.locator('.receipt-print')).toContainText('Points earned');
    await page.getByRole('button', { name: ar('pos.newTransaction') }).click();

    // Sales history names the customer.
    await sidebar.getByRole('link', { name: ar('nav.sales') }).click();
    await expect(rows(page).first()).toContainText(customer);

    // The customer page: 17 points, the sale, the ledger; then −20 by hand leaves −3, in red.
    await sidebar.getByRole('link', { name: ar('nav.customers') }).click();
    await page.getByRole('link', { name: new RegExp(customer) }).click();
    await expect(page.getByTestId('points-balance')).toHaveText('17');
    const ledger = page.locator('.card', { hasText: ar('customers.detail.ledger') }).locator('tbody tr');
    await expect(ledger).toHaveCount(1);
    await expect(ledger.first()).toContainText(ar('customers.ledger.type.earn'));
    await expect(page.locator('.card', { hasText: ar('customers.detail.purchases') }).locator('tbody tr')).toHaveCount(1);

    await page.getByRole('button', { name: ar('customers.adjust.button') }).click();
    await field(modal(page), ar('customers.adjust.points')).fill('-20');
    await modal(page).getByRole('button', { name: ar('common.save'), exact: true }).click();
    await expect(modal(page).getByRole('alert')).toHaveText(ar('customers.adjust.noteRequired'));
    await field(modal(page), ar('customers.adjust.note')).fill('تصحيح رصيد');
    await modal(page).getByRole('button', { name: ar('common.save'), exact: true }).click();
    await expect(modal(page)).toHaveCount(0);
    await expect(page.getByTestId('points-balance')).toHaveText(/[-\u2212]3$/);   // Arabic may mark the sign
    await expect(page.getByTestId('points-balance')).toHaveClass(/negative/);
    await expect(ledger).toHaveCount(2);
    await expect(ledger.first()).toContainText('تصحيح رصيد');
    await expect(ledger.first()).toContainText(ar('customers.ledger.type.adjustment'));

    // A bonus brings her to 200; points then pay at 0.50 each (at least 20 at a time).
    await page.getByRole('button', { name: ar('customers.adjust.button') }).click();
    await field(modal(page), ar('customers.adjust.points')).fill('203');
    await field(modal(page), ar('customers.adjust.note')).fill('مكافأة افتتاح');
    await modal(page).getByRole('button', { name: ar('common.save'), exact: true }).click();
    await expect(page.getByTestId('points-balance')).toHaveText('200');
    await sidebar.getByRole('link', { name: ar('nav.settings') }).click();
    await page.locator('.settings-nav-item', { hasText: ar('settings.sections.loyalty') }).click();
    await loyalty.locator('input[name=redemptionEnabled]').check();
    await field(loyalty, ar('settings.loyalty.pointValue')).fill('0.5');
    await field(loyalty, ar('settings.loyalty.minRedeemPoints')).fill('20');
    await loyalty.getByRole('button', { name: ar('common.save'), exact: true }).click();
    await expect(loyalty.getByRole('status')).toHaveText(ar('settings.loyalty.saved'));

    // 171.00: 300 points are more than she has; 100 points pay 50.00 and 121.00 in cash earns 12.
    await sidebar.getByRole('link', { name: ar('nav.pos') }).click();
    await page.getByRole('button', { name: ar('pos.customer.add') }).click();
    await picker.getByRole('searchbox').fill('5551234');
    await picker.locator('.result', { hasText: customer }).click();
    await scanBar.fill(stockedSku);
    await scanBar.press('Enter');
    await expect(page.locator('.cart-totals .grand')).toContainText('171.00');
    await page.keyboard.press('F4');
    const pay = page.getByRole('dialog', { name: ar('pos.payment') });
    await pay.getByRole('radio', { name: ar('sales.payment.points') }).click();
    await pay.locator('#points-to-spend').fill('300');
    await expect(pay.getByRole('alert')).toHaveText(ar('errors.LOYALTY.INSUFFICIENT_POINTS', { balance: 200, points: 300 }));
    await pay.locator('#points-to-spend').fill('100');
    await expect(pay.getByTestId('points-worth')).toContainText('50.00');
    await pay.getByRole('button', { name: ar('pos.split.add', { amount: '' }).trim() }).click();
    await pay.getByRole('button', { name: ar('pos.exact') }).click();
    await pay.getByRole('button', { name: ar('pos.completeSale') }).click();
    await expect(success.locator('.success-points')).toContainText('12');
    await expect(success.locator('.receipt-print')).toContainText('Points (100 pts)');
    await page.getByRole('button', { name: ar('pos.newTransaction') }).click();

    // 200 − 100 + 12 = 112; the ledger says she spent 100.
    await sidebar.getByRole('link', { name: ar('nav.customers') }).click();
    await page.getByRole('link', { name: new RegExp(customer) }).click();
    await expect(page.getByTestId('points-balance')).toHaveText('112');
    await expect(ledger.filter({ hasText: ar('customers.ledger.type.redeem') })).toContainText('100');
  });

  test('partial payment: a registered customer owes the rest, and Sales collects it', async () => {
    const customer = 'منى خالد';
    const sidebar = page.getByRole('complementary');
    await sidebar.getByRole('link', { name: ar('nav.pos') }).click();
    const scanBar = page.getByPlaceholder(ar('pos.scanPlaceholder'));
    await scanBar.fill(stockedSku);
    await scanBar.press('Enter');
    await expect(page.locator('.cart-totals .grand')).toContainText('171.00');
    await page.keyboard.press('F4');
    const pay = page.getByRole('dialog', { name: ar('pos.payment') });
    // No preset amounts: "exact amount" is the only shortcut.
    await expect(pay.locator('.quick-amt')).toHaveText([ar('pos.exact')]);

    // 100 of 171.00 in cash: 71.00 owed, and it needs a registered customer first.
    await pay.locator('.cash-input').fill('100');
    const note = pay.getByTestId('partial-note');
    await expect(note.locator('.partial-owed')).toContainText('71.00');
    await expect(note).toContainText(ar('pos.partial.needsCustomer'));
    await expect(pay.locator('.modal-complete')).toBeDisabled();
    await note.getByRole('button', { name: ar('pos.partial.pickCustomer') }).click();
    const picker = page.getByRole('dialog', { name: ar('pos.customer.pickTitle') });
    await picker.getByRole('searchbox').fill('5551234');
    await picker.locator('.result', { hasText: customer }).click();
    await expect(note).toContainText(ar('pos.partial.owedBy', { customer }));
    await expect(pay.locator('.cash-input')).toHaveValue('100');
    await pay.getByRole('button', { name: ar('pos.partial.complete') }).click();

    const success = page.locator('.success-screen');
    await expect(success).toContainText(ar('pos.success'));
    const receipt = success.locator('.receipt-print');
    for (const text of ['TOTAL', '171.00', 'Paid', '100.00', 'Balance due', '71.00']) {
      await expect(receipt).toContainText(text);
    }
    const number = '#' + (await success.locator('.success-order').innerText()).match(/\d+/)![0];
    await page.getByRole('button', { name: ar('pos.newTransaction') }).click();

    // Sales: the payment filter finds it and says what she owes; the rest is collected by card.
    await sidebar.getByRole('link', { name: ar('nav.sales') }).click();
    const paymentFilter = page.getByLabel(ar('sales.paymentStatus.label'), { exact: true });
    await paymentFilter.selectOption('PartiallyPaid');
    await expect(rows(page)).toHaveCount(1);
    const row = rows(page).first();
    await expect(row).toContainText(number);
    await expect(row.getByTestId('partially-paid')).toContainText(ar('sales.paymentStatus.PartiallyPaid'));
    await expect(row.getByTestId('partially-paid')).toContainText('71.00');
    await row.click();
    await expect(modal(page).getByTestId('balance-due')).toContainText('71.00');
    await modal(page).getByRole('button', { name: ar('sales.collect.action') }).click();
    const form = modal(page).getByTestId('collect-form');
    await expect(form).toContainText(ar('sales.collect.due', { customer }));
    await form.getByRole('radio', { name: ar('sales.payment.card') }).click();
    await form.getByLabel(ar('pos.reference')).fill('AUTH-88');
    await modal(page).locator('.collect-confirm').click();

    await expect(modal(page).getByTestId('collect-form')).toHaveCount(0);
    await expect(modal(page).getByTestId('balance-due')).toHaveCount(0);
    await expect(modal(page).getByRole('button', { name: ar('sales.collect.action') })).toHaveCount(0);
    await expect(modal(page).locator('.receipt-print')).toContainText('Card (AUTH-88)');
    await page.locator('.modal-close').click();
    await expect(page.getByText(ar('sales.history.empty'))).toBeVisible();
    await paymentFilter.selectOption('Paid');
    await expect(rows(page).filter({ hasText: number })).toHaveCount(1);
    await paymentFilter.selectOption('');
  });

  test('deactivating a customer asks first; activating again does not', async () => {
    const customer = 'منى خالد';
    await page.getByRole('complementary').getByRole('link', { name: ar('nav.customers') }).click();
    const row = rows(page).filter({ hasText: customer });
    // The status badge (the one with a dot); "غير نشط" contains "نشط", so compare the whole text.
    const status = row.locator('.badge', { has: page.locator('.badge-dot') });
    await expect(status).toHaveText(ar('common.active'));

    // Cancel keeps her active.
    await row.getByRole('button', { name: ar('customers.deactivate'), exact: true }).click();
    const confirm = page.getByRole('alertdialog', { name: ar('customers.deactivateDialog.title') });
    await expect(confirm).toContainText(ar('customers.deactivateDialog.body', { name: customer }));
    await confirm.getByRole('button', { name: ar('common.cancel'), exact: true }).click();
    await expect(confirm).toHaveCount(0);
    await expect(status).toHaveText(ar('common.active'));

    // Confirmed: she leaves the Active list.
    await row.getByRole('button', { name: ar('customers.deactivate'), exact: true }).click();
    await confirm.getByRole('button', { name: ar('customers.deactivate'), exact: true }).click();
    await expect(row).toHaveCount(0);

    // Activating from the Inactive list needs no confirmation.
    await page.getByRole('toolbar', { name: ar('common.status') }).getByRole('button', { name: ar('common.inactive'), exact: true }).click();
    await row.getByRole('button', { name: ar('customers.activate'), exact: true }).click();
    await expect(page.getByRole('alertdialog')).toHaveCount(0);
    await expect(row).toHaveCount(0);
    await page.getByRole('toolbar', { name: ar('common.status') }).getByRole('button', { name: ar('common.active'), exact: true }).click();
    await expect(status).toHaveText(ar('common.active'));
  });

  test('switching to English is saved per user; data stays as entered', async () => {
    await page.getByRole('link', { name: ar('nav.inventory') }).click();
    await page.getByRole('button', { name: ar('language.switchTo', { name: 'English' }) }).click();
    await expect(page.locator('html')).toHaveAttribute('dir', 'ltr');
    await expect(page.getByRole('heading', { name: en('nav.inventory') })).toBeVisible();
    // The branch row inherited the source's reorder point (15), so its 5 units read as low stock.
    const branchRow = rows(page).filter({ hasText: branch }).first();
    await expect(branchRow).toContainText(en('inventory.status.low'));
    await expect(branchRow).toContainText(product);   // Arabic data is untouched in the English UI
    await expect(branchRow).toContainText(/مقاس: (صغير|كبير)/);
    await expect(page.locator('.sidebar-footer-role')).toHaveText(en('roles.Admin'));

    await page.reload();
    await expect(page.locator('html')).toHaveAttribute('lang', 'en');

    const token = await page.evaluate(() => localStorage.getItem('pms_token'));
    const api = await apiContext(token!);
    const me = await (await api.get('auth/me')).json();
    expect(me.data.preferredLanguage).toBe('en');
    await api.dispose();
  });

  test("signing in applies the user's saved language over the device's", async () => {
    await page.getByRole('button', { name: en('nav.logout') }).first().click();
    await expect(page).toHaveURL(/\/login$/);

    // This device switches to Arabic before sign-in…
    await page.getByRole('button', { name: en('language.switchTo', { name: 'العربية' }) }).click();
    await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');

    // …a wrong password is reported in Arabic…
    await page.locator('#email').fill(account.email);
    await page.locator('#password').fill('not-the-password');
    await page.getByRole('button', { name: ar('auth.login.submit'), exact: true }).click();
    await expect(page.getByText(ar('errors.AUTH.INVALID_CREDENTIALS'))).toBeVisible();

    // …and signing in brings back this user's own choice: English.
    await page.locator('#password').fill(account.password);
    await page.getByRole('button', { name: ar('auth.login.submit'), exact: true }).click();
    await expect(page).toHaveURL(/\/dashboard$/);
    await expect(page.locator('html')).toHaveAttribute('dir', 'ltr');
    await expect(page.getByRole('heading', { name: en('nav.dashboard') })).toBeVisible();
  });
});
