import { APIRequestContext, Page, expect, test } from '@playwright/test';
import { Session, apiContext, registerTenant, signInWithStorage } from './support/api';
import { Lang, tr } from './support/i18n';
import { rows } from './support/ui';
import { watchConsole } from './support/scanner';

/**
 * Second regression pass (2026-12-24), in each language with Arabic data: a list keeps its search,
 * filters and page when the user comes back to it (UX-01); a figure that hasn't loaded, or failed
 * to, is a dash and never a zero (UX-03); its columns sort on the server (UX-02); and every screen that failed to load offers "Try again" (UX-04).
 */

const PRODUCTS = 55; // more than PAGE_SIZES.products and .inventory (50)

async function ok(p: ReturnType<APIRequestContext['post']>): Promise<void> {
  const r = await p;
  if (!r.ok()) throw new Error(`seed failed: ${r.status()} ${await r.text()}`);
}

for (const lang of ['ar', 'en'] as Lang[]) {
  test.describe.serial(`lists keep their place, in ${lang}`, () => {
    const t = (key: string, params: Record<string, string | number> = {}) => tr(lang, key, params);
    let owner: Session;
    let page: Page;
    let problems: string[];

    test.beforeAll(async ({ browser }) => {
      owner = await registerTenant({ lang, fullName: 'صاحب المتجر', storeName: 'الفرع الرئيسي' });
      const api = await apiContext(owner.token);
      await ok(api.post('category', { data: { name: 'بقالة' } }));
      for (let i = 1; i <= PRODUCTS; i++) {
        await ok(api.post('product', { data: { name: `صنف ${i}`, category: 'بقالة', sku: `LS-${i}`, price: 10, cost: 5, status: 'active' } }));
      }
      await ok(api.post('customers', { data: { name: 'منى خالد', phone: '01005550001' } }));
      await api.dispose();
      page = await browser.newPage({ viewport: { width: 1440, height: 900 } });
      problems = watchConsole(page);
      await signInWithStorage(page, owner);
    });

    test.afterAll(async () => {
      expect(problems.filter(p => !p.includes('Failed to load resource'))).toEqual([]);
      await page.close();
    });

    test('UX-01: Products and Inventory come back on the same page and filters', async () => {
      for (const path of ['/products', '/inventory']) {
        await page.goto(path);
        await expect(rows(page)).toHaveCount(50);
        await page.getByRole('button', { name: t('sales.history.next') }).click();
        await expect(rows(page)).toHaveCount(5);
        await expect(page).toHaveURL(/page=2/);

        await page.getByRole('complementary').getByRole('link', { name: t('nav.stores') }).click();
        await expect(page).toHaveURL(/\/stores/);
        await page.goBack();
        await expect(page).toHaveURL(new RegExp(`${path}.*page=2`));
        await expect(rows(page)).toHaveCount(5);

        // A search starts again from page 1, and survives a reload. Page 1 stays out of the address.
        await page.getByLabel(t('common.search'), { exact: true }).fill('صنف 55');
        await expect(rows(page)).toHaveCount(1);
        await expect(page).not.toHaveURL(/page=/);
        await page.reload();
        await expect(rows(page)).toHaveCount(1);
        await expect(page.getByLabel(t('common.search'), { exact: true })).toHaveValue('صنف 55');
      }
    });

    test('UX-01: a page past the last one shows the last', async () => {
      await page.goto('/products?page=9');
      await expect(rows(page)).toHaveCount(5);
      await expect(page).toHaveURL(/page=2/);
    });

    test('UX-01: Sales and Customers keep their filters, and Back leaves the screen in one step', async () => {
      await page.goto('/stores');
      const sidebar = page.getByRole('complementary');
      await sidebar.getByRole('link', { name: t('nav.sales') }).click();
      const all = page.getByRole('button', { name: t('sales.history.periods.all'), exact: true });
      await all.click();
      await expect(page).toHaveURL(/period=all/);
      await page.getByLabel(t('common.status'), { exact: true }).selectOption('Voided');
      await expect(page).toHaveURL(/status=Voided/);
      await page.goBack();
      await expect(page).toHaveURL(/\/stores/);
      await page.goForward();
      await expect(all).toHaveAttribute('aria-pressed', 'true');
      await expect(page.getByLabel(t('common.status'), { exact: true })).toHaveValue('Voided');

      await page.goto('/customers');
      await page.getByRole('searchbox').fill('منى');
      await expect(page).toHaveURL(/search=/);
      await rows(page).first().getByRole('link').click();
      await expect(page).toHaveURL(/\/customers\/.+/);
      await page.goBack();
      await expect(page.getByRole('searchbox')).toHaveValue('منى');
      await expect(rows(page)).toHaveCount(1);
    });

    test('UX-02: a column header sorts every row on the server, both ways and back', async () => {
      const columns: { path: string; key: string; codes: string[] }[] = [
        { path: '/products', key: 'fields.sku', codes: ['sku', '-sku'] },
        { path: '/inventory', key: 'inventory.columns.onHand', codes: ['onHand', '-onHand'] },
        { path: '/customers', key: 'customers.spent', codes: ['-spent', 'spent'] },
        { path: '/sales', key: 'pos.total', codes: ['-total', 'total'] },
        { path: '/purchases', key: 'common.total', codes: ['-total', 'total'] },
      ];
      for (const { path, key, codes } of columns) {
        await page.goto(path);
        const header = page.getByRole('columnheader', { name: t(key), exact: true });
        await expect(header, path).not.toHaveAttribute('aria-sort', /.*/);
        for (const code of codes) {
          const answered = page.waitForResponse(r => new URL(r.url()).searchParams.get('sort') === code);
          await header.getByRole('button').click();
          expect((await answered).status(), `${path} ${code}`).toBe(200);
          await expect(header).toHaveAttribute('aria-sort', code.startsWith('-') ? 'descending' : 'ascending');
          await expect(page).toHaveURL(new RegExp(`sort=${code}(&|$)`));
        }
        await header.getByRole('button').click();
        await expect(header).not.toHaveAttribute('aria-sort', /.*/);
        await expect(page).not.toHaveURL(/sort=/);
      }

      // 55 products, 50 to a page: LS-9 is the last by SKU, so it only leads if every row was sorted.
      await page.goto('/products?sort=-sku');
      await expect(rows(page).first()).toContainText('LS-9');
      await page.reload();
      await expect(rows(page).first()).toContainText('LS-9');
      // A column the list doesn't have, typed in the address, is ignored.
      await page.goto('/products?sort=secret');
      await expect(rows(page)).toHaveCount(50);
    });

    test('UX-02: first and last page', async () => {
      await page.goto('/products');
      const first = page.getByRole('button', { name: t('common.pager.first') });
      const last = page.getByRole('button', { name: t('common.pager.last') });
      await expect(first).toBeDisabled();
      await last.click();
      await expect(rows(page)).toHaveCount(5);
      await expect(last).toBeDisabled();
      await first.click();
      await expect(rows(page)).toHaveCount(50);
      if (process.env['SHOT_DIR']) {
        await page.goto('/products?sort=-price');
        await expect(rows(page)).toHaveCount(50);
        await page.screenshot({ path: `${process.env['SHOT_DIR']}/sort-${lang}.png` });
        await page.locator('.pager').scrollIntoViewIfNeeded();
        await page.screenshot({ path: `${process.env['SHOT_DIR']}/pager-${lang}.png` });
      }
    });

    test('UX-03 and UX-04: a failed load shows dashes and "Try again", which loads it', async () => {
      const screens: { path: string; figure?: string }[] = [
        { path: '/customers', figure: '.kpi-value' }, { path: '/returns', figure: '.ret-val' },
        { path: '/purchases', figure: '.summary-num' }, { path: '/pricing', figure: '.promo-kpi-value' },
        { path: '/stores', figure: '.summary-value' }, { path: '/expenses', figure: '.kpi-value' },
        { path: '/suppliers' }, { path: '/users' }, { path: '/settings' }, { path: '/inventory' }, { path: '/products' }, { path: '/reports' },
      ];
      for (const { path, figure } of screens) {
        // Everything but the session fails until "Try again".
        await page.route(/\/api\/(?!auth|client-logs)/, route => route.fulfill({
          status: 500, json: { success: false, data: null, errors: [{ code: 'COMMON.UNEXPECTED', devMessage: 'e2e' }] },
        }));
        await page.goto(path);
        const retry = page.getByRole('main').getByRole('button', { name: t('common.retry') });
        await expect(retry.first(), path).toBeVisible();
        if (figure) {
          for (const text of await page.locator(figure).allInnerTexts()) expect(text.trim(), path).toBe('—');
        }
        await page.unroute(/\/api\/(?!auth|client-logs)/);
        // Press until every part that failed is back; one press may bring back several (the inventory's figures and its table).
        await expect(async () => {
          if (await retry.count()) await retry.first().click({ timeout: 1_000 });
          expect(await retry.count(), path).toBe(0);
        }).toPass();
        // The roles come back with the list: without them nobody can be added.
        if (path === '/users') await expect(page.getByRole('button', { name: t('users.add') })).toBeVisible();
        if (figure && !['/customers', '/pricing', '/stores'].includes(path)) {
          await expect(page.locator(figure).first(), path).toContainText('0');
        }
      }
    });
  });
}
