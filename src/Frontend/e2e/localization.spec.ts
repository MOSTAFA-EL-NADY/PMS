import { Page, expect, test } from '@playwright/test';
import { registerTenant, seedCatalog, seedPromotion, signInWithStorage } from './support/api';
import { LANGS, Lang, tr } from './support/i18n';
import { Finding, findUntranslated, watchConsole } from './support/scanner';

/**
 * Localization audit: every screen and dialog is rendered in each language and scanned for
 * text that isn't in that language (or raw translation keys). Project data is exempt — the
 * seeded data below is deliberately in the OTHER language to prove data passes through as-is.
 */

const AUTHED_ROUTES = [
  '/dashboard', '/pos', '/sales', '/products', '/inventory', '/customers', '/reports', '/purchases',
  '/suppliers', '/pricing', '/returns', '/users', '/settings', '/categories', '/stores', '/expenses',
  '/change-password',
];

async function settle(page: Page) {
  await page.waitForLoadState('networkidle').catch(() => undefined);
  await page.waitForTimeout(250);
}

async function closeModal(page: Page) {
  await page.locator('.modal-close').first().click();
  await expect(page.locator('.modal-overlay')).toHaveCount(0);
}

/**
 * UI review: with UI_SHOTS set (playwright.screens.config.ts), every audited state is also saved as a
 * full-page screenshot under UI_SHOTS/<project>/<lang>/. A no-op in the normal e2e run.
 */
async function shot(page: Page, lang: Lang, name: string) {
  const dir = process.env['UI_SHOTS'];
  if (!dir) return;
  const file = name.replace(/[^\p{L}\p{N}]+/gu, '-').replace(/^-|-$/g, '') || 'root';
  // Let a dialog finish fading in (finite animations and transitions only; spinners run forever).
  await page.evaluate(() => Promise.race([
    Promise.all(document.getAnimations()
      .filter(a => a.effect?.getTiming().iterations !== Infinity)
      .map(a => a.finished.catch(() => undefined))),
    new Promise(resolve => setTimeout(resolve, 2000)),
  ]));
  await page.screenshot({ path: `${dir}/${test.info().project.name}/${lang}/${file}.png`, fullPage: true });
}

function report(findings: Record<string, Finding[]>): string[] {
  return Object.entries(findings).flatMap(([screen, list]) => list.map(f => `${screen} › ${f.where}: "${f.text}"`));
}

test('the scanner itself catches leaks (guards against a vacuous pass)', async ({ page }) => {
  await page.addInitScript(() => localStorage.setItem('pms_lang', 'ar'));
  await page.goto('/login');
  await settle(page);
  await page.evaluate(() => {
    for (const text of ['Save changes', 'products.title']) {
      const el = document.createElement('div');
      el.textContent = text;
      document.body.appendChild(el);
    }
    document.querySelector('input')?.setAttribute('placeholder', 'Type here');
  });
  const arFindings = (await findUntranslated(page, 'ar')).map(f => f.text);
  expect(arFindings).toEqual(expect.arrayContaining(['Save changes', 'products.title', 'Type here']));

  await page.evaluate(() => {
    const el = document.createElement('div');
    el.textContent = 'حفظ التغييرات';
    document.body.appendChild(el);
  });
  const enFindings = (await findUntranslated(page, 'en')).map(f => f.text);
  expect(enFindings).toContain('حفظ التغييرات');
});

