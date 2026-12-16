import { APIRequestContext, Page, expect, test } from '@playwright/test';
import { Session, apiContext, registerTenant, signInWithStorage } from './support/api';
import { tr } from './support/i18n';
import { watchConsole } from './support/scanner';
import { field, modal } from './support/ui';

/**
 * Promotions and discounts in Arabic, with Arabic data: a promotion made on the Pricing screen
 * applies at the till by itself; the cashier adds a discount on one line and one on the whole sale;
 * the totals on screen are what the server charges (tax after discounts); the English receipt, the
 * sales history and a return all carry the discounts; an offline sale keeps its promotion when it
 * syncs; and the reports show sales after discounts.
 */

const ar = (key: string, params?: Record<string, string | number>) => tr('ar', key, params);

const run = Date.now().toString(36);
const clothes = 'ملابس';
const accessories = 'إكسسوارات';
const tee = { name: 'تيشيرت قطن', sku: `TEE-${run}`.toUpperCase() };
const cap = { name: 'كاب صيفي', sku: `CAP-${run}`.toUpperCase() };
const promoName = 'تخفيضات الشتاء';

const scanBar = (page: Page) => page.getByPlaceholder(ar('pos.scanPlaceholder'));
const line = (page: Page, sku: string) => page.locator('.cart-item').filter({ hasText: sku });
const totals = (page: Page) => page.locator('.cart-totals');
const payment = (page: Page) => page.getByRole('dialog', { name: ar('pos.payment') });
const success = (page: Page) => page.locator('.success-screen');
const receipt = (page: Page) => success(page).locator('.receipt-print');

async function scan(page: Page, value: string) {
  await scanBar(page).pressSequentially(value, { delay: 5 });
  await scanBar(page).press('Enter');
}

async function ok<T>(p: Promise<{ ok(): boolean; status(): number; text(): Promise<string>; json(): Promise<unknown> }>): Promise<T> {
  const r = await p;
  if (!r.ok()) throw new Error(`${r.status()} ${await r.text()}`);
  return ((await r.json()) as { data: T }).data;
}

