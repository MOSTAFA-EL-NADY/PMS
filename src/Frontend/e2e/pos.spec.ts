import { Locator, Page, expect, test } from '@playwright/test';
import { Session, apiContext, registerTenant, seedCatalog, signInWithStorage } from './support/api';
import { tr } from './support/i18n';
import { watchConsole } from './support/scanner';
import { cell, field, modal, rows } from './support/ui';

/**
 * The whole POS cycle in English, from an empty tenant to sales history: a cashier-admin creates
 * the catalog (categories, a product with barcoded variants — one an EAN-13, one a QR payload —
 * and a non-sellable variant), a second store, stock and the tax rate, all through the UI. Then
 * every POS feature: store context, category filter, search, barcode / QR / SKU scans (typed the
 * way a keyboard-wedge scanner sends them), scan errors, stock caps, quantity controls, clearing a
 * sale, cash with quick amounts and change, card with a reference, a three-way split tender, the
 * printed receipt, a sale that loses stock to another till, sales history, void, the narrow-screen
 * sale drawer — and that stock moves at the right store every time. Finally offline mode: selling
 * with no connection, syncing on reconnect, a stock shortfall, a checkout whose answer is lost
 * (never sold twice), and a sale the server refuses.
 */

const en = (key: string, params?: Record<string, string | number>) => tr('en', key, params);
const ar = (key: string, params?: Record<string, string | number>) => tr('ar', key, params);

const run = Date.now().toString(36);
const mainStore = 'Main Street';
const uptown = 'Uptown';
const apparel = 'Apparel';
const drinks = 'Drinks';
const tee = 'Classic Tee';
const coldBrew = 'Cold Brew';

/** Codes a scanner reads. The QR payload has the URL punctuation real QR labels carry. */
const code = {
  black: { sku: 'TEE-BLK', barcode: '4006381333931' },            // EAN-13
  white: { sku: 'TEE-WHT', barcode: `https://shop.test/p/TEE-WHT?lot=${run}` }, // QR
  red: { sku: 'TEE-RED', barcode: '' },                             // never stocked
  retired: { sku: 'TEE-OLD', barcode: 'OLD-0001' },                 // not sellable
  coldBrew: { sku: 'CB-250', barcode: '5012345678900' },
};

const scanBar = (page: Page) => page.getByPlaceholder(en('pos.scanPlaceholder'));
const tile = (page: Page, sku: string) =>
  page.locator('.product-tile', { has: page.locator('.tile-attrs', { hasText: new RegExp(`^${sku}$`) }) });
const line = (page: Page, sku: string) => page.locator('.cart-item').filter({ hasText: sku });
const notice = (page: Page) => page.locator('.pos-notice');
const payButton = (page: Page) => page.locator('.pay-btn');
const payment = (page: Page) => page.getByRole('dialog', { name: en('pos.payment') });
const success = (page: Page) => page.locator('.success-screen');
const receipt = (page: Page) => success(page).locator('.receipt-print');

/** Types a code the way a keyboard-wedge barcode/QR scanner does — fast keystrokes, then Enter. */
async function scan(page: Page, value: string) {
  await scanBar(page).pressSequentially(value, { delay: 5 });
  await scanBar(page).press('Enter');
}

async function expectTexts(scope: Locator, texts: string[]) {
  for (const text of texts) await expect(scope).toContainText(text);
}

