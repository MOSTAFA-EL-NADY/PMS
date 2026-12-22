import { ElectronApplication, Page, _electron as electron, expect, test } from '@playwright/test';
import { mkdtempSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';

/**
 * The real desktop app, as installed: PMS.exe starts its API and its own PostgreSQL, the window
 * shows first-run setup, the owner sets up a shop and makes a backup, and after closing and
 * opening again the shop is still there. The window can't reach the internet.
 */
const exe = process.env['PMS_DESKTOP_EXE'] ?? resolve(__dirname, '..', '..', '..', 'build', 'desktop', 'installer', 'win-unpacked', 'PMS.exe');
const dataRoot = mkdtempSync(join(tmpdir(), 'pms-smoke-'));
const owner = { email: 'owner@smoke.test', password: 'Smoke-pass-1' };

async function launch(): Promise<{ app: ElectronApplication; page: Page }> {
  const app = await electron.launch({ executablePath: exe, env: { ...process.env, PMS_DESKTOP_DATA_ROOT: dataRoot }, timeout: 300_000 });
  // The first window is the splash screen; the app's window loads http://127.0.0.1.
  const deadline = Date.now() + 300_000;
  while (Date.now() < deadline) {
    const page = app.windows().find(w => w.url().startsWith('http://127.0.0.1'));
    if (page) {
      await page.waitForLoadState('domcontentloaded');
      return { app, page };
    }
    await new Promise(r => setTimeout(r, 500));
  }
  throw new Error('The PMS window never opened.');
}

test('first run, a backup, and the data still there after reopening', async () => {
  let { app, page } = await launch();
  await expect(page).toHaveURL(/\/setup$/);
  await page.getByTestId('setup-new').click();
  await page.locator('#org').fill('Smoke shop');
  await page.locator('#email').fill(owner.email);
  await page.locator('#password').fill(owner.password);
  await page.locator('button[type=submit]').click();
  await expect(page.getByTestId('recovery-key')).toHaveText(/^([A-Z0-9]{4}-){7}[A-Z0-9]{4}$/);
  await page.getByTestId('recovery-key-kept').check();
  await page.getByRole('button', { name: 'Continue' }).click();
  await expect(page).toHaveURL(/\/dashboard$/);

  // The bridge is there, and the window reaches nothing outside this PC.
  expect(await page.evaluate(() => typeof window.pmsDesktop?.listPrinters)).toBe('function');
  expect(await page.evaluate(() => fetch('https://example.com/').then(() => 'reached', () => 'blocked'))).toBe('blocked');

  await page.goto(page.url().replace(/\/dashboard$/, '/settings'));
  await page.getByRole('button', { name: 'Backups' }).click();
  await page.getByTestId('back-up-now').click();
  await expect(page.getByTestId('backup-row')).toHaveCount(1);
  await app.close();

  ({ app, page } = await launch());
  await expect(page).toHaveURL(/\/login$/);
  await page.locator('#email').fill(owner.email);
  await page.locator('#password').fill(owner.password);
  await page.locator('button[type=submit]').click();
  await expect(page).toHaveURL(/\/dashboard$/);
  await app.close();
});

declare global {
  interface Window { pmsDesktop?: { listPrinters: () => Promise<unknown> } }
}