test.describe.serial('pricing: promotions and discounts in Arabic', () => {
  let page: Page;
  let session: Session;
  let api: APIRequestContext;
  let consoleProblems: string[];
  let saleId = '';

  test.beforeAll(async ({ browser }) => {
    session = await registerTenant({ lang: 'ar', organizationName: `متجر العروض ${run}`, fullName: 'منى الكاشير' });
    api = await apiContext(session.token);
    for (const name of [clothes, accessories]) await ok(api.post('category', { data: { name } }));
    await ok(api.post('product', { data: { name: tee.name, category: clothes, sku: tee.sku, price: 100, cost: 40, status: 'active' } }));
    await ok(api.post('product', { data: { name: cap.name, category: accessories, sku: cap.sku, price: 20, cost: 5, status: 'active' } }));
    const stores = await ok<{ items: { id: string }[] }>(api.get('store'));
    const stockable = await ok<{ items: { variantId: string }[] }>(api.get(`inventory/stockable?storeId=${stores.items[0].id}`));
    for (const v of stockable.items)
      await ok(api.post('inventory/adjust', { data: { variantId: v.variantId, storeId: stores.items[0].id, quantityChange: 20, reason: 'seed' } }));
    await ok(api.put('tax-rate/default', { data: { name: 'ضريبة القيمة المضافة', ratePercent: 14 } }));

    page = await browser.newPage({ viewport: { width: 1440, height: 900 }, ignoreHTTPSErrors: true });
    consoleProblems = watchConsole(page);
    await signInWithStorage(page, session);
    await page.goto('/pricing');
    await expect(page.locator('html')).toHaveAttribute('dir', 'rtl');
  });

  test.afterAll(async () => {
    expect(consoleProblems.filter(p => !p.includes('Failed to load resource'))).toEqual([]);
    await api.dispose();
    await page.close();
  });

  test('create a 10% promotion on a category from the Pricing screen', async () => {
    await expect(page.locator('.empty-state')).toHaveText(ar('pricing.empty'));
    await page.getByRole('button', { name: ar('pricing.new') }).click();
    const form = modal(page);

    // The form checks itself before the round trip.
    await form.getByRole('button', { name: ar('pricing.create') }).click();
    await expect(form.getByRole('alert')).toHaveText(ar('pricing.form.nameRequired'));

    await field(form, ar('pricing.name')).fill(promoName);
    await field(form, ar('pricing.form.percent')).fill('10');
    await form.getByRole('radio', { name: ar('pricing.scope.categories') }).click();
    await form.getByRole('button', { name: ar('pricing.create') }).click();
    await expect(form.getByRole('alert')).toHaveText(ar('pricing.form.chooseCategories'));
    await form.getByRole('checkbox', { name: clothes }).check();
    await form.getByRole('button', { name: ar('pricing.create') }).click();
    await expect(page.locator('.modal-overlay')).toHaveCount(0);

    const card = page.locator('.promo-card').filter({ hasText: promoName });
    await expect(card).toContainText(ar('pricing.status.active'));
    await expect(card).toContainText(ar('pricing.type.percentage'));
    await expect(card.locator('.target-chip')).toHaveText([clothes]);
    await expect(card).toContainText(ar('pricing.usedTimes', { count: 0 }));
    await expect(page.getByTestId('promo-kpi-active')).toHaveText('1');

    // Switched off and on again from the card.
    await card.getByRole('button', { name: ar('pricing.switchOff') }).click();
    await expect(card).toContainText(ar('pricing.status.inactive'));
    await expect(page.getByTestId('promo-kpi-inactive')).toHaveText('1');
    await card.getByRole('button', { name: ar('pricing.switchOn') }).click();
    await expect(card).toContainText(ar('pricing.status.active'));
  });

  test('the till applies the promotion by itself; the cashier adds a line and a sale discount', async () => {
    await page.getByRole('link', { name: ar('nav.pos') }).click();
    await scan(page, tee.sku);
    await scan(page, tee.sku);
    await expect(line(page, tee.sku).locator('.qty-value')).toHaveText('2');
    // 2 × 100 = 200, 10% promotion → 180.
    await expect(line(page, tee.sku).locator('.discount-chip')).toContainText(promoName);
    await expect(line(page, tee.sku).locator('.was-price')).toContainText('200.00');
    await expect(line(page, tee.sku).locator('.cart-item-price')).toContainText('180.00');

    // The cap has no promotion: 5 off by hand, with a reason.
    await scan(page, cap.sku);
    await line(page, cap.sku).locator('.discount-btn').click();
    const dialog = page.getByRole('dialog', { name: ar('pos.discount.lineTitle', { name: cap.name }) });
    await dialog.getByRole('radio', { name: ar('pos.discount.kinds.amount') }).click();
    await dialog.locator('#discount-value').fill('25');
    await dialog.getByRole('button', { name: ar('pos.discount.apply') }).click();
    // More than the line: refused in the dialog, naming the most it can be.
    await expect(dialog.getByRole('alert')).toContainText('20.00');
    // The whole price would make it free: only buy X get Y may do that.
    await dialog.locator('#discount-value').fill('20');
    await dialog.getByRole('button', { name: ar('pos.discount.apply') }).click();
    await expect(dialog.getByRole('alert')).toContainText('مجانيًا');
    await dialog.locator('#discount-value').fill('5');
    await dialog.locator('#discount-reason').fill('خدش بسيط');
    await dialog.getByRole('button', { name: ar('pos.discount.apply') }).click();
    await expect(dialog).toHaveCount(0);
    await expect(line(page, cap.sku).locator('.discount-chip')).toContainText(ar('sales.discount.line'));
    await expect(line(page, cap.sku).locator('.cart-item-price')).toContainText('15.00');

    // 10% off the whole sale: 10% of 195 = 19.50 → 18.00 / 1.50.
    await page.locator('.add-order-discount').click();
    const order = page.getByRole('dialog', { name: ar('pos.discount.orderTitle') });
    // 100% or everything that is left would make the sale free: refused.
    await order.locator('#discount-value').fill('100');
    await order.getByRole('button', { name: ar('pos.discount.apply') }).click();
    await expect(order.getByRole('alert')).toHaveText(ar('errors.DISCOUNT.INVALID_VALUE', { max: 100 }));
    await order.getByRole('radio', { name: ar('pos.discount.kinds.amount') }).click();
    await order.locator('#discount-value').fill('195');
    await order.getByRole('button', { name: ar('pos.discount.apply') }).click();
    await expect(order.getByRole('alert')).toHaveText(ar('errors.DISCOUNT.FREE_SALE'));
    await order.getByRole('radio', { name: ar('pos.discount.kinds.percent') }).click();
    await order.locator('#discount-value').fill('10');
    await expect(order.locator('.discount-preview')).toContainText('19.50');
    await order.getByRole('button', { name: ar('pos.discount.apply') }).click();

    // Sub 220 − 44.50 = 175.50; tax: 162.00 → 22.68, 13.50 → 1.89 = 24.57; total 200.07.
    await expect(totals(page).locator('.order-discount')).toContainText('19.50');
    await expect(totals(page).getByTestId('cart-discount')).toContainText('44.50');
    await expect(totals(page)).toContainText('220.00');
    await expect(totals(page)).toContainText('24.57');
    await expect(totals(page).locator('.grand')).toContainText('200.07');
  });

  test('checkout charges exactly what the till showed; the receipt lists the discounts', async () => {
    await page.keyboard.press('F4');
    await payment(page).getByRole('button', { name: ar('pos.exact') }).click();
    await payment(page).getByRole('button', { name: ar('pos.completeSale') }).click();
    await expect(success(page)).toContainText(ar('pos.success'));
    await expect(success(page)).toContainText('200.07');
    await expect(receipt(page)).toHaveAttribute('lang', 'en');
    for (const text of [promoName, '-$20.00', 'Discount (خدش بسيط)', '-$5.00', 'Sale discount 10%', '-$19.50', 'You saved', '44.50', 'TOTAL', '200.07'])
      await expect(receipt(page)).toContainText(text);
    await page.getByRole('button', { name: ar('pos.newTransaction') }).click();

    const sales = await ok<{ items: { id: string; totalAmount: number }[] }>(api.get('pos/orders'));
    saleId = sales.items[0].id;
    const sale = await ok<{ discountTotal: number; taxTotal: number; discounts: { source: string; name?: string; amount: number }[] }>(api.get(`pos/orders/${saleId}`));
    expect([sale.discountTotal, sale.taxTotal]).toEqual([44.5, 24.57]);
    expect(sale.discounts.find(d => d.source === 'promotion')).toMatchObject({ name: promoName, amount: 20 });
  });

  test('sales history shows the discounts; a return refunds what was paid', async () => {
    await page.getByRole('link', { name: ar('nav.sales') }).click();
    await page.locator('.sale-row').first().click();
    const detail = page.locator('.sale-detail');
    await expect(detail.getByTestId('sale-discount-total')).toContainText('44.50');
    await expect(detail.locator('.line-discount').first()).toContainText(promoName);
    await expect(detail.locator('.discount-row').first()).toContainText(ar('sales.discount.order'));
    await page.locator('.modal-close').first().click();
    await expect(page.locator('.modal-overlay')).toHaveCount(0);

    // One tee of two: its line was paid 162.00 + 22.68 = 184.68, so the refund is 92.34.
    const sale = await ok<{ lines: { id: string; sku: string }[] }>(api.get(`pos/orders/${saleId}`));
    const stores = await ok<{ items: { id: string }[] }>(api.get('store'));
    const refund = await ok<{ refundTotal: number }>(api.post('returns', {
      data: {
        orderId: saleId, storeId: stores.items[0].id, reason: 'wrongSize', refundMethod: 'cash',
        lines: [{ orderLineId: sale.lines.find(l => l.sku === tee.sku)!.id, quantity: 1, condition: 'good', restock: true }],
      },
    }));
    expect(refund.refundTotal).toBe(92.34);
  });

  test('offline: the promotion still applies, and is kept when the sale syncs', async () => {
    await page.getByRole('link', { name: ar('nav.pos') }).click();
    await expect(page.locator('.product-tile').first()).toBeVisible();
    await page.context().setOffline(true);
    await expect(page.locator('.net-badge')).toHaveText(ar('pos.offline.badge'));

    // 100 − 10 = 90 + 12.60 tax = 102.60.
    await scan(page, tee.sku);
    await expect(line(page, tee.sku).locator('.discount-chip')).toContainText(promoName);
    await expect(totals(page).locator('.grand')).toContainText('102.60');
    await page.keyboard.press('F4');
    await payment(page).getByRole('button', { name: ar('pos.exact') }).click();
    await payment(page).getByRole('button', { name: ar('pos.completeSale') }).click();
    await expect(success(page).locator('.success-title')).toHaveText(ar('pos.offline.savedTitle'));
    await expect(receipt(page)).toContainText(promoName);
    await expect(receipt(page)).toContainText('102.60');
    await page.getByRole('button', { name: ar('pos.newTransaction') }).click();

    await page.context().setOffline(false);
    await expect(page.locator('.pos-notice')).toHaveText(ar('pos.offline.synced', { count: 1 }));
    const sales = await ok<{ items: { id: string; totalAmount: number }[] }>(api.get('pos/orders'));
    expect(sales.items).toHaveLength(2);
    const synced = await ok<{ discountTotal: number; totalAmount: number; discounts: { name?: string }[] }>(api.get(`pos/orders/${sales.items[0].id}`));
    expect([synced.discountTotal, synced.totalAmount]).toEqual([10, 102.6]);
    expect(synced.discounts[0].name).toBe(promoName);
  });

  test('the promotion counts its uses; reports show sales after discounts', async () => {
    await page.getByRole('link', { name: ar('nav.pricing') }).click();
    await expect(page.locator('.promo-card').filter({ hasText: promoName })).toContainText(ar('pricing.usedTimes', { count: 2 }));

    await page.getByRole('link', { name: ar('nav.reports') }).click();
    await expect(page.getByTestId('stat-discounts')).toContainText('54.50');
    // 175.50 + 90.00 after discounts.
    await expect(page.getByTestId('stat-gross-sales')).toContainText('265.50');
  });
});