test.describe.serial('POS full cycle: catalog → stock → scan → checkout → history', () => {
  let page: Page;
  let session: Session;
  let consoleProblems: string[];

  test.beforeAll(async ({ browser }) => {
    session = await registerTenant({ lang: 'en', organizationName: `POS Cycle ${run}`, fullName: 'Sam Cashier', storeName: mainStore });
    page = await browser.newPage({ viewport: { width: 1440, height: 900 }, ignoreHTTPSErrors: true });
    consoleProblems = watchConsole(page);
    await signInWithStorage(page, session);
    await page.goto('/dashboard');
    await expect(page.locator('html')).toHaveAttribute('lang', 'en');
  });

  test.afterAll(async () => {
    expect(consoleProblems.filter(p => !p.includes('Failed to load resource'))).toEqual([]);
    await page.close();
  });

  // ---------------------------------------------------------------- setup through the UI

  test('create the categories', async () => {
    await page.getByRole('link', { name: en('nav.categories') }).click();
    for (const name of [apparel, drinks]) {
      await page.getByRole('button', { name: en('categories.add') }).first().click();
      await field(modal(page), en('categories.name')).fill(name);
      await modal(page).getByRole('button', { name: en('common.create') }).click();
      await expect(page.locator('.cats-item-name', { hasText: name })).toBeVisible();
    }
  });

  test('add a product with barcoded variants (EAN-13 + QR) and a retired variant', async () => {
    await page.getByRole('link', { name: en('nav.products') }).click();
    await page.getByRole('button', { name: en('products.add') }).click();
    const m = modal(page);
    await field(m, en('products.name')).fill(tee);
    await field(m, en('fields.category')).selectOption(apparel);
    await field(m, en('products.defaultPrice', { currency: 'USD' })).fill('20');
    await field(m, en('products.defaultCost', { currency: 'USD' })).fill('8');

    const variants = [
      { ...code.black, price: '20', sellable: true },
      { ...code.white, price: '20', sellable: true },
      { ...code.red, price: '22', sellable: true },
      { ...code.retired, price: '15', sellable: false },
    ];
    for (let i = 1; i < variants.length; i++) {
      await m.getByRole('button', { name: `+ ${en('products.addVariant')}` }).click();
    }
    const variantRows = m.locator('.variant-table tbody tr');
    await expect(variantRows).toHaveCount(variants.length);
    for (const [i, v] of variants.entries()) {
      const row = variantRows.nth(i);
      await row.getByPlaceholder(en('fields.sku')).fill(v.sku);
      await row.getByPlaceholder('—').fill(v.barcode);
      await row.locator('input[type=number]').nth(0).fill('8');
      await row.locator('input[type=number]').nth(1).fill(v.price);
      await row.locator('input[type=checkbox]').setChecked(v.sellable);
    }
    await m.getByRole('button', { name: en('products.save') }).click();
    await expect(page.locator('.modal-overlay')).toHaveCount(0);
    // The list shows sellable variants; the retired one is kept but not listed.
    await expect(rows(page).filter({ hasText: tee })).toHaveCount(variants.length - 1);
    await expect(rows(page).filter({ hasText: code.retired.sku })).toHaveCount(0);
  });

  test('add a second product in another category', async () => {
    await page.getByRole('button', { name: en('products.add') }).click();
    const m = modal(page);
    await field(m, en('products.name')).fill(coldBrew);
    await field(m, en('fields.category')).selectOption(drinks);
    await field(m, en('products.defaultPrice', { currency: 'USD' })).fill('4.5');
    await field(m, en('products.defaultCost', { currency: 'USD' })).fill('1.2');
    const row = m.locator('.variant-table tbody tr').first();
    await row.getByPlaceholder(en('fields.sku')).fill(code.coldBrew.sku);
    await row.getByPlaceholder('—').fill(code.coldBrew.barcode);
    await row.locator('input[type=number]').nth(1).fill('4.5');
    await m.getByRole('button', { name: en('products.save') }).click();
    await expect(page.locator('.modal-overlay')).toHaveCount(0);
    await expect(rows(page).filter({ hasText: coldBrew })).toHaveCount(1);
  });

  test('open a second store', async () => {
    await page.getByRole('link', { name: en('nav.stores') }).click();
    await page.getByRole('button', { name: en('stores.add') }).click();
    await field(modal(page), en('stores.name')).fill(uptown);
    await modal(page).getByRole('button', { name: en('stores.save') }).click();
    await expect(rows(page).filter({ hasText: uptown })).toHaveCount(1);
  });

  test('stock the stores', async () => {
    await page.getByRole('link', { name: en('nav.inventory') }).click();
    const stock: [string, string, string, number][] = [
      [mainStore, tee, code.black.sku, 10],
      [mainStore, tee, code.white.sku, 3],
      [mainStore, coldBrew, code.coldBrew.sku, 20],
      [uptown, tee, code.black.sku, 5],
    ];
    for (const [store, product, sku, quantity] of stock) {
      await page.getByRole('button', { name: en('inventory.addItem'), exact: true }).click();
      const add = modal(page);
      await field(add, en('fields.storeId')).selectOption({ label: store });
      await field(add, en('fields.productId')).selectOption({ label: `${product} — ${sku}` });
      await field(add, en('inventory.add.initialQuantity')).fill(String(quantity));
      await add.getByRole('button', { name: en('inventory.add.submit') }).click();
      await expect(page.locator('.modal-overlay')).toHaveCount(0);
      await expect(cell(rows(page).filter({ hasText: sku }).filter({ hasText: store }), 3)).toHaveText(String(quantity));
    }
  });

  test('set a 10% default tax rate', async () => {
    await page.getByRole('link', { name: en('nav.settings') }).click();
    await page.locator('.settings-nav-item', { hasText: en('settings.sections.taxes') }).click();
    await field(page, en('settings.taxes.name')).fill('Sales tax');
    await field(page, en('settings.taxes.defaultRate')).fill('10');
    await page.getByRole('button', { name: en('common.save'), exact: true }).click();
    await expect(page.getByText(en('settings.taxes.saved'))).toBeVisible();
  });

  // ---------------------------------------------------------------- the POS screen

  test('POS opens ready to scan, on the home store', async () => {
    await page.getByRole('link', { name: en('nav.pos') }).click();
    await expect(scanBar(page)).toBeFocused();
    await expect(page.locator('.cart-empty')).toHaveText(en('pos.emptyCart'));
    await expect(payButton(page)).toBeDisabled();
    await expect(page.locator('.store-select option:checked')).toHaveText(mainStore);

    await expect(page.locator('.cat-pill')).toHaveText([en('common.all'), apparel, drinks]);
    // Sellable variants only: the retired one is not on the grid; the never-stocked one is, disabled.
    await expect(page.locator('.product-tile')).toHaveCount(4);
    await expect(tile(page, code.retired.sku)).toHaveCount(0);
    await expect(tile(page, code.red.sku)).toBeDisabled();
    await expect(tile(page, code.red.sku)).toHaveClass(/\bout\b/);
    await expect(tile(page, code.black.sku).locator('.tile-stock')).toHaveText('10');
    await expect(tile(page, code.white.sku).locator('.tile-stock')).toHaveText('3');
    await expect(tile(page, code.coldBrew.sku).locator('.tile-price')).toContainText('4.50');
  });

  test('category filter and search (name, partial barcode, no match)', async () => {
    await page.locator('.cat-pill', { hasText: drinks }).click();
    await expect(page.locator('.cat-pill', { hasText: drinks })).toHaveAttribute('aria-pressed', 'true');
    await expect(page.locator('.product-tile')).toHaveCount(1);
    await expect(tile(page, code.coldBrew.sku)).toBeVisible();
    await page.locator('.cat-pill', { hasText: en('common.all') }).click();
    await expect(page.locator('.product-tile')).toHaveCount(4);

    await scanBar(page).fill('brew');
    await expect(page.locator('.product-tile')).toHaveCount(1);
    await scanBar(page).fill(code.coldBrew.barcode.slice(0, 8));
    await expect(page.locator('.product-tile')).toHaveCount(1);
    await expect(tile(page, code.coldBrew.sku)).toBeVisible();
    await scanBar(page).fill('nothing-like-this');
    await expect(page.locator('.grid-state')).toHaveText(en('pos.noItems'));
    await scanBar(page).fill('');
    await expect(page.locator('.product-tile')).toHaveCount(4);
  });

  test('scan an EAN-13 barcode', async () => {
    await scan(page, code.black.barcode);
    await expect(page.locator('.cart-item')).toHaveCount(1);
    await expect(line(page, code.black.sku)).toContainText(tee);
    await expect(line(page, code.black.sku).locator('.qty-value')).toHaveText('1');
    await expect(scanBar(page)).toHaveValue('');
    await expect(scanBar(page)).toBeFocused();
    await expect(tile(page, code.black.sku).locator('.tile-incart')).toHaveText('×1');

    // Scanning the same item again adds to its line rather than a new one.
    await scan(page, code.black.barcode);
    await expect(page.locator('.cart-item')).toHaveCount(1);
    await expect(line(page, code.black.sku).locator('.qty-value')).toHaveText('2');
    await expect(page.locator('.cart-count')).toHaveText(en('pos.itemsInSale', { count: 2 }));
  });

  test('scan a QR code (URL payload, matched exactly)', async () => {
    await scan(page, code.white.barcode);
    await expect(line(page, code.white.sku)).toContainText(tee);
    await expect(line(page, code.white.sku).locator('.qty-value')).toHaveText('1');
    await scan(page, code.white.barcode);
    await expect(line(page, code.white.sku).locator('.qty-value')).toHaveText('2');

    // Barcodes are matched verbatim — a mangled read is not "close enough".
    const mangled = code.white.barcode.toUpperCase();
    await scan(page, mangled);
    await expect(notice(page)).toHaveText(en('errors.POS.ITEM_NOT_FOUND', { code: mangled }));
    await expect(scanBar(page)).toHaveValue(mangled); // kept so the cashier can see what was read
    await scanBar(page).fill('');
  });

  test('typed SKU (any case), unknown, retired and out-of-stock codes', async () => {
    await scan(page, code.coldBrew.sku.toLowerCase());
    await expect(line(page, code.coldBrew.sku)).toContainText(coldBrew);
    await expect(page.locator('.cart-item')).toHaveCount(3);

    await scan(page, 'NOPE-123');
    await expect(notice(page)).toHaveText(en('errors.POS.ITEM_NOT_FOUND', { code: 'NOPE-123' }));
    await scanBar(page).fill('');

    await scan(page, code.retired.barcode);
    await expect(notice(page)).toHaveText(en('errors.POS.ITEM_NOT_FOUND', { code: code.retired.barcode }));
    await scanBar(page).fill('');

    await scan(page, code.red.sku);
    await expect(notice(page)).toHaveText(en('pos.notEnoughStock', { sku: code.red.sku, onHand: 0 }));
    await scanBar(page).fill('');
    await expect(page.locator('.cart-item')).toHaveCount(3);
  });

  test('quantity controls stop at the stock on hand; − at one removes the line', async () => {
    const white = line(page, code.white.sku);
    await white.getByRole('button', { name: en('pos.increase') }).click();
    await expect(white.locator('.qty-value')).toHaveText('3');
    await white.getByRole('button', { name: en('pos.increase') }).click();
    await expect(notice(page)).toHaveText(en('pos.notEnoughStock', { sku: code.white.sku, onHand: 3 }));
    await expect(white.locator('.qty-value')).toHaveText('3');
    // The tile and the scanner hit the same cap.
    await tile(page, code.white.sku).click();
    await expect(white.locator('.qty-value')).toHaveText('3');
    await scan(page, code.white.barcode);
    await expect(notice(page)).toHaveText(en('pos.notEnoughStock', { sku: code.white.sku, onHand: 3 }));
    await scanBar(page).fill('');

    await white.getByRole('button', { name: en('pos.decrease') }).click();
    await white.getByRole('button', { name: en('pos.decrease') }).click();
    await expect(white.locator('.qty-value')).toHaveText('1');
    await white.getByRole('button', { name: en('common.remove') }).click();
    await expect(white).toHaveCount(0);
    await expect(tile(page, code.white.sku).locator('.tile-incart')).toHaveCount(0);
  });

  test('tax-exclusive totals, and the cart survives leaving the POS', async () => {
    // 2 × 20.00 + 4.50 = 44.50; 10% tax per line = 4.00 + 0.45 = 4.45; total 48.95.
    const totals = page.locator('.cart-totals');
    await expect(totals.locator('.total-row').nth(0)).toContainText('44.50');
    await expect(totals.locator('.total-row').nth(1)).toContainText(en('pos.tax', { pct: '10%' }));
    await expect(totals.locator('.total-row').nth(1)).toContainText('4.45');
    await expect(totals.locator('.grand')).toContainText('48.95');
    await expect(payButton(page)).toContainText('48.95');

    await page.getByRole('link', { name: en('nav.sales') }).click();
    await page.getByRole('link', { name: en('nav.pos') }).click();
    await expect(page.locator('.cart-item')).toHaveCount(2);
    await expect(page.locator('.cart-totals .grand')).toContainText('48.95');
  });

  test('payment dialog: F4 / Escape / Cancel, quick cash, Exact, partial cash', async () => {
    await page.keyboard.press('F4');
    await expect(payment(page)).toBeVisible();
    await expect(payment(page)).toContainText('48.95');
    await page.keyboard.press('Escape');
    await expect(payment(page)).toHaveCount(0);
    await expect(scanBar(page)).toBeFocused();

    await payButton(page).click();
    await payment(page).getByRole('button', { name: en('common.cancel') }).click();
    await expect(payment(page)).toHaveCount(0);

    await page.keyboard.press('F4');
    const dialog = payment(page);
    await expect(dialog.getByRole('radio', { name: en('sales.payment.cash') })).toHaveAttribute('aria-checked', 'true');
    // Quick cash rounds the 48.95 due up to the next 10 / 50 / 100.
    await expect(dialog.locator('.quick-amt')).toHaveText([/50\.00/, /100\.00/, en('pos.exact')]);
    await dialog.getByRole('button', { name: en('pos.exact') }).click();
    await expect(dialog.locator('.cash-input')).toHaveValue('48.95');
    await expect(dialog.locator('.change-value')).toContainText('0.00');
    await expect(dialog.locator('.modal-complete')).toBeEnabled();

    // Less than due: completion waits for another tender, and the dialog says how much is left.
    await dialog.locator('.cash-input').fill('30');
    await expect(dialog.locator('.modal-complete')).toBeDisabled();
    await expect(dialog.locator('.split-hint')).toContainText('18.95');
    await expect(dialog.locator('.modal-split')).toContainText('30.00');

    await dialog.locator('.quick-amt').first().click();
    await expect(dialog.locator('.cash-input')).toHaveValue('50');
    await expect(dialog.locator('.change-value')).toContainText('1.05');
    await expect(dialog.locator('.modal-split')).toHaveCount(0);
  });

  test('cash sale: change, success screen, English receipt, print', async () => {
    await payment(page).getByRole('button', { name: en('pos.completeSale') }).click();

    await expect(success(page)).toContainText(en('pos.success'));
    await expect(success(page).locator('.success-order')).toHaveText(en('pos.orderNumber', { id: 1 }));
    await expect(success(page)).toContainText('48.95');
    await expect(success(page).locator('.success-change')).toContainText('1.05');
    await expect(receipt(page)).toHaveAttribute('lang', 'en');
    await expectTexts(receipt(page), [
      `POS Cycle ${run}`, mainStore, 'Receipt', '#1', 'Cashier', 'Sam Cashier',
      tee, `${code.black.sku} · 2 x $20.00`, '40.00', coldBrew, `${code.coldBrew.sku} · 1 x $4.50`,
      'Subtotal', '44.50', 'Tax', '4.45', 'TOTAL', '48.95',
      'Cash', 'Tendered', '50.00', 'Change', '1.05', 'Items: 3', 'Thank you',
    ]);

    // Print renders the receipt into its own iframe and calls print() there — capture it.
    await page.evaluate(() => {
      const append = Node.prototype.appendChild;
      Node.prototype.appendChild = function <T extends Node>(this: Node, child: T): T {
        const result = append.call(this, child) as T;
        if (child instanceof HTMLIFrameElement && child.contentWindow) {
          const frame = child;
          child.contentWindow.print = () => {
            (window as unknown as { printed: string }).printed = frame.contentDocument!.body.innerText;
          };
        }
        return result;
      };
    });
    await page.getByRole('button', { name: en('pos.printReceipt') }).click();
    const printed = await page.waitForFunction(() => (window as unknown as { printed?: string }).printed);
    expect(await printed.jsonValue()).toContain('TOTAL');
    expect(await printed.jsonValue()).toContain(tee);

    await page.getByRole('button', { name: en('pos.newTransaction') }).click();
    await expect(payment(page)).toHaveCount(0);
    await expect(page.locator('.cart-item')).toHaveCount(0);
    await expect(scanBar(page)).toBeFocused();
    await expect(tile(page, code.black.sku).locator('.tile-stock')).toHaveText('8');
    await expect(tile(page, code.coldBrew.sku).locator('.tile-stock')).toHaveText('19');
  });

  test('card sale with a terminal reference', async () => {
    await scan(page, code.coldBrew.barcode);
    await expect(line(page, code.coldBrew.sku)).toBeVisible();
    await page.keyboard.press('F4');
    const dialog = payment(page);
    await dialog.getByRole('radio', { name: en('sales.payment.card') }).click();
    await expect(dialog.getByLabel(en('pos.split.amount'), { exact: true })).toHaveAttribute('placeholder', '4.95');
    await dialog.getByLabel(en('pos.reference')).fill('TXN-4455');
    await dialog.getByRole('button', { name: en('pos.completeSale') }).click();

    await expect(success(page).locator('.success-order')).toHaveText(en('pos.orderNumber', { id: 2 }));
    await expect(success(page).locator('.success-change')).toHaveCount(0);
    await expectTexts(receipt(page), ['#2', 'Card (TXN-4455)', '4.95']);
    await expect(receipt(page)).not.toContainText('Change');
    await page.getByRole('button', { name: en('pos.newTransaction') }).click();
  });

  test('split tender: cash + wallet + card, removing a payment on the way', async () => {
    await scan(page, code.black.barcode);
    await scan(page, code.white.barcode);
    // 20 + 20 = 40.00 + 4.00 tax = 44.00
    await expect(page.locator('.cart-totals .grand')).toContainText('44.00');
    await page.keyboard.press('F4');
    const dialog = payment(page);

    await dialog.locator('.cash-input').fill('10');
    await dialog.locator('.modal-split').click();
    await expect(dialog.locator('.applied-payment')).toHaveCount(1);
    await expect(dialog.locator('.remaining-due')).toContainText('34.00');

    await dialog.getByRole('radio', { name: en('sales.payment.wallet') }).click();
    await dialog.getByLabel(en('pos.split.amount'), { exact: true }).fill('20');
    await dialog.locator('.modal-split').click();
    await expect(dialog.locator('.applied-payment')).toHaveCount(2);
    await expect(dialog.locator('.remaining-due')).toContainText('14.00');

    // Changed mind: take the wallet payment off and redo it for more.
    await dialog.locator('.applied-payment', { hasText: en('sales.payment.wallet') }).locator('.applied-remove').click();
    await expect(dialog.locator('.applied-payment')).toHaveCount(1);
    await expect(dialog.locator('.remaining-due')).toContainText('34.00');
    await dialog.getByRole('radio', { name: en('sales.payment.wallet') }).click();
    await dialog.getByLabel(en('pos.split.amount'), { exact: true }).fill('24');
    await dialog.locator('.modal-split').click();
    await expect(dialog.locator('.remaining-due')).toContainText('10.00');

    // The last tender pays whatever is left when no amount is typed.
    await dialog.getByRole('radio', { name: en('sales.payment.card') }).click();
    await dialog.getByLabel(en('pos.reference')).fill('AUTH-9');
    await expect(dialog.locator('.modal-split')).toHaveCount(0);
    await dialog.getByRole('button', { name: en('pos.completeSale') }).click();

    await expect(success(page).locator('.success-order')).toHaveText(en('pos.orderNumber', { id: 3 }));
    await expectTexts(receipt(page), ['#3', 'TOTAL', '44.00', 'Cash', '10.00', 'Wallet', '24.00', 'Card (AUTH-9)']);
    await page.getByRole('button', { name: en('pos.newTransaction') }).click();
    await expect(tile(page, code.white.sku).locator('.tile-stock')).toHaveText('2');
    await expect(tile(page, code.black.sku).locator('.tile-stock')).toHaveText('7');
  });

  test('a burst of back-to-back scans all land; Clear sale sells nothing', async () => {
    // A scanner doesn't wait for the previous lookup before sending the next code.
    await scan(page, code.black.barcode);
    await scan(page, code.coldBrew.barcode);
    await scan(page, code.black.barcode);
    await expect(page.locator('.cart-item')).toHaveCount(2);
    await expect(line(page, code.black.sku).locator('.qty-value')).toHaveText('2');
    await expect(line(page, code.coldBrew.sku).locator('.qty-value')).toHaveText('1');
    await expect(scanBar(page)).toHaveValue('');
    await page.getByRole('button', { name: en('pos.void') }).click();
    await expect(page.locator('.cart-item')).toHaveCount(0);
    await expect(page.locator('.cart-empty')).toBeVisible();
    await expect(scanBar(page)).toBeFocused();
    await expect(tile(page, code.black.sku).locator('.tile-stock')).toHaveText('7');
  });

  test('scans that arrive within one rendered frame all land (slow till)', async () => {
    // With event coalescing Angular renders once per frame. On a slow till (and on CI) a whole
    // code + Enter, and the next one, can arrive before the next frame. Replay that exactly: every
    // keystroke and Enter of three codes dispatched in ONE task, so no frame runs in between.
    await scanBar(page).focus();
    await page.evaluate(codes => {
      const input = document.querySelector<HTMLInputElement>('.barcode-input')!;
      for (const value of codes) {
        for (const ch of value) {
          input.value += ch;
          input.dispatchEvent(new Event('input', { bubbles: true }));
        }
        input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
      }
    }, [code.black.barcode, code.coldBrew.barcode, code.black.barcode]);
    await expect(page.locator('.cart-item')).toHaveCount(2);
    await expect(line(page, code.black.sku).locator('.qty-value')).toHaveText('2');
    await expect(line(page, code.coldBrew.sku).locator('.qty-value')).toHaveText('1');
    await expect(scanBar(page)).toHaveValue('');
    await page.getByRole('button', { name: en('pos.void') }).click();
    await expect(page.locator('.cart-item')).toHaveCount(0);
  });

  test('switching store: cart resets, stock is per store, the choice is remembered', async () => {
    await scan(page, code.black.barcode);
    await expect(page.locator('.cart-item')).toHaveCount(1);

    await page.locator('.store-select').selectOption({ label: uptown });
    await expect(page.locator('.cart-item')).toHaveCount(0);
    await expect(tile(page, code.black.sku).locator('.tile-stock')).toHaveText('5');
    await expect(tile(page, code.coldBrew.sku)).toBeDisabled(); // not stocked at Uptown
    await scan(page, code.coldBrew.barcode);
    await expect(notice(page)).toHaveText(en('pos.notEnoughStock', { sku: code.coldBrew.sku, onHand: 0 }));
    await scanBar(page).fill('');

    await page.reload();
    await expect(page.locator('.store-select option:checked')).toHaveText(uptown);
    await page.locator('.store-select').selectOption({ label: mainStore });
    await expect(tile(page, code.black.sku).locator('.tile-stock')).toHaveText('7');
  });

  test('another till sells the last units first: checkout reports it and the sale can be fixed', async () => {
    await scan(page, code.white.barcode);
    await scan(page, code.white.barcode);
    await expect(line(page, code.white.sku).locator('.qty-value')).toHaveText('2');

    // Meanwhile one TEE-WHT is sold at another till.
    const api = await apiContext(session.token);
    const stores = (await (await api.get('store')).json()).data.items as { id: string; name: string }[];
    const storeId = stores.find(s => s.name === mainStore)!.id;
    const white = (await (await api.get('pos/items/scan', { params: { storeId, code: code.white.sku } })).json()).data;
    const other = await api.post('pos/checkout', {
      data: {
        id: crypto.randomUUID(), storeId,
        lines: [{ variantId: white.variantId, quantity: 1 }],
        payments: [{ method: 'cash', amount: 22, tenderedAmount: 22 }],
      },
    });
    expect(other.ok(), await other.text()).toBe(true);
    await api.dispose();

    await page.keyboard.press('F4');
    await payment(page).getByRole('button', { name: en('pos.exact') }).click();
    await payment(page).getByRole('button', { name: en('pos.completeSale') }).click();
    await expect(payment(page).getByRole('alert'))
      .toHaveText(en('errors.SALE.INSUFFICIENT_STOCK', { sku: code.white.sku, available: 1, requested: 2 }));

    // Nothing was sold; drop one unit and the sale goes through.
    await payment(page).getByRole('button', { name: en('common.cancel') }).click();
    await line(page, code.white.sku).getByRole('button', { name: en('pos.decrease') }).click();
    await page.keyboard.press('F4');
    await payment(page).getByRole('button', { name: en('pos.exact') }).click();
    await payment(page).getByRole('button', { name: en('pos.completeSale') }).click();
    await expect(success(page).locator('.success-order')).toHaveText(en('pos.orderNumber', { id: 5 }));
    await page.getByRole('button', { name: en('pos.newTransaction') }).click();
    await expect(tile(page, code.white.sku)).toBeDisabled();
    await expect(tile(page, code.white.sku).locator('.tile-stock')).toHaveText('0');
  });

  test('sales history lists every sale; voiding returns the stock', async () => {
    await page.getByRole('link', { name: en('nav.sales') }).click();
    await expect(page.getByRole('heading', { name: en('sales.history.title') })).toBeVisible();
    await expect(rows(page)).toHaveCount(5);
    await expect(rows(page).first()).toContainText('#5');
    const split = rows(page).filter({ hasText: '#3' });
    await expectTexts(split, ['44.00', en('sales.payment.cash'), en('sales.payment.wallet'), en('sales.payment.card')]);

    const search = page.getByPlaceholder(en('sales.history.searchPlaceholder'));
    await search.fill('#2');
    await expect(rows(page)).toHaveCount(1);
    await search.fill(coldBrew);
    await expect(rows(page)).toHaveCount(2);
    await search.fill(code.white.sku);
    await expect(rows(page)).toHaveCount(3);
    await search.fill('');
    await expect(rows(page)).toHaveCount(5);

    // Void the first sale (2 × TEE-BLK + 1 × Cold Brew).
    const first = rows(page).filter({ hasText: '#1' });
    await first.click();
    await expect(modal(page)).toContainText(tee);
    await page.getByRole('button', { name: en('sales.void.action') }).click();
    await page.getByRole('button', { name: en('sales.void.confirm') }).click();
    await expect(modal(page).getByRole('alert')).toHaveText(en('sales.void.reasonRequired'));
    await page.getByLabel(en('sales.void.reason')).fill('Rang up the wrong customer');
    await page.getByRole('button', { name: en('sales.void.confirm') }).click();
    await expect(modal(page).locator('.void-banner')).toContainText(en('sales.void.voidedBanner'));
    await expect(modal(page).locator('.receipt-print')).toContainText('*** VOIDED ***');
    await expect(page.getByRole('button', { name: en('sales.void.action') })).toHaveCount(0);
    await page.locator('.modal-close').click();
    await expect(first.locator('.badge')).toHaveText(en('sales.status.Voided'));

    // Main Street: TEE-BLK 10 − 2 − 1 + 2 = 9; Cold Brew 20 − 1 − 1 + 1 = 19; Uptown untouched.
    await page.getByRole('link', { name: en('nav.pos') }).click();
    await expect(tile(page, code.black.sku).locator('.tile-stock')).toHaveText('9');
    await expect(tile(page, code.coldBrew.sku).locator('.tile-stock')).toHaveText('19');
    await page.getByRole('link', { name: en('nav.inventory') }).click();
    await expect(cell(rows(page).filter({ hasText: code.black.sku }).filter({ hasText: mainStore }), 3)).toHaveText('9');
    await expect(cell(rows(page).filter({ hasText: code.black.sku }).filter({ hasText: uptown }), 3)).toHaveText('5');
    await expect(cell(rows(page).filter({ hasText: code.white.sku }).filter({ hasText: mainStore }), 3)).toHaveText('0');
  });

  test('narrow screen: the sale is a drawer behind the sale bar', async () => {
    await page.getByRole('link', { name: en('nav.pos') }).click();
    await page.setViewportSize({ width: 390, height: 844 });
    try {
      await expect(scanBar(page)).toBeVisible();
      await scan(page, code.black.barcode);
      const bar = page.locator('.sale-bar');
      await expect(bar).toBeVisible();
      await expect(bar).toContainText(en('pos.itemsInSale', { count: 1 }));
      await expect(bar).toContainText('22.00');

      await bar.getByRole('button', { name: en('pos.viewSale') }).click();
      await expect(page.locator('.cart-panel')).toHaveClass(/\bopen\b/);
      await expect(line(page, code.black.sku)).toBeVisible();
      await page.keyboard.press('Escape');
      await expect(page.locator('.cart-panel')).not.toHaveClass(/\bopen\b/);

      await bar.getByRole('button', { name: en('pos.payment') }).click();
      await expect(payment(page)).toContainText('22.00');
      await page.keyboard.press('Escape');
      await bar.getByRole('button', { name: en('pos.viewSale') }).click();
      await page.getByRole('button', { name: en('pos.void') }).click();
      await expect(page.locator('.cart-item')).toHaveCount(0);
    } finally {
      await page.setViewportSize({ width: 1440, height: 900 });
    }
  });

  // ---------------------------------------------------------------- offline mode

  test('offline: the till keeps selling from its own copy of the catalog', async () => {
    await expect(tile(page, code.black.sku).locator('.tile-stock')).toHaveText('9');
    await page.context().setOffline(true);

    await expect(page.locator('.net-badge')).toHaveText(en('pos.offline.badge'));
    await expect(page.locator('.offline-banner')).toHaveText(en('pos.offline.banner'));
    // Grid, search and scans now run on the device.
    await expect(tile(page, code.black.sku).locator('.tile-stock')).toHaveText('9');
    await scanBar(page).fill('brew');
    await expect(page.locator('.product-tile')).toHaveCount(1);
    await scanBar(page).fill('');
    await scan(page, 'NOPE-404');
    await expect(notice(page)).toHaveText(en('errors.POS.ITEM_NOT_FOUND', { code: 'NOPE-404' }));
    await scanBar(page).fill('');

    // 20.00 + 4.50 = 24.50 + 2.45 tax = 26.95; cash 30 → change 3.05.
    await scan(page, code.black.barcode);
    await scan(page, code.coldBrew.sku.toLowerCase());
    await expect(page.locator('.cart-totals .grand')).toContainText('26.95');
    await page.keyboard.press('F4');
    await payment(page).locator('.cash-input').fill('30');
    await payment(page).getByRole('button', { name: en('pos.completeSale') }).click();

    await expect(success(page).locator('.success-title')).toHaveText(en('pos.offline.savedTitle'));
    await expect(success(page).locator('.success-order')).toHaveText(/^Offline ref [0-9A-F]{8}$/);
    await expect(success(page).locator('.success-offline')).toHaveText(en('pos.offline.savedHint'));
    await expect(success(page).locator('.success-change')).toContainText('3.05');
    const ref = (await success(page).locator('.success-order').innerText()).split(' ').pop()!;
    await expectTexts(receipt(page), ['Offline ref', ref, '*** OFFLINE SALE ***', 'TOTAL', '26.95', 'Tendered', '30.00', 'Change', '3.05']);
    await expect(receipt(page)).not.toContainText('Receipt #');
    await page.getByRole('button', { name: en('pos.newTransaction') }).click();

    // The stock estimate subtracts what's waiting on the device.
    await expect(tile(page, code.black.sku).locator('.tile-stock')).toHaveText('8');
    await expect(tile(page, code.coldBrew.sku).locator('.tile-stock')).toHaveText('18');
    await expect(page.locator('.queue-chip')).toHaveText(en('pos.offline.waiting', { count: 1 }));

    // A second offline sale, by card.
    await scan(page, code.black.barcode);
    await expect(line(page, code.black.sku)).toBeVisible();
    await page.keyboard.press('F4');
    await payment(page).getByRole('radio', { name: en('sales.payment.card') }).click();
    await payment(page).getByRole('button', { name: en('pos.completeSale') }).click();
    await expect(success(page).locator('.success-title')).toHaveText(en('pos.offline.savedTitle'));
    await page.getByRole('button', { name: en('pos.newTransaction') }).click();
    await expect(page.locator('.queue-chip')).toHaveText(en('pos.offline.waiting', { count: 2 }));

    // The device's queue: both waiting, oldest first; nothing to sync with until the network is back.
    await page.locator('.queue-chip').click();
    const queue = page.getByRole('dialog', { name: en('pos.offline.queueTitle') });
    await expect(queue.locator('tbody tr')).toHaveCount(2);
    await expect(queue.locator('tbody tr').first()).toContainText(ref);
    await expect(queue.locator('tbody tr').first()).toContainText('26.95');
    await expect(queue.locator('tbody tr').nth(1)).toContainText('22.00');
    await expect(queue.locator('.badge')).toHaveText([en('pos.offline.state.pending'), en('pos.offline.state.pending')]);
    await expect(queue.getByRole('button', { name: en('pos.offline.syncNow') })).toBeDisabled();
    await page.keyboard.press('Escape');
    await expect(queue).toHaveCount(0);
  });

  test('offline: reconnecting syncs the queue with real receipt numbers', async () => {
    await page.context().setOffline(false);
    await expect(page.locator('.net-badge')).toHaveCount(0);
    await expect(notice(page)).toHaveText(en('pos.offline.synced', { count: 2 }));
    await expect(page.locator('.queue-chip')).toHaveText(en('pos.offline.queueTitle'));
    // Server stock: TEE-BLK 9 − 2 = 7, Cold Brew 19 − 1 = 18.
    await expect(tile(page, code.black.sku).locator('.tile-stock')).toHaveText('7');
    await expect(tile(page, code.coldBrew.sku).locator('.tile-stock')).toHaveText('18');

    await page.locator('.queue-chip').click();
    const queue = page.getByRole('dialog', { name: en('pos.offline.queueTitle') });
    await expect(queue.getByText(en('pos.offline.queueEmpty'))).toBeVisible();
    await expect(queue.locator('.synced-list li')).toHaveCount(2);
    await expect(queue.locator('.synced-list li').nth(0)).toContainText(en('pos.offline.syncedAs', { number: 7 }));
    await expect(queue.locator('.synced-list li').nth(1)).toContainText(en('pos.offline.syncedAs', { number: 6 }));
    await page.keyboard.press('Escape');

    // Sales history has them, numbered in sale order after the online sales.
    await page.getByRole('link', { name: en('nav.sales') }).click();
    await expect(rows(page)).toHaveCount(7);
    await expect(rows(page).filter({ hasText: '#6' })).toContainText('26.95');
    await expect(rows(page).filter({ hasText: '#7' })).toContainText('22.00');
    await page.getByRole('link', { name: en('nav.pos') }).click();
  });

  test('offline: selling more than the server had left is recorded and flagged as a shortfall', async () => {
    await expect(tile(page, code.black.sku).locator('.tile-stock')).toHaveText('7');
    await page.context().setOffline(true);
    await expect(page.locator('.net-badge')).toBeVisible();

    // While this till is offline, stock is counted down to 1 elsewhere.
    const api = await apiContext(session.token);
    const stores = (await (await api.get('store')).json()).data.items as { id: string; name: string }[];
    const storeId = stores.find(s => s.name === mainStore)!.id;
    const black = (await (await api.get('pos/items/scan', { params: { storeId, code: code.black.sku } })).json()).data;
    const adjust = await api.post('inventory/adjust', { data: { variantId: black.variantId, storeId, quantityChange: -6, reason: 'Recount' } });
    expect(adjust.ok(), await adjust.text()).toBe(true);
    await api.dispose();

    // The till still believes 7 are there and sells 3.
    for (let i = 0; i < 3; i++) await scan(page, code.black.barcode);
    await expect(line(page, code.black.sku).locator('.qty-value')).toHaveText('3');
    await page.keyboard.press('F4');
    await payment(page).getByRole('button', { name: en('pos.exact') }).click();
    await payment(page).getByRole('button', { name: en('pos.completeSale') }).click();
    await expect(success(page).locator('.success-title')).toHaveText(en('pos.offline.savedTitle'));
    await page.getByRole('button', { name: en('pos.newTransaction') }).click();

    // Offline sales are never refused for stock: the server records it and reports the shortfall.
    await page.context().setOffline(false);
    await expect(notice(page)).toHaveText(en('pos.offline.syncedShortfall', { count: 1, skus: code.black.sku }));
    await expect(tile(page, code.black.sku).locator('.tile-stock')).toHaveText('-2');
    await page.locator('.queue-chip').click();
    await expect(page.locator('.synced-list li').first()).toContainText(en('pos.offline.shortfall', { skus: code.black.sku }));
    await page.keyboard.press('Escape');
  });

  test('connection lost mid-checkout: the sale is kept on the device and never sold twice', async () => {
    // The server records the sale but the answer never reaches the till.
    await page.route('**/api/pos/checkout', async route => {
      await route.fetch();
      await route.abort('connectionreset');
    });
    await scan(page, code.coldBrew.barcode);
    await expect(line(page, code.coldBrew.sku)).toBeVisible();
    await page.keyboard.press('F4');
    await payment(page).getByRole('button', { name: en('pos.exact') }).click();
    await payment(page).getByRole('button', { name: en('pos.completeSale') }).click();
    await expect(success(page).locator('.success-title')).toHaveText(en('pos.offline.savedTitle'));
    await page.unroute('**/api/pos/checkout');
    await page.getByRole('button', { name: en('pos.newTransaction') }).click();

    // The till treats the API as unreachable until a probe gets through, then syncs: the server
    // already has that sale (same id), so it answers "duplicate" and the queue just empties.
    await expect(notice(page)).toHaveText(en('pos.offline.synced', { count: 1 }), { timeout: 30_000 });
    await expect(page.locator('.net-badge')).toHaveCount(0);
    await expect(tile(page, code.coldBrew.sku).locator('.tile-stock')).toHaveText('17'); // 18 − 1, once

    await page.getByRole('link', { name: en('nav.sales') }).click();
    await expect(rows(page)).toHaveCount(9);
    await expect(rows(page).first()).toContainText('#9');
    await page.getByRole('link', { name: en('nav.pos') }).click();
  });

  test('a sale the server refuses stays on the device, explained, and can be sent again', async () => {
    // A sale for an item that no longer exists (as if it was deleted while the till was offline).
    const user = await page.evaluate(() => JSON.parse(localStorage.getItem('pms_user')!));
    const storeId = await page.evaluate(() => localStorage.getItem('pms_pos_store'));
    const bad = {
      id: crypto.randomUUID(), tenantId: user.tenantId, storeId, store: mainStore,
      cashierUserId: user.id, cashier: user.username, transactionDateTime: new Date().toISOString(), taxRateId: null,
      lines: [{ variantId: crypto.randomUUID(), name: 'Ghost item', sku: 'GHOST-1', quantity: 1, unitPrice: 5, taxRatePercent: 0 }],
      payments: [{ method: 'cash', amount: 5, tenderedAmount: 5 }],
      state: 'pending',
    };
    await page.evaluate(sale => new Promise<void>((resolve, reject) => {
      const open = indexedDB.open('pms-offline');
      open.onsuccess = () => {
        const tx = open.result.transaction('sales', 'readwrite');
        tx.objectStore('sales').put(sale);
        tx.oncomplete = () => { open.result.close(); resolve(); };
        tx.onerror = () => reject(tx.error);
      };
      open.onerror = () => reject(open.error);
    }), bad);

    await page.reload();
    const chip = page.locator('.queue-chip');
    await expect(chip).toHaveText(en('pos.offline.needsAttention', { count: 1 }));
    await expect(chip).toHaveClass(/\battention\b/);
    await chip.click();
    const queue = page.getByRole('dialog', { name: en('pos.offline.queueTitle') });
    const row = queue.locator('tbody tr');
    await expect(row).toHaveCount(1);
    await expect(row.locator('.badge')).toHaveText(en('pos.offline.state.rejected'));
    await expect(row.getByRole('alert')).toHaveText(en('errors.SALE.UNKNOWN_ITEM'));

    // Sending it again gets the same answer — it is kept, not dropped.
    await Promise.all([
      page.waitForResponse('**/api/pos/sync'),
      row.getByRole('button', { name: en('pos.offline.retry') }).click(),
    ]);
    await expect(row.locator('.badge')).toHaveText(en('pos.offline.state.rejected'));
    await expect(row).toHaveCount(1);
    await page.keyboard.press('Escape');
  });

  // ---------------------------------------------------------------- returns

  test('return a whole sale by receipt number at another store; damaged goods stay out of stock', async () => {
    // Sale #3: TEE-BLK + TEE-WHT at Main Street, 22.00 each with tax, paid cash 10 + wallet 24 + card 10.
    const onHand = (sku: string, store: string) =>
      cell(rows(page).filter({ hasText: sku }).filter({ hasText: store }), 3);
    await page.getByRole('link', { name: en('nav.inventory') }).click();
    await expect(onHand(code.white.sku, mainStore)).not.toHaveText('');
    const whiteAtMain = await onHand(code.white.sku, mainStore).innerText();
    const blackAtUptown = Number(await onHand(code.black.sku, uptown).innerText());

    await page.getByRole('link', { name: en('nav.returns') }).click();
    await expect(page.getByText(en('returns.empty'))).toBeVisible();
    await page.getByRole('button', { name: en('returns.new') }).click();
    const wizard = page.locator('.return-wizard');
    await wizard.getByLabel(en('pos.store')).selectOption({ label: mainStore });
    await wizard.getByLabel(en('returns.wizard.receiptNumber')).fill('#3');
    await wizard.getByRole('button', { name: en('returns.wizard.find') }).click();

    await expect(wizard.locator('.return-lines tbody tr')).toHaveCount(2);
    await wizard.getByRole('button', { name: en('returns.wizard.returnAll') }).click();
    const white = wizard.locator('.return-lines tbody tr').filter({ hasText: code.white.sku });
    await white.getByLabel(en('returns.condition')).selectOption('damaged');
    await expect(white.getByRole('checkbox')).not.toBeChecked();
    await expect(wizard.locator('.wizard-total')).toContainText('44.00');
    await wizard.getByRole('button', { name: en('returns.wizard.continue') }).click();

    // Refund defaults to the largest tender (wallet); the items come back at Uptown.
    await expect(wizard.getByRole('radio', { name: en('sales.payment.wallet') })).toHaveAttribute('aria-checked', 'true');
    await wizard.getByLabel(en('returns.wizard.reason')).selectOption('defective');
    await wizard.getByLabel(en('returns.wizard.returnStore')).selectOption({ label: uptown });
    await wizard.getByRole('button', { name: en('returns.wizard.confirm') }).click();

    await expect(wizard.locator('.return-done')).toContainText(en('returns.wizard.doneTitle', { number: '1' }));
    await expect(wizard.locator('.done-amount')).toContainText('44.00');
    await expectTexts(wizard.locator('.receipt-print'), [
      '*** RETURN ***', 'R-1', 'Original receipt', '#3', 'Sold at', mainStore, uptown, 'Defective', 'not restocked', 'REFUND', '44.00', 'Wallet',
    ]);
    await wizard.getByRole('button', { name: en('returns.wizard.done') }).click();

    await expect(rows(page)).toHaveCount(1);
    await expectTexts(rows(page).first(), ['R-1', '#3', uptown, '44.00', en('returns.reasons.defective'), en('sales.payment.wallet')]);
    await expect(page.locator('.ret-summary')).toContainText('44.00');

    // Everything is back, so the sale takes no further return.
    await page.getByRole('button', { name: en('returns.new') }).click();
    await wizard.getByLabel(en('pos.store')).selectOption({ label: mainStore });
    await wizard.getByLabel(en('returns.wizard.receiptNumber')).fill('3');
    await wizard.getByRole('button', { name: en('returns.wizard.find') }).click();
    await expect(wizard.getByRole('alert')).toHaveText(en('returns.wizard.notReturnable'));
    await wizard.getByRole('button', { name: en('common.close') }).click();
    await expect(wizard).toHaveCount(0);

    await page.getByRole('link', { name: en('nav.sales') }).click();
    await expect(rows(page).filter({ hasText: '#3' }).locator('.badge')).toHaveText(en('sales.status.Returned'));

    // TEE-BLK went back into Uptown's stock; the damaged TEE-WHT didn't go back anywhere.
    await page.getByRole('link', { name: en('nav.inventory') }).click();
    await expect(onHand(code.black.sku, uptown)).toHaveText(String(blackAtUptown + 1));
    await expect(onHand(code.white.sku, mainStore)).toHaveText(whiteAtMain);
  });

  // ---------------------------------------------------------------- customers and loyalty

  test('a customer earns points on an online sale and on an offline one once it syncs', async () => {
    const customer = 'Lina Haddad';
    const api = await apiContext(session.token);
    const ok = async (r: Promise<import('@playwright/test').APIResponse>) => {
      const res = await r;
      expect(res.ok(), await res.text()).toBeTruthy();
      return (await res.json()).data;
    };
    // 1 point per 10.00 paid; plenty of Cold Brew at Main Street.
    await ok(api.put('loyalty/settings', { data: { isEnabled: true, amountPerPoint: 10, silverThreshold: 500, goldThreshold: 2000, platinumThreshold: 5000 } }));
    const { id: customerId } = await ok(api.post('customers', { data: { name: customer, phone: '+20 100 555 0199' } }));
    const stores = (await ok(api.get('store'))).items as { id: string; name: string }[];
    const storeId = stores.find(s => s.name === mainStore)!.id;
    const brew = await ok(api.get('pos/items/scan', { params: { storeId, code: code.coldBrew.sku } }));
    await ok(api.post('inventory/adjust', { data: { variantId: brew.variantId, storeId, quantityChange: 20, reason: 'e2e loyalty' } }));

    await page.getByRole('link', { name: en('nav.pos') }).click();
    await expect(page.locator('.net-badge')).toHaveCount(0);

    // Online: find the customer by phone digits, ring up 3 × Cold Brew = 14.85 → 1 point.
    await page.locator('.customer-add').click();
    const picker = page.getByRole('dialog', { name: en('pos.customer.pickTitle') });
    await picker.getByRole('searchbox').fill('5550199');
    await picker.locator('.result', { hasText: customer }).click();
    await expect(picker).toHaveCount(0);
    await expect(page.getByTestId('sale-customer')).toContainText(customer);
    for (let i = 0; i < 3; i++) await scan(page, code.coldBrew.sku);
    await expect(page.locator('.cart-totals .grand')).toContainText('14.85');
    await page.keyboard.press('F4');
    await payment(page).getByRole('button', { name: en('pos.exact') }).click();
    await payment(page).getByRole('button', { name: en('pos.completeSale') }).click();
    await expect(success(page).locator('.success-points')).toContainText('1');
    await expectTexts(receipt(page), ['Customer', customer, 'Points earned', 'Points balance']);
    await page.getByRole('button', { name: en('pos.newTransaction') }).click();
    await expect(page.locator('.customer-add')).toBeVisible();   // the next sale starts without a customer

    // Offline: the picker finds her on this till's recent customers; adding new ones waits for a connection.
    await page.context().setOffline(true);
    await expect(page.locator('.net-badge')).toBeVisible();
    await page.locator('.customer-add').click();
    await expect(picker.getByText(en('pos.customer.offlineHint'))).toBeVisible();
    await expect(picker.getByRole('button', { name: en('pos.customer.addNew') })).toBeDisabled();
    await picker.getByRole('searchbox').fill('lina');
    await picker.locator('.result', { hasText: customer }).click();
    // 5 × Cold Brew = 24.75 → 2 points, worked out by the server at sync.
    for (let i = 0; i < 5; i++) await scan(page, code.coldBrew.sku);
    await expect(page.locator('.cart-totals .grand')).toContainText('24.75');
    await page.keyboard.press('F4');
    await payment(page).getByRole('button', { name: en('pos.exact') }).click();
    await payment(page).getByRole('button', { name: en('pos.completeSale') }).click();
    await expect(success(page).locator('.success-title')).toHaveText(en('pos.offline.savedTitle'));
    await expectTexts(receipt(page), ['Customer', customer]);
    await expect(receipt(page)).not.toContainText('Points earned');
    await page.getByRole('button', { name: en('pos.newTransaction') }).click();

    await page.context().setOffline(false);
    await expect(notice(page)).toHaveText(en('pos.offline.synced', { count: 1 }), { timeout: 30_000 });

    // 1 + 2 = 3 points, one ledger line per sale.
    await page.getByRole('link', { name: en('nav.customers') }).click();
    await page.getByRole('link', { name: new RegExp(customer) }).click();
    await expect(page).toHaveURL(new RegExp(`/customers/${customerId}$`));
    await expect(page.getByTestId('points-balance')).toHaveText('3');
    const ledger = page.locator('.card', { hasText: en('customers.detail.ledger') }).locator('tbody tr');
    await expect(ledger).toHaveCount(2);
    await expect(ledger.first()).toContainText('+2');
    const purchases = page.locator('.card', { hasText: en('customers.detail.purchases') }).locator('tbody tr');
    await expect(purchases).toHaveCount(2);
    await api.dispose();
  });

  test('Settings > Loyalty: 100 per point, then switched off — the till shows no points online or offline', async () => {
    const customer = 'Lina Haddad';   // 3 points from the test above
    const api = await apiContext(session.token);
    const stores = (await (await api.get('store')).json()).data.items as { id: string; name: string }[];
    const storeId = stores.find(s => s.name === mainStore)!.id;
    const brew = (await (await api.get('pos/items/scan', { params: { storeId, code: code.coldBrew.sku } })).json()).data;
    await api.post('inventory/adjust', { data: { variantId: brew.variantId, storeId, quantityChange: 30, reason: 'e2e loyalty' } });
    await api.dispose();

    const openLoyaltySettings = async () => {
      await page.getByRole('link', { name: en('nav.settings') }).click();
      await page.locator('.settings-nav-item', { hasText: en('settings.sections.loyalty') }).click();
      return page.locator('app-loyalty-settings');
    };
    const pickCustomer = async () => {
      await page.locator('.customer-add').click();
      const picker = page.getByRole('dialog', { name: en('pos.customer.pickTitle') });
      await picker.getByRole('searchbox').fill('Lina');
      const result = picker.locator('.result', { hasText: customer });
      await expect(result).toHaveCount(1);
      return { picker, result };
    };
    const sellColdBrew = async (count: number, total: string) => {
      for (let i = 0; i < count; i++) await scan(page, code.coldBrew.sku);
      await expect(page.locator('.cart-totals .grand')).toContainText(total);
      await page.keyboard.press('F4');
      await payment(page).getByRole('button', { name: en('pos.exact') }).click();
      await payment(page).getByRole('button', { name: en('pos.completeSale') }).click();
      await expect(success(page)).toBeVisible();
    };

    // 100.00 paid = 1 point.
    let loyalty = await openLoyaltySettings();
    await expect(loyalty.locator('input[name=isEnabled]')).toBeChecked();
    await loyalty.locator('#loy-amount').fill('100');
    await loyalty.getByRole('button', { name: en('common.save'), exact: true }).click();
    await expect(loyalty.getByRole('status')).toHaveText(en('settings.loyalty.saved'));

    // 21 × Cold Brew = 94.50 + 9.45 tax = 103.95 → 1 point; 3 + 1 = 4.
    await page.getByRole('link', { name: en('nav.pos') }).click();
    let { result } = await pickCustomer();
    await expect(result).toContainText(en('pos.customer.points', { points: 3 }));
    await result.click();
    await expect(page.getByTestId('sale-customer')).toContainText(en('pos.customer.points', { points: 3 }));
    await sellColdBrew(21, '103.95');
    await expect(success(page).locator('.success-points')).toContainText('1');
    await expectTexts(receipt(page), ['Customer', customer, 'Points earned', 'Points balance', '4']);
    await page.getByRole('button', { name: en('pos.newTransaction') }).click();

    // Switched off: the customer still goes on the sale, but no points or tier show anywhere.
    loyalty = await openLoyaltySettings();
    await loyalty.locator('input[name=isEnabled]').uncheck();
    await loyalty.getByRole('button', { name: en('common.save'), exact: true }).click();
    await expect(loyalty.getByRole('status')).toHaveText(en('settings.loyalty.saved'));

    await page.getByRole('link', { name: en('nav.pos') }).click();
    ({ result } = await pickCustomer());
    await expect(result.locator('.r-points')).toHaveCount(0);
    await expect(result.locator('.badge')).toHaveCount(0);
    await result.click();
    await expect(page.getByTestId('sale-customer')).toContainText(customer);
    await expect(page.getByTestId('sale-customer').locator('.customer-points')).toHaveCount(0);
    await sellColdBrew(21, '103.95');
    await expect(success(page).locator('.success-points')).toHaveCount(0);
    await expectTexts(receipt(page), ['Customer', customer]);
    await expect(receipt(page)).not.toContainText('Points');
    await page.getByRole('button', { name: en('pos.newTransaction') }).click();

    // Offline too: no points on the picker or the sale.
    await page.context().setOffline(true);
    await expect(page.locator('.net-badge')).toBeVisible();
    ({ result } = await pickCustomer());
    await expect(result.locator('.r-points')).toHaveCount(0);
    await result.click();
    await expect(page.getByTestId('sale-customer').locator('.customer-points')).toHaveCount(0);
    await page.getByTestId('sale-customer').getByRole('button', { name: en('pos.customer.remove') }).click();
    await page.context().setOffline(false);
    await expect(page.locator('.net-badge')).toHaveCount(0);

    // The balance stays as it was (4) — the customer page still has the history.
    await page.getByRole('link', { name: en('nav.customers') }).click();
    await page.getByRole('link', { name: new RegExp(customer) }).click();
    await expect(page.getByTestId('points-balance')).toHaveText('4');
  });
  test('a customer pays part of a sale with points; a return gives back their share', async () => {
    const customer = 'Omar Nasser';
    const api = await apiContext(session.token);
    const ok = async (r: Promise<import('@playwright/test').APIResponse>) => {
      const res = await r;
      expect(res.ok(), await res.text()).toBeTruthy();
      return (await res.json()).data;
    };
    const { id: customerId } = await ok(api.post('customers', { data: { name: customer, phone: '+20 100 555 0277' } }));
    await ok(api.post(`customers/${customerId}/loyalty/adjustments`, { data: { points: 300, note: 'e2e opening balance' } }));
    const stores = (await ok(api.get('store'))).items as { id: string; name: string }[];
    const storeId = stores.find(s => s.name === mainStore)!.id;
    const brew = await ok(api.get('pos/items/scan', { params: { storeId, code: code.coldBrew.sku } }));
    await ok(api.post('inventory/adjust', { data: { variantId: brew.variantId, storeId, quantityChange: 10, reason: 'e2e points' } }));

    // Settings → Loyalty: on, and points pay at 0.05 each, at least 20 at a time.
    await page.getByRole('link', { name: en('nav.settings') }).click();
    await page.locator('.settings-nav-item', { hasText: en('settings.sections.loyalty') }).click();
    const loyalty = page.locator('app-loyalty-settings');
    await loyalty.locator('input[name=isEnabled]').check();
    await loyalty.locator('#loy-amount').fill('10');
    await loyalty.locator('input[name=redemptionEnabled]').check();
    await loyalty.locator('#loy-point-value').fill('0.05');
    await loyalty.locator('#loy-min-redeem').fill('20');
    await expect(loyalty.locator('#loy-point-value + .hint')).toContainText('5.00');
    await loyalty.getByRole('button', { name: en('common.save'), exact: true }).click();
    await expect(loyalty.getByRole('status')).toHaveText(en('settings.loyalty.saved'));

    // No customer, no points tender.
    await page.getByRole('link', { name: en('nav.pos') }).click();
    for (let i = 0; i < 4; i++) await scan(page, code.coldBrew.sku);
    await expect(page.locator('.cart-totals .grand')).toContainText('19.80');
    await page.keyboard.press('F4');
    // F4 opens the dialog a tick later; wait for it, or the check below passes on no dialog and
    // Escape lands before it opens (leaving it open over the page).
    await expect(payment(page)).toBeVisible();
    await expect(payment(page).getByRole('radio', { name: en('sales.payment.points') })).toHaveCount(0);
    await page.keyboard.press('Escape');
    await expect(payment(page)).toBeHidden();

    await page.locator('.customer-add').click();
    const picker = page.getByRole('dialog', { name: en('pos.customer.pickTitle') });
    await picker.getByRole('searchbox').fill('5550277');
    await picker.locator('.result', { hasText: customer }).click();
    await page.keyboard.press('F4');
    await payment(page).getByRole('radio', { name: en('sales.payment.points') }).click();
    await expect(payment(page)).toContainText(en('pos.points.balance', { customer, points: '300' }));

    // Below the minimum: refused before it reaches the server.
    await payment(page).locator('#points-to-spend').fill('10');
    await expect(payment(page).getByRole('alert')).toHaveText(en('errors.LOYALTY.BELOW_MIN_REDEEM', { min: 20 }));
    // 200 points pay 10.00; the rest in cash.
    await payment(page).locator('#points-to-spend').fill('200');
    await expect(payment(page).getByTestId('points-worth')).toContainText('10.00');
    await payment(page).locator('.modal-split').click();
    await expect(payment(page).locator('.applied-payment')).toContainText(en('pos.points.count', { points: '200' }));
    await expect(payment(page).getByRole('radio', { name: en('sales.payment.points') })).toHaveCount(0);   // once per sale
    await payment(page).getByRole('button', { name: en('pos.exact') }).click();
    await payment(page).getByRole('button', { name: en('pos.completeSale') }).click();
    await expect(success(page)).toBeVisible();
    // 9.80 paid in money earns nothing at 10.00 a point; the tax is unchanged.
    await expect(success(page).locator('.success-points')).toHaveCount(0);
    await expectTexts(receipt(page), ['Points (200 pts)', '10.00', 'Cash', '9.80']);
    await page.getByRole('button', { name: en('pos.newTransaction') }).click();

    // Half back: half the points (100 = 5.00) go back to the customer, 4.90 in cash.
    const orders = (await ok(api.get('pos/orders', { params: { customerId } }))).items as { id: string }[];
    expect(orders).toHaveLength(1);
    const sale = await ok(api.get(`pos/orders/${orders[0].id}`));
    const returned = await ok(api.post('returns', { data: {
      orderId: sale.id, storeId, reason: 'wrongSize', refundMethod: 'cash',
      lines: [{ orderLineId: sale.lines[0].id, quantity: 2, condition: 'good', restock: true }],
    } }));
    expect([returned.refundTotal, returned.pointsRefunded, returned.pointsRefundValue]).toEqual([9.9, 100, 5]);

    await page.getByRole('link', { name: en('nav.customers') }).click();
    await page.getByRole('link', { name: new RegExp(customer) }).click();
    await expect(page.getByTestId('points-balance')).toHaveText('200');
    const ledger = page.locator('.card', { hasText: en('customers.detail.ledger') }).locator('tbody');
    await expectTexts(ledger, [en('customers.ledger.type.redeem'), '-200', en('customers.ledger.type.redeemReversal'), '+100']);
    await api.dispose();
  });
});

