import { APIRequestContext, Locator, expect, test } from '@playwright/test';
import { randomUUID } from 'node:crypto';
import { apiContext, registerTenant, signInWithStorage } from './support/api';
import { Lang, tr } from './support/i18n';
import { watchConsole } from './support/scanner';

/**
 * The sales trend chart (<app-trend-chart>) on the dashboard and the sales report, in both
 * languages, on a desktop and a phone: day labels never overlap and stay inside the chart, the
 * baseline and the "no sales" stubs are drawn, and hovering, tapping or using the keyboard shows the
 * right day and amount.
 */

const run = Date.now().toString(36);
const SIZES = { desktop: { width: 1440, height: 900 }, phone: { width: 390, height: 844 } } as const;

async function ok<T>(p: ReturnType<APIRequestContext['get']>): Promise<T> {
  const r = await p;
  if (!r.ok()) throw new Error(`seed failed: ${r.status()} ${await r.text()}`);
  return ((await r.json()) as { data: T }).data;
}

/** Day labels: none overlapping another, all within the plot's inline extent. */
async function expectLabelsFit(chart: Locator): Promise<void> {
  const result = await chart.evaluate(el => {
    const plot = el.querySelector('.trend-plot')!.getBoundingClientRect();
    const boxes = [...el.querySelectorAll('.chart-label')].map(l => l.getBoundingClientRect())
      .sort((a, b) => a.left - b.left);
    return {
      count: boxes.length,
      overlaps: boxes.slice(1).filter((b, i) => b.left < boxes[i].right).length,
      outside: boxes.filter(b => b.left < plot.left - 0.5 || b.right > plot.right + 0.5).length,
    };
  });
  expect(result.count).toBeGreaterThan(0);
  expect(result.overlaps).toBe(0);
  expect(result.outside).toBe(0);
}


for (const lang of ['ar', 'en'] as const satisfies readonly Lang[]) {
  const t = (key: string, params?: Record<string, string | number>) => tr(lang, key, params);

  for (const [size, viewport] of Object.entries(SIZES)) {
    test(`sales trend chart reads cleanly (${lang}, ${size})`, async ({ page }) => {
      await page.setViewportSize(viewport);
      const problems = watchConsole(page);
      const session = await registerTenant({ lang, organizationName: `رسم ${run} ${lang} ${size}` });
      const api = await apiContext(session.token);
      await ok(api.post('category', { data: { name: 'ملابس' } }));
      await ok(api.post('product', { data: { name: 'قميص قطن', category: 'ملابس', sku: `CHT-${run}-${lang}-${size}`, price: 125, cost: 40, status: 'active' } }));
      const storeId = (await ok<{ items: { id: string }[] }>(api.get('store'))).items[0].id;
      const [variant] = (await ok<{ items: { variantId: string }[] }>(api.get(`inventory/stockable?storeId=${storeId}`))).items;
      await ok(api.post('inventory/adjust', { data: { variantId: variant.variantId, storeId, quantityChange: 10, reason: 'seed' } }));
      await ok(api.post('pos/checkout', {
        data: { id: randomUUID(), storeId, lines: [{ variantId: variant.variantId, quantity: 2 }], payments: [{ method: 'card', amount: 250 }] },
      }));
      await api.dispose();
      await signInWithStorage(page, session);

      for (const [route, testId] of [['/dashboard', 'dashboard-trend'], ['/reports', 'report-trend']] as const) {
        await page.goto(route);
        const chart = page.getByTestId(testId);
        // The report opens on "this month", which on the 1st is a single day with no empty days to
        // draw: the last 7 days always hold days without sales, whatever the date.
        if (route === '/reports') {
          await expect(chart.locator('.chart-bar').first()).toBeVisible();
          await page.getByRole('button', { name: t('reports.periods.week'), exact: true }).click();
          await expect(chart.locator('.chart-bar')).toHaveCount(7);
        }
        await expect(chart.locator('.chart-bar').first()).toBeVisible();
        await expect(chart.locator('.chart-label').first()).toBeVisible();
        await expectLabelsFit(chart);

        // A baseline under the bars, gridlines above it, and every day without sales drawn as a stub.
        const plot = chart.locator('.trend-plot');
        expect(await plot.evaluate(p => parseFloat(getComputedStyle(p).borderBlockEndWidth))).toBeGreaterThan(0);
        expect(await chart.locator('.trend-grid').count()).toBeGreaterThan(1);
        const stubs = await chart.locator('.chart-bar.zero').evaluateAll(bars => bars.map(b => b.getBoundingClientRect().height));
        expect(stubs.length).toBeGreaterThan(0);
        expect(stubs.every(h => h > 0)).toBe(true);

        // Today (the newest day, the only one with sales) via pointer: its amount and one sale.
        const today = chart.locator('.chart-bar:not(.zero)');
        await expect(today).toHaveCount(1);
        if (size === 'phone') await today.click(); else await today.hover();
        const tooltip = page.locator('.trend-tip');
        await expect(tooltip).toBeVisible();
        await expect(tooltip).toContainText('250');
        await expect(tooltip).toContainText(t('reports.trendChart.sales', { count: 1 }));
        // The tooltip stays on screen.
        const tip = (await tooltip.boundingBox())!;
        expect(tip.x).toBeGreaterThanOrEqual(0);
        expect(tip.x + tip.width).toBeLessThanOrEqual(viewport.width);

        // Keyboard: one Tab stop; Home goes to the oldest day (no sales), the "back" arrow walks
        // towards it in the reading direction, End returns to today.
        await plot.focus();
        await plot.press('Home');
        await expect(tooltip).not.toContainText('250');
        await plot.press('End');
        await expect(tooltip).toContainText('250');
        await plot.press(lang === 'ar' ? 'ArrowRight' : 'ArrowLeft');
        await expect(tooltip).not.toContainText('250');
        await plot.press('Escape');
        await expect(tooltip).toBeHidden();

        // Screen readers: a summary label and a table of every day.
        await expect(plot).toHaveAttribute('aria-label', new RegExp(t('reports.trendChart.keys')));
        expect(await chart.locator('table tbody tr').count()).toBe(await chart.locator('.chart-bar').count());

        // Nothing wider than the screen.
        expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);
      }

      expect(problems).toEqual([]);
    });
  }
}
