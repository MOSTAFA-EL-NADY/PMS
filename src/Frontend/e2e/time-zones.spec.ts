import { APIRequestContext, Page, expect, test } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { apiContext, registerTenant, seedCatalog, signInWithStorage } from './support/api';
import { LANGS, Lang, tr } from './support/i18n';
import { findUntranslated, watchConsole } from './support/scanner';
import { startOfDayIn, todayIn } from '../src/app/core/time/zoned-date';

/**
 * Time zones of the business and of each branch, in English and Arabic: Settings → General sets
 * the main zone, a new branch starts in it and keeps its own, reports count "today" in the branch's
 * zone (the main zone for all branches), and a sale's time shows in its branch's zone. The browser
 * runs in Los Angeles on purpose: nothing may follow the computer's own zone.
 */

const BROWSER_ZONE = 'America/Los_Angeles';
const MAIN_ZONE = 'Asia/Tokyo';
const BRANCH_ZONE = 'Pacific/Kiritimati';   // UTC+14: its "today" is often tomorrow in UTC
const run = Date.now().toString(36);

test.use({ timezoneId: BROWSER_ZONE });

async function ok<T>(p: ReturnType<APIRequestContext['get']>): Promise<T> {
  const r = await p;
  if (!r.ok()) throw new Error(`request failed: ${r.status()} ${await r.text()}`);
  return ((await r.json()) as { data: T }).data;
}

/** Waits for the summary report request a click sets off and returns its `from`/`to`/`storeId`. */
async function summaryRange(page: Page, act: () => Promise<unknown>) {
  const [request] = await Promise.all([
    page.waitForRequest(r => r.url().includes('/api/report/summary?')),
    act(),
  ]);
  const url = new URL(request.url());
  return { from: url.searchParams.get('from'), to: url.searchParams.get('to'), storeId: url.searchParams.get('storeId') };
}

for (const lang of LANGS) {
  const other: Lang = lang === 'ar' ? 'en' : 'ar';
  const branchName = other === 'ar' ? `فرع الجزيرة ${run}` : `Island Branch ${run}`;

  test(`main and branch time zones decide the days and times (${lang})`, async ({ page }) => {
    test.setTimeout(180_000);
    const problems = watchConsole(page);
    const mainName = other === 'ar' ? 'الفرع الرئيسي' : 'Main Branch';
    const session = await registerTenant({ lang, storeName: mainName, timeZone: 'UTC' });
    const catalog = { category: other === 'ar' ? 'ملابس' : 'Clothes', product: other === 'ar' ? 'قميص' : 'Shirt', sku: `TZ-${run}-${lang}` };
    await seedCatalog(session, catalog);
    // Test data, in the other language on purpose: it shows as typed.
    const data = [session.user.tenantName, session.user.username, mainName, catalog.category, `${catalog.category} 2`, catalog.product, catalog.sku, branchName];
    await signInWithStorage(page, session);
    const api = await apiContext(session.token);

    // ---- Settings → General: the main zone.
    await page.goto('/settings');
    await expect(page.locator('html')).toHaveAttribute('dir', lang === 'ar' ? 'rtl' : 'ltr');
    const mainSelect = page.locator('#tenant-time-zone');
    await expect(mainSelect).toHaveValue('UTC');
    await expect(page.getByText(tr(lang, 'settings.general.timeZoneHint'))).toBeVisible();
    await mainSelect.selectOption(MAIN_ZONE);
    await page.locator('#save-time-zone').click();
    await expect(page.getByText(tr(lang, 'settings.general.timeZoneSaved'))).toBeVisible();
    expect(await findUntranslated(page, lang, { data })).toEqual([]);
    await page.reload();
    await expect(page.locator('#tenant-time-zone')).toHaveValue(MAIN_ZONE);
    expect((await ok<{ timeZone: string }>(api.get('settings/general'))).timeZone).toBe(MAIN_ZONE);

    // ---- Stores: a new branch starts in the main zone and can take its own.
    await page.goto('/stores');
    await page.getByRole('button', { name: tr(lang, 'stores.add'), exact: true }).click();
    const branchSelect = page.locator('#store-time-zone');
    await expect(branchSelect).toHaveValue(MAIN_ZONE);
    await expect(page.getByText(tr(lang, 'stores.timeZoneHint'))).toBeVisible();
    expect(await findUntranslated(page, lang, { data })).toEqual([]);
    await page.locator('#store-name').fill(branchName);
    await branchSelect.selectOption(BRANCH_ZONE);
    await page.getByRole('button', { name: tr(lang, 'stores.save'), exact: true }).click();
    const branchRow = page.locator('.data-table tbody tr', { hasText: branchName });
    await expect(branchRow).toContainText(BRANCH_ZONE);
    // The first branch kept the zone it had (UTC) when the main zone moved.
    await expect(page.locator('.data-table tbody tr', { hasNotText: branchName }).first()).toContainText('UTC');
    const stores = (await ok<{ items: { id: string; name: string; timeZone: string }[] }>(api.get('store?includeInactive=true'))).items;
    const branch = stores.find(s => s.name === branchName)!;
    const first = stores.find(s => s.name === mainName)!;
    expect(branch.timeZone).toBe(BRANCH_ZONE);

    // ---- Reports: "today" is the branch's day, or the main zone's for all branches.
    await Promise.all([page.waitForResponse(r => r.url().includes('/api/report/summary?')), page.goto('/reports')]);
    const todayPill = page.getByRole('button', { name: tr(lang, 'reports.periods.today'), exact: true });
    const all = await summaryRange(page, () => todayPill.click());
    expect(all.from).toBe(startOfDayIn(todayIn(MAIN_ZONE), MAIN_ZONE).toISOString());
    const storePicker = page.getByRole('combobox', { name: tr(lang, 'pos.store'), exact: true });
    const atBranch = await summaryRange(page, () => storePicker.selectOption(branch.id));
    expect(atBranch.storeId).toBe(branch.id);
    expect(atBranch.from).toBe(startOfDayIn(todayIn(BRANCH_ZONE), BRANCH_ZONE).toISOString());

    // ---- A sale's time shows in its branch's zone (the first branch is in UTC).
    const variant = (await ok<{ items: { variantId: string }[] }>(api.get(`inventory/stockable?storeId=${branch.id}`))).items[0];
    const sale = await ok<{ transactionDateTime: string }>(api.post('pos/checkout', {
      data: {
        id: randomUUID(), storeId: first.id,
        lines: [{ variantId: variant.variantId, quantity: 1 }],
        payments: [{ method: 'cash', amount: 120, tenderedAmount: 120 }],
      },
    }));
    await page.goto('/sales');
    const expected = await page.evaluate(({ at, locale }) => new Intl.DateTimeFormat(locale, {
      day: 'numeric', month: 'short', year: 'numeric', hour: 'numeric', minute: '2-digit', timeZone: 'UTC',
    }).format(new Date(at)), { at: sale.transactionDateTime, locale: lang === 'ar' ? 'ar-EG-u-nu-latn' : 'en-US' });
    await expect(page.locator('.sale-row').first()).toContainText(expected);

    await api.dispose();
    expect(problems).toEqual([]);
  });
}