// ---------------------------------------------------------------- cashier shortcuts

/**
 * Enter completes the sale from the amount field, a typed line quantity, `N*code` scans and undoing
 * "Clear sale". A tenant of its own: one product (120.00, 30 in stock at the home store), no tax.
 */
test.describe.serial('POS shortcuts: Enter to pay, typed quantity, N*code, undo Clear sale', () => {
  let page: Page;
  let session: Session;
  let consoleProblems: string[];
  const mug = { name: 'Steel Mug', sku: `MUG-${run.toUpperCase()}` };
  const undoBar = () => page.locator('.pos-undo');
  const qtyBox = () => line(page, mug.sku).getByRole('spinbutton', { name: en('pos.qtyFor', { name: mug.name }) });

  test.beforeAll(async ({ browser }) => {
    session = await registerTenant({ lang: 'en', organizationName: `POS Shortcuts ${run}` });
    await seedCatalog(session, { category: 'Kitchen', product: mug.name, sku: mug.sku });
    page = await browser.newPage({ viewport: { width: 1440, height: 900 }, ignoreHTTPSErrors: true });
    consoleProblems = watchConsole(page);
    await signInWithStorage(page, session);
    await page.goto('/pos');
    await expect(scanBar(page)).toBeFocused();
  });

  test.afterAll(async () => {
    expect(consoleProblems.filter(p => !p.includes('Failed to load resource'))).toEqual([]);
    await page.close();
  });

  test('N*code adds N in one scan, capped at the stock; 0 or more than the limit is refused', async () => {
    await expect(page.locator('.scan-hint')).toHaveText(en('pos.scanHint'));
    await scan(page, `3*${mug.sku}`);
    await expect(page.locator('.cart-item')).toHaveCount(1);
    await expect(line(page, mug.sku).locator('.qty-value')).toHaveText('3');
    await expect(qtyBox()).toHaveValue('3');
    await expect(scanBar(page)).toHaveValue('');

    // × and "x " (letter x, then a space) work too, on the same line.
    await scan(page, `2 × ${mug.sku}`);
    await expect(qtyBox()).toHaveValue('5');
    await scan(page, `2x ${mug.sku.toLowerCase()}`);
    await expect(qtyBox()).toHaveValue('7');

    for (const bad of [`0*${mug.sku}`, `1000*${mug.sku}`]) {
      await scan(page, bad);
      await expect(notice(page)).toHaveText(en('pos.scanQuantityInvalid', { max: 999 }));
      await expect(scanBar(page)).toHaveValue(bad); // kept so the cashier can fix it
      await scanBar(page).fill('');
    }
    await expect(qtyBox()).toHaveValue('7');

    // More than the stock: as many as there are, like adding them one by one.
    await scan(page, `40*${mug.sku}`);
    await expect(notice(page)).toHaveText(en('pos.notEnoughStock', { sku: mug.sku, onHand: 30 }));
    await expect(qtyBox()).toHaveValue('30');
    await expect(page.locator('.cart-count')).toHaveText(en('pos.itemsInSale', { count: 30 }));
  });

  test('typing a quantity on the line updates its total; it stays between 1 and the stock', async () => {
    await qtyBox().fill('2');
    await qtyBox().press('Enter');
    await expect(line(page, mug.sku).locator('.qty-value')).toHaveText('2');
    await expect(line(page, mug.sku).locator('.cart-item-price')).toContainText('240.00');
    await expect(scanBar(page)).toBeFocused(); // Enter goes back to scanning

    // More than in stock: capped, and said so.
    await qtyBox().fill('99');
    await qtyBox().press('Tab');
    await expect(notice(page)).toHaveText(en('pos.notEnoughStock', { sku: mug.sku, onHand: 30 }));
    await expect(qtyBox()).toHaveValue('30');
    await expect(line(page, mug.sku).locator('.qty-value')).toHaveText('30');

    // Empty puts the quantity back; zero keeps the line at one (− removes it).
    await qtyBox().fill('');
    await qtyBox().press('Tab');
    await expect(qtyBox()).toHaveValue('30');
    // A barcode scanned into the box by mistake is not a quantity.
    await qtyBox().fill('4006381333931');
    await qtyBox().press('Tab');
    await expect(qtyBox()).toHaveValue('30');
    await qtyBox().fill('0');
    await qtyBox().press('Enter');
    await expect(qtyBox()).toHaveValue('1');
    await expect(line(page, mug.sku).locator('.cart-item-price')).toContainText('120.00');
  });

  test('Enter in the cash field completes the sale — only once it covers the total', async () => {
    await page.keyboard.press('F4');
    const dialog = payment(page);
    await expect(dialog.locator('#cash-tendered')).toBeFocused();
    await expect(dialog.locator('.enter-hint')).toHaveText(en('pos.enterToComplete'));

    // Not enough: Enter does nothing (the entry waits for another tender).
    await dialog.locator('#cash-tendered').fill('20');
    await dialog.locator('#cash-tendered').press('Enter');
    await expect(dialog.locator('.modal-complete')).toBeDisabled();
    await expect(dialog.locator('.modal-split')).toBeVisible();
    await expect(success(page)).toHaveCount(0);

    await dialog.locator('#cash-tendered').fill('200');
    await dialog.locator('#cash-tendered').press('Enter');
    await expect(success(page)).toContainText(en('pos.success'));
    await expect(success(page).locator('.success-order')).toHaveText(en('pos.orderNumber', { id: 1 }));
    await expect(success(page).locator('.success-change')).toContainText('80.00');
    await page.getByRole('button', { name: en('pos.newTransaction') }).click();
    await expect(page.locator('.cart-item')).toHaveCount(0);
  });

  test('Clear sale can be undone — the same lines, quantities and customer come back', async () => {
    const customer = 'Mona Fathy';
    const api = await apiContext(session.token);
    const created = await api.post('customers', { data: { name: customer, phone: '+20 100 555 0311' } });
    expect(created.ok(), await created.text()).toBe(true);
    await api.dispose();

    await page.locator('.customer-add').click();
    const picker = page.getByRole('dialog', { name: en('pos.customer.pickTitle') });
    await picker.getByRole('searchbox').fill('5550311');
    await picker.locator('.result', { hasText: customer }).click();
    await scan(page, `4*${mug.sku}`);
    await expect(qtyBox()).toHaveValue('4');
    const total = await page.locator('.cart-totals .grand .total-value').innerText();

    await page.getByRole('button', { name: en('pos.void') }).click();
    await expect(page.locator('.cart-item')).toHaveCount(0);
    await expect(page.locator('.customer-add')).toBeVisible();
    await expect(undoBar()).toContainText(en('pos.cleared'));
    await expect(scanBar(page)).toBeFocused();

    await undoBar().getByRole('button', { name: en('pos.undo') }).click();
    await expect(undoBar()).toHaveCount(0);
    await expect(qtyBox()).toHaveValue('4');
    await expect(page.getByTestId('sale-customer')).toContainText(customer);
    await expect(page.locator('.cart-totals .grand .total-value')).toHaveText(total);
    await expect(page.getByRole('button', { name: en('pos.void') })).toBeVisible();
  });

  test('the undo goes away once something is added, and after a few seconds', async () => {
    await page.getByRole('button', { name: en('pos.void') }).click();
    await expect(undoBar()).toBeVisible();
    await scan(page, mug.sku);
    await expect(undoBar()).toHaveCount(0);
    await expect(page.locator('.cart-item')).toHaveCount(1);
    await expect(qtyBox()).toHaveValue('1'); // the new sale, not the cleared one

    await page.getByRole('button', { name: en('pos.void') }).click();
    await expect(undoBar()).toBeVisible();
    await expect(undoBar()).toHaveCount(0, { timeout: 10_000 }); // POS.undoClearMs
    await expect(page.locator('.cart-empty')).toBeVisible();
  });
});