for (const lang of LANGS) {
  const other: Lang = lang === 'ar' ? 'en' : 'ar';
  const dir = lang === 'ar' ? 'rtl' : 'ltr';

  test.describe(`localization audit (${lang})`, () => {
    test(`the landing page, login and register are fully ${lang}`, async ({ page }) => {
      const problems = watchConsole(page);
      await page.addInitScript(l => localStorage.setItem('pms_lang', l), lang);
      const findings: Record<string, Finding[]> = {};

      // The reset page without a token shows its "link doesn't work" message; `/` is the public
      // landing page, and the cycle picked there shows on the sign-up.
      for (const route of ['/', '/login', '/register', '/register?cycle=yearly', '/forgot-password', '/reset-password']) {
        await page.goto(route);
        await settle(page);
        await expect(page.locator('html')).toHaveAttribute('dir', dir);
        await expect(page.locator('html')).toHaveAttribute('lang', lang);
        await shot(page, lang, route);
        findings[route] = await findUntranslated(page, lang);
      }

      // Client-side validation messages too.
      await page.goto('/login');
      await page.getByRole('button', { name: tr(lang, 'auth.login.submit'), exact: true }).click();
      await expect(page.getByText(tr(lang, 'auth.login.missingFields'))).toBeVisible();
      await page.goto('/forgot-password');
      await page.getByRole('button', { name: tr(lang, 'auth.forgot.submit'), exact: true }).click();
      await expect(page.getByText(tr(lang, 'auth.forgot.emailRequired'))).toBeVisible();

      expect(report(findings)).toEqual([]);
      expect(problems).toEqual([]);
    });

    test(`every screen and dialog is fully ${lang}`, async ({ page }) => {
      test.setTimeout(420_000);
      const problems = watchConsole(page);

      // Data in the other language on purpose: it must show up untouched.
      const data = other === 'ar'
        ? { org: 'متجر الاختبار', name: 'سارة أحمد', store: 'الفرع الأول', category: 'ملابس رجالي', product: 'قميص كتان', sku: 'QMS-001', promo: 'عرض الشتاء' }
        : { org: 'Audit Retail Co', name: 'Jane Auditor', store: 'Harbor Branch', category: 'Menswear', product: 'Linen Shirt', sku: 'LNS-001', promo: 'Winter Deal' };

      const session = await registerTenant({ lang, organizationName: data.org, fullName: data.name, storeName: data.store });
      await seedCatalog(session, { category: data.category, product: data.product, sku: data.sku });
      await seedPromotion(session, data.promo);
      await signInWithStorage(page, session);
      const scan = (opts: { data?: string[] } = {}) => findUntranslated(page, lang, {
        data: [data.org, data.name, data.store, data.category, `${data.category} 2`, data.product, data.sku, data.promo, 'seed', ...(opts.data ?? [])],
      });

      const capture = async (key: string, opts: { data?: string[] } = {}) => {
        await shot(page, lang, key);
        return scan(opts);
      };

      const findings: Record<string, Finding[]> = {};

      for (const route of AUTHED_ROUTES) {
        await page.goto(route);
        await settle(page);
        await expect(page.locator('html')).toHaveAttribute('dir', dir);
        findings[route] = await capture(route);
      }

      // ---- Dialogs ----
      await page.goto('/products');
      await settle(page);
      await page.getByRole('button', { name: tr(lang, 'products.add') }).click();
      findings['/products › add'] = await capture('/products › add');
      await closeModal(page);
      await page.getByRole('button', { name: tr(lang, 'common.edit') }).first().click();
      await settle(page);
      findings['/products › edit'] = await capture('/products › edit');
      await closeModal(page);
      // Print labels: every item the filters match, counted at a branch.
      await page.getByTestId('products-print-labels').click();
      await expect(page.locator('.labels-panel tbody tr').first()).not.toHaveText(tr(lang, 'common.loading'));
      await settle(page);
      findings['/products › labels'] = await capture('/products › labels', { data: [data.product, data.sku, data.store] });
      await closeModal(page);

      await page.goto('/inventory');
      await settle(page);
      for (const key of ['inventory.addItem', 'inventory.transferHistory', 'inventory.transferStock', 'inventory.adjustStock']) {
        await page.getByRole('button', { name: tr(lang, key), exact: true }).click();
        await settle(page);
        findings[`/inventory › ${key}`] = await capture(`/inventory › ${key}`);
        await closeModal(page);
      }
      await page.getByTitle(tr(lang, 'inventory.reorder.editFor', { sku: data.sku })).click();
      findings['/inventory › reorder'] = await capture('/inventory › reorder');
      await closeModal(page);
      // The overview for one branch (no by-branch panel), and the low-stock filter it drives.
      await page.locator('#inventory-store').selectOption({ label: data.store });
      await page.getByTestId('kpi-low').click();
      await settle(page);
      findings['/inventory › one branch'] = await capture('/inventory › one branch');

      for (const [route, key] of [['/stores', 'stores.add'], ['/categories', 'categories.add'], ['/pricing', 'pricing.new'], ['/users', 'users.add']] as const) {
        await page.goto(route);
        await settle(page);
        await page.getByRole('button', { name: tr(lang, key) }).first().click();
        findings[`${route} › ${key}`] = await capture(`${route} › ${key}`);
        await closeModal(page);
      }
      // Users: edit and reset-password dialogs on the owner's own row.
      await page.goto('/users');
      await settle(page);
      for (const key of ['common.edit', 'users.actions.reset']) {
        await page.locator('.row-btn', { hasText: tr(lang, key) }).first().click();
        await settle(page);
        findings[`/users › ${key}`] = await capture(`/users › ${key}`);
        await closeModal(page);
      }
      // Pricing: a promotion card and its edit dialog (categories to choose from).
      await page.goto('/pricing');
      await settle(page);
      await page.locator('.promo-card').getByRole('button', { name: tr(lang, 'common.edit') }).click();
      await page.locator('.promo-form .filter-pill').nth(1).click();
      await settle(page);
      findings['/pricing › edit'] = await capture('/pricing › edit');
      await closeModal(page);

      await page.goto('/settings');
      await settle(page);
      for (const section of ['general', 'stores', 'payments', 'taxes', 'discounts', 'loyalty', 'categories', 'receipts', 'security', 'subscription']) {
        await page.locator('.settings-nav-item', { hasText: tr(lang, `settings.sections.${section}`) }).click();
        await settle(page);
        findings[`/settings › ${section}`] = await capture(`/settings › ${section}`);
      }

      // POS: cart, payment, cash change, success.
      await page.goto('/pos');
      await settle(page);
      await page.locator('.product-tile:not(.out)').first().click();
      findings['/pos › cart'] = await capture('/pos › cart');
      // Discounts: on a line (it replaces the seeded promotion), then on the whole sale.
      await page.locator('.discount-btn').first().click();
      findings['/pos › line discount'] = await capture('/pos › line discount');
      await closeModal(page);
      await page.locator('.add-order-discount').click();
      await page.locator('#discount-value').fill('5');
      findings['/pos › sale discount'] = await capture('/pos › sale discount');
      await closeModal(page);
      await page.locator('.pay-btn').click();
      findings['/pos › payment'] = await capture('/pos › payment');
      await page.getByRole('button', { name: tr(lang, 'pos.exact') }).click();
      await page.getByRole('button', { name: tr(lang, 'pos.completeSale') }).click();
      findings['/pos › success'] = await capture('/pos › success');
      await page.getByRole('button', { name: tr(lang, 'pos.newTransaction') }).click();

      // POS: a partial payment (part cash, the rest owed) asks for a customer; then by card in full.
      await page.locator('.product-tile:not(.out)').first().click();
      await page.locator('.pay-btn').click();
      await page.locator('.cash-input').fill('1');
      await expect(page.locator('.partial-note')).toBeVisible();
      findings['/pos › partial payment'] = await capture('/pos › partial payment');
      await page.locator('.pm-btn').nth(1).click();
      findings['/pos › card'] = await capture('/pos › card');
      await page.getByRole('button', { name: tr(lang, 'pos.completeSale') }).click();
      await expect(page.locator('.success-screen')).toBeVisible();

      // Sales history: list, detail, void form, voided sale.
      await page.goto('/sales');
      await settle(page);
      await page.locator('.sale-row').first().click();
      await expect(page.locator('.sale-detail .detail-totals')).toBeVisible();
      findings['/sales › detail'] = await capture('/sales › detail');
      await page.locator('.void-start').click();
      await page.locator('.sale-detail .btn-danger').click();
      findings['/sales › void form'] = await capture('/sales › void form');
      const reason = other === 'ar' ? 'صنف خاطئ' : 'Wrong item';
      await page.locator('#void-reason').fill(reason);
      await page.locator('.sale-detail .btn-danger').click();
      await expect(page.locator('.void-banner')).toBeVisible();
      findings['/sales › voided'] = await capture('/sales › voided', { data: [reason] });
      await closeModal(page);

      // Returns: the wizard from a sale (items, refund, done), then the list, detail and new-return search.
      await page.locator('.sale-row').nth(1).click(); // the first (cash) sale — the newest one was voided
      await page.locator('.return-start').click();
      await expect(page.locator('.return-wizard .return-lines')).toBeVisible();
      findings['/sales › return items'] = await capture('/sales › return items');
      await page.locator('.return-wizard .qty-input input').first().fill('1');
      await page.getByRole('button', { name: tr(lang, 'returns.wizard.continue') }).click();
      findings['/sales › return refund'] = await capture('/sales › return refund');
      await page.locator('#rw-reason').selectOption('defective');
      await page.getByRole('button', { name: tr(lang, 'returns.wizard.confirm') }).click();
      await expect(page.locator('.return-wizard .return-done')).toBeVisible();
      findings['/sales › return done'] = await capture('/sales › return done');
      await page.getByRole('button', { name: tr(lang, 'returns.wizard.done') }).click();
      await expect(page.locator('.sale-detail .refunded')).toBeVisible();
      findings['/sales › partly returned'] = await capture('/sales › partly returned');
      await closeModal(page);

      await page.goto('/returns');
      await settle(page);
      await expect(page.locator('.ret-row')).toHaveCount(1);
      findings['/returns › list'] = await capture('/returns › list');
      await page.locator('.ret-row').first().click();
      await expect(page.locator('.ret-detail .detail-totals')).toBeVisible();
      findings['/returns › detail'] = await capture('/returns › detail');
      await closeModal(page);
      await page.getByRole('button', { name: tr(lang, 'returns.new') }).click();
      findings['/returns › new'] = await capture('/returns › new');
      await page.locator('#rw-receipt').fill('999999');
      await page.getByRole('button', { name: tr(lang, 'returns.wizard.find') }).click();
      await expect(page.locator('.return-wizard .error-msg')).toBeVisible();
      findings['/returns › sale not found'] = await capture('/returns › sale not found');
      await closeModal(page);

      // Suppliers: add dialog, then the list with one supplier (data in the other language).
      const supplierName = other === 'ar' ? 'شركة الأقمشة الحديثة' : 'Modern Fabrics Co';
      const receiptNote = other === 'ar' ? 'رقم الفاتورة ٤٤' : 'Invoice 44';
      const closeReason = other === 'ar' ? 'المورد أوقف الصنف' : 'Item discontinued';
      const paymentNote = other === 'ar' ? 'تحويل بنكي ٧٧' : 'Transfer 77';
      await page.goto('/suppliers');
      await settle(page);
      await page.getByRole('button', { name: tr(lang, 'suppliers.add') }).click();
      findings['/suppliers › add'] = await capture('/suppliers › add');
      await page.locator('#sup-name').fill(supplierName);
      await page.getByRole('button', { name: tr(lang, 'common.save'), exact: true }).click();
      await expect(page.locator('.modal-overlay')).toHaveCount(0);
      await expect(page.getByText(supplierName)).toBeVisible();
      findings['/suppliers › list'] = await capture('/suppliers › list', { data: [supplierName] });

      // Purchase orders: editor (empty, then with an item), detail, receive (with a changed cost), close.
      await page.goto('/purchases/new');
      await settle(page);
      findings['/purchases/new'] = await capture('/purchases/new');
      await page.locator('#po-supplier').selectOption({ label: supplierName });
      await page.locator('#po-store').selectOption({ index: 1 });
      await page.locator('.picker input').fill(data.sku);
      await page.locator('.picker-item').first().click();
      await page.locator('.qty input').first().fill('5');
      findings['/purchases/new › items'] = await capture('/purchases/new › items', { data: [supplierName] });
      await page.getByRole('button', { name: tr(lang, 'purchases.editor.saveAndOrder') }).click();
      const confirmOrder = page.getByRole('alertdialog');
      await expect(confirmOrder).toBeVisible();
      findings['/purchases/new › confirm order'] = await capture('/purchases/new › confirm order', { data: [supplierName] });
      await confirmOrder.getByRole('button', { name: tr(lang, 'purchases.editor.placeOrder'), exact: true }).click();
      await expect(page.locator('.facts-card')).toBeVisible();
      findings['/purchases/:id › ordered'] = await capture('/purchases/:id › ordered', { data: [supplierName] });

      await page.getByRole('button', { name: tr(lang, 'purchases.detail.receive') }).click();
      findings['/purchases/:id › receive'] = await capture('/purchases/:id › receive', { data: [supplierName] });
      await page.locator('.receive-panel .qty input').first().fill('2');
      await page.locator('.receive-panel .cost').first().fill('9.75');
      await expect(page.locator('.receive-panel .required')).toBeVisible();
      await page.getByRole('button', { name: tr(lang, 'purchases.receive.confirm'), exact: true }).click();
      await expect(page.locator('.receive-panel .error-msg')).toBeVisible();
      findings['/purchases/:id › receive note required'] = await capture('/purchases/:id › receive note required', { data: [supplierName] });
      await page.locator('#receive-note').fill(receiptNote);
      await page.getByRole('button', { name: tr(lang, 'purchases.receive.confirm'), exact: true }).click();
      await expect(page.locator('.receipt')).toHaveCount(1);
      findings['/purchases/:id › partly received'] = await capture('/purchases/:id › partly received', { data: [supplierName, receiptNote] });
      // Labels for what was received: the dialog with its true-size preview.
      await page.getByRole('button', { name: tr(lang, 'labels.open') }).click();
      await expect(page.locator('.labels-panel .lbl')).toHaveCount(1);
      findings['/purchases/:id › labels'] = await capture('/purchases/:id › labels', { data: [supplierName, receiptNote, data.product, data.sku] });
      await closeModal(page);

      // Payments: the dialog (with a client-side error), a recorded payment, then removing it.
      await page.getByRole('button', { name: tr(lang, 'purchases.payment.payPart') }).click();
      findings['/purchases/:id › pay'] = await capture('/purchases/:id › pay', { data: [supplierName, receiptNote] });
      await page.locator('.pay-panel').getByRole('button', { name: tr(lang, 'purchases.payment.confirm'), exact: true }).click();
      await expect(page.locator('.pay-panel .error-msg')).toBeVisible();
      findings['/purchases/:id › pay error'] = await capture('/purchases/:id › pay error', { data: [supplierName, receiptNote] });
      await page.locator('#pay-amount').fill('10');
      await page.locator('#pay-note').fill(paymentNote);
      await page.locator('.pay-panel').getByRole('button', { name: tr(lang, 'purchases.payment.confirm'), exact: true }).click();
      await expect(page.locator('.pay-history li')).toHaveCount(1);
      findings['/purchases/:id › paid'] = await capture('/purchases/:id › paid', { data: [supplierName, receiptNote, paymentNote] });
      await page.locator('.pay-history').getByRole('button', { name: tr(lang, 'common.remove'), exact: false }).click();
      findings['/purchases/:id › remove payment'] = await capture('/purchases/:id › remove payment', { data: [supplierName, receiptNote, paymentNote] });
      await page.locator('.confirm-panel').getByRole('button', { name: tr(lang, 'purchases.payment.removeConfirm') }).click();
      await expect(page.locator('.pay-history li.removed')).toHaveCount(1);
      findings['/purchases/:id › payment removed'] = await capture('/purchases/:id › payment removed', { data: [supplierName, receiptNote, paymentNote] });

      await page.getByRole('button', { name: tr(lang, 'purchases.detail.close') }).click();
      findings['/purchases/:id › close'] = await capture('/purchases/:id › close', { data: [supplierName, receiptNote, paymentNote] });
      await page.locator('#close-reason').fill(closeReason);
      await page.getByRole('button', { name: tr(lang, 'purchases.closeDialog.confirm') }).click();
      await expect(page.locator('.modal-overlay')).toHaveCount(0);
      findings['/purchases/:id › closed'] = await capture('/purchases/:id › closed', { data: [supplierName, receiptNote, closeReason, paymentNote] });

      // Purchase invoice: the empty screen, a scanned line, the "new item" dialog for an unknown code, the confirmation.
      await page.goto('/purchases/invoice');
      await settle(page);
      findings['/purchases/invoice'] = await capture('/purchases/invoice');
      await page.locator('#po-supplier').selectOption({ label: supplierName });
      await page.locator('#po-store').selectOption({ index: 1 });
      await page.locator('.scan-box input').fill(data.sku);
      await page.locator('.scan-box input').press('Enter');
      await expect(page.locator('.data-table tbody tr')).toHaveCount(1);
      findings['/purchases/invoice › items'] = await capture('/purchases/invoice › items', { data: [supplierName] });
      // A different cost offers a new selling price: keep, suggested or another price.
      await page.locator('.data-table .cost').first().fill('99');
      await page.locator('.price-row .choice-custom').click();
      await expect(page.locator('.price-row .custom-price')).toBeVisible();
      findings['/purchases/invoice › new price'] = await capture('/purchases/invoice › new price', { data: [supplierName] });
      await page.locator('.scan-box input').fill('0000000000017');
      await page.locator('.scan-box input').press('Enter');
      await expect(page.locator('.quick-product')).toBeVisible();
      findings['/purchases/invoice › new item'] = await capture('/purchases/invoice › new item', { data: [supplierName] });
      await page.locator('.quick-product').getByRole('button', { name: tr(lang, 'purchases.quickCreate.save') }).click();
      await expect(page.locator('.quick-product .error-msg')).toBeVisible();
      findings['/purchases/invoice › new item error'] = await capture('/purchases/invoice › new item error', { data: [supplierName] });
      await closeModal(page);
      await page.getByRole('button', { name: tr(lang, 'purchases.invoice.saveAndReceive') }).click();
      await expect(page.getByRole('alertdialog')).toBeVisible();
      findings['/purchases/invoice › confirm'] = await capture('/purchases/invoice › confirm', { data: [supplierName] });
      await page.getByRole('alertdialog').getByRole('button', { name: tr(lang, 'common.cancel'), exact: true }).click();

      // Import from file: the empty first step, the columns, the review (not found + bad number), the summary.
      await page.getByTestId('import-open').click();
      await expect(page.getByTestId('import-dialog')).toBeVisible();
      findings['/purchases/invoice › import'] = await capture('/purchases/invoice › import', { data: [supplierName] });
      const importHeaders = ['sku', 'name', 'quantity', 'unitCost'].map(f => tr(lang, `purchases.import.fields.${f}`)).join(',');
      const importCsv = `${importHeaders}\n${data.sku},${data.product},2,9.5\nUNKNOWN-1,?,1,1\nBAD-1,?,x,1\n`;
      await page.getByTestId('import-file').setInputFiles({ name: 'invoice.csv', mimeType: 'text/csv', buffer: Buffer.from(importCsv) });
      await expect(page.locator('.import-panel .preview')).toBeVisible();
      findings['/purchases/invoice › import columns'] = await capture('/purchases/invoice › import columns', { data: [supplierName, 'invoice.csv', 'UNKNOWN-1', 'BAD-1', '?'] });
      await page.getByTestId('import-next').click();
      await expect(page.locator('.import-panel .review-row').first()).toBeVisible();
      await page.getByTestId('import-filter-all').click();
      findings['/purchases/invoice › import review'] = await capture('/purchases/invoice › import review', { data: [supplierName, 'UNKNOWN-1', 'BAD-1', '?'] });
      await page.getByTestId('import-row-3').getByTestId('import-skip').click();
      await page.getByTestId('import-row-4').getByTestId('import-skip').click();
      // The invoice already has this item at another cost: choose one (the average).
      await page.locator('.import-panel .choice').last().click();
      await page.getByTestId('import-next').click();
      await expect(page.getByTestId('import-summary')).toBeVisible();
      findings['/purchases/invoice › import summary'] = await capture('/purchases/invoice › import summary', { data: [supplierName] });
      await closeModal(page);

      await page.goto('/purchases');
      await settle(page);
      await expect(page.locator('.po-row')).toHaveCount(1);
      findings['/purchases › list'] = await capture('/purchases › list', { data: [supplierName] });

      // Dashboard and every report tab, now that there are sales, a void, a return and stock.
      for (const period of ['today', 'month'] as const) {
        await page.goto('/dashboard');
        await settle(page);
        await page.getByRole('button', { name: tr(lang, `reports.periods.${period}`), exact: true }).click();
        await settle(page);
        await expect(page.locator('.kpi-card').first()).toBeVisible();
        findings[`/dashboard › ${period}`] = await capture(`/dashboard › ${period}`, { data: [supplierName] });
      }
      await page.goto('/reports');
      await settle(page);
      await expect(page.locator('.stat-strip')).toBeVisible();
      findings['/reports › sales'] = await capture('/reports › sales', { data: [supplierName] });
      await page.getByRole('button', { name: tr(lang, 'reports.periods.custom'), exact: true }).click();
      await page.getByLabel(tr(lang, 'reports.to'), { exact: true }).fill('2026-01-01');
      await page.getByLabel(tr(lang, 'reports.to'), { exact: true }).dispatchEvent('change');
      await expect(page.locator('.report-message')).toBeVisible();
      findings['/reports › bad range'] = await capture('/reports › bad range');
      await page.getByRole('button', { name: tr(lang, 'reports.periods.month'), exact: true }).click();
      await page.getByRole('tab', { name: tr(lang, 'reports.tabs.products') }).click();
      await settle(page);
      await expect(page.locator('.data-table tbody tr').first()).toBeVisible();
      findings['/reports › products'] = await capture('/reports › products');
      await page.getByRole('tab', { name: tr(lang, 'reports.tabs.cashiers') }).click();
      await settle(page);
      await expect(page.locator('[data-testid="cashier-rows"] tbody tr').first()).toBeVisible();
      await page.locator('.cashier-toggle').first().click();
      await expect(page.getByTestId('cashier-details')).toBeVisible();
      findings['/reports › cashiers'] = await capture('/reports › cashiers');
      await page.getByRole('tab', { name: tr(lang, 'reports.tabs.inventory') }).click();
      await settle(page);
      await expect(page.locator('.kpi-card').first()).toBeVisible();
      findings['/reports › stock'] = await capture('/reports › stock');
      await page.locator('.export-toggle').click();
      await expect(page.getByRole('menuitem')).toHaveCount(2);
      findings['/reports › export menu'] = await capture('/reports › export menu');
      await page.keyboard.press('Escape');

      // Expenses: the form (with a client-side error), a saved expense, a recurring one, a delete prompt.
      const expenseCategory = other === 'ar' ? 'إيجار المحل' : 'Shop rent';
      const recurringCategory = other === 'ar' ? 'رواتب' : 'Salaries';
      await page.goto('/expenses');
      await settle(page);
      await page.getByRole('button', { name: tr(lang, 'expenses.add') }).click();
      await page.locator('.modal-panel').getByRole('button', { name: tr(lang, 'common.save'), exact: true }).click();
      await expect(page.locator('.modal-panel .error-msg')).toBeVisible();
      findings['/expenses › add'] = await capture('/expenses › add');
      await page.locator('#exp-amount').fill('250');
      await page.locator('#exp-category').fill(expenseCategory);
      await page.locator('.modal-panel').getByRole('button', { name: tr(lang, 'common.save'), exact: true }).click();
      await expect(page.locator('.exp-row')).toHaveCount(1);
      findings['/expenses › list'] = await capture('/expenses › list', { data: [expenseCategory] });
      await page.locator('.exp-row').getByRole('button', { name: tr(lang, 'common.delete') }).click();
      findings['/expenses › delete'] = await capture('/expenses › delete', { data: [expenseCategory] });
      await closeModal(page);
      await page.getByRole('tab', { name: tr(lang, 'expenses.tabs.recurring') }).click();
      await settle(page);
      findings['/expenses › recurring (empty)'] = await capture('/expenses › recurring (empty)');
      await page.getByRole('button', { name: tr(lang, 'expenses.recurring.add') }).click();
      findings['/expenses › recurring add'] = await capture('/expenses › recurring add');
      await page.locator('#rec-category').fill(recurringCategory);
      await page.locator('#rec-amount').fill('900');
      await page.locator('.modal-panel').getByRole('button', { name: tr(lang, 'common.save'), exact: true }).click();
      await expect(page.locator('.rec-row')).toHaveCount(1);
      findings['/expenses › recurring list'] = await capture('/expenses › recurring list', { data: [recurringCategory] });

      await page.goto('/reports');
      await settle(page);
      await page.getByRole('tab', { name: tr(lang, 'reports.tabs.profit') }).click();
      await settle(page);
      await expect(page.getByTestId('profit-statement')).toBeVisible();
      findings['/reports › profit'] = await capture('/reports › profit', { data: [expenseCategory, recurringCategory] });
      await page.getByRole('tab', { name: tr(lang, 'reports.tabs.suppliers') }).click();
      await settle(page);
      await expect(page.getByTestId('supplier-rows').locator('tbody tr')).toHaveCount(1);
      findings['/reports › suppliers'] = await capture('/reports › suppliers', { data: [supplierName] });

      // Customers and loyalty: settings, the add dialog (with a client-side error), the list, the
      // customer page, a points adjustment, and the POS picker with a sale that earns points.
      const customerName = other === 'ar' ? 'منى خالد' : 'Mona Khaled';
      const adjustNote = other === 'ar' ? 'تعويض تأخير' : 'Late delivery';
      await page.goto('/settings');
      await settle(page);
      await page.locator('.settings-nav-item', { hasText: tr(lang, 'settings.sections.loyalty') }).click();
      await page.locator('app-loyalty-settings input[name=isEnabled]').check();
      await page.locator('app-loyalty-settings input[name=redemptionEnabled]').check();
      await page.locator('app-loyalty-settings').getByRole('button', { name: tr(lang, 'common.save'), exact: true }).click();
      await expect(page.getByText(tr(lang, 'settings.loyalty.saved'))).toBeVisible();
      findings['/settings › loyalty saved'] = await capture('/settings › loyalty saved');

      await page.goto('/customers');
      await settle(page);
      findings['/customers › empty'] = await capture('/customers › empty');
      await page.getByRole('button', { name: tr(lang, 'customers.add') }).click();
      await page.locator('#cust-name').fill(customerName);
      await page.locator('.modal-panel').getByRole('button', { name: tr(lang, 'common.save'), exact: true }).click();
      await expect(page.locator('.modal-panel .error-msg')).toBeVisible();
      findings['/customers › add'] = await capture('/customers › add', { data: [customerName] });
      await page.locator('#cust-phone').fill('0100 555 1234');
      await page.locator('.modal-panel').getByRole('button', { name: tr(lang, 'common.save'), exact: true }).click();
      await expect(page.locator('.modal-overlay')).toHaveCount(0);
      findings['/customers › list'] = await capture('/customers › list', { data: [customerName] });

      await page.goto('/pos');
      await settle(page);
      await page.locator('.customer-add').click();
      await expect(page.locator('.picker .result')).toHaveCount(1);
      findings['/pos › customer picker'] = await capture('/pos › customer picker', { data: [customerName] });
      await page.locator('.picker .result').first().click();
      await page.locator('.product-tile:not(.out)').first().click();
      findings['/pos › sale with customer'] = await capture('/pos › sale with customer', { data: [customerName] });
      await page.locator('.pay-btn').click();
      // The points tender, with a client-side error (fewer than the minimum).
      await page.getByRole('radio', { name: tr(lang, 'sales.payment.points') }).click();
      await page.locator('#points-to-spend').fill('1');
      await expect(page.locator('.points-entry .error-msg')).toBeVisible();
      findings['/pos › pay with points'] = await capture('/pos › pay with points', { data: [customerName] });
      await page.getByRole('radio', { name: tr(lang, 'sales.payment.cash') }).click();
      await page.getByRole('button', { name: tr(lang, 'pos.exact') }).click();
      await page.getByRole('button', { name: tr(lang, 'pos.completeSale') }).click();
      await expect(page.locator('.success-points')).toBeVisible();
      findings['/pos › success with points'] = await capture('/pos › success with points', { data: [customerName] });
      await page.getByRole('button', { name: tr(lang, 'pos.newTransaction') }).click();

      await page.goto('/customers');
      await settle(page);
      await page.locator('.cust-link').first().click();
      await expect(page.getByTestId('points-balance')).toBeVisible();
      await settle(page);
      findings['/customers/:id'] = await capture('/customers/:id', { data: [customerName] });
      await page.getByRole('button', { name: tr(lang, 'customers.adjust.button') }).click();
      await page.locator('.modal-panel').getByRole('button', { name: tr(lang, 'common.save'), exact: true }).click();
      await expect(page.locator('.modal-panel .error-msg')).toBeVisible();
      findings['/customers/:id › adjust'] = await capture('/customers/:id › adjust', { data: [customerName] });
      await page.locator('#adj-points').fill('-500');
      await page.locator('#adj-note').fill(adjustNote);
      await page.locator('.modal-panel').getByRole('button', { name: tr(lang, 'common.save'), exact: true }).click();
      await expect(page.locator('.modal-overlay')).toHaveCount(0);
      await expect(page.locator('.kpi-value.negative')).toBeVisible();
      findings['/customers/:id › adjusted'] = await capture('/customers/:id › adjusted', { data: [customerName, adjustNote] });
      await page.getByRole('button', { name: tr(lang, 'common.edit'), exact: true }).click();
      findings['/customers/:id › edit'] = await capture('/customers/:id › edit', { data: [customerName, adjustNote] });
      await closeModal(page);

      // POS offline: banner, an offline sale, its success screen and the device's queue.
      await page.goto('/pos');
      await settle(page);
      await page.context().setOffline(true);
      await expect(page.locator('.net-badge')).toBeVisible();
      await page.locator('.product-tile:not(.out)').first().click();
      findings['/pos › offline'] = await capture('/pos › offline');
      await page.locator('.pay-btn').click();
      await page.getByRole('button', { name: tr(lang, 'pos.exact') }).click();
      await page.getByRole('button', { name: tr(lang, 'pos.completeSale') }).click();
      const offlineRef = (await page.locator('.success-order').innerText()).trim().split(/\s+/).pop()!;
      findings['/pos › offline success'] = await capture('/pos › offline success', { data: [offlineRef] });
      await page.getByRole('button', { name: tr(lang, 'pos.newTransaction') }).click();
      await page.locator('.queue-chip').click();
      findings['/pos › offline queue'] = await capture('/pos › offline queue', { data: [offlineRef] });
      await closeModal(page);
      await page.context().setOffline(false);
      await expect(page.locator('.net-badge')).toHaveCount(0);

      expect(report(findings)).toEqual([]);
      expect(problems).toEqual([]);
    });
  });
}