test.describe.serial('POS shortcuts in Arabic', () => {
  let page: Page;
  const mug = { name: 'كوب صلب', sku: `KOB-${run.toUpperCase()}` };

  test.beforeAll(async ({ browser }) => {
    const session = await registerTenant({ lang: 'ar', organizationName: `متجر الاختصارات ${run}` });
    await seedCatalog(session, { category: 'مطبخ', product: mug.name, sku: mug.sku });
    page = await browser.newPage({ viewport: { width: 1440, height: 900 }, ignoreHTTPSErrors: true });
    await signInWithStorage(page, session);
    await page.goto('/pos');
    await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
  });

  test.afterAll(async () => { await page.close(); });

  test('3*code adds three, the quantity box takes a typed number, and Clear sale can be undone', async () => {
    const bar = page.getByPlaceholder(ar('pos.scanPlaceholder'));
    const item = page.locator('.cart-item').filter({ hasText: mug.sku });
    const qty = item.getByRole('spinbutton', { name: ar('pos.qtyFor', { name: mug.name }) });
    await expect(page.locator('.scan-hint')).toHaveText(ar('pos.scanHint'));

    await bar.pressSequentially(`3*${mug.sku}`, { delay: 5 });
    await bar.press('Enter');
    await expect(qty).toHaveValue('3');
    await qty.fill('5');
    await qty.press('Enter');
    await expect(item.locator('.qty-value')).toHaveText('5');
    await expect(page.locator('.cart-count')).toHaveText(ar('pos.itemsInSale', { count: 5 }));

    await page.getByRole('button', { name: ar('pos.void') }).click();
    await expect(page.locator('.cart-item')).toHaveCount(0);
    await expect(page.locator('.pos-undo')).toContainText(ar('pos.cleared'));
    await page.locator('.pos-undo').getByRole('button', { name: ar('pos.undo') }).click();
    await expect(qty).toHaveValue('5');
  });
});
