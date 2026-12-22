import { ElectronApplication, Page, _electron as electron, expect, test } from '@playwright/test';
import { existsSync, mkdtempSync, readFileSync, readdirSync, statSync } from 'node:fs';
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

/** The last lines of every log in the data folder, for a failure's message: the API's and PostgreSQL's. */
function logTails(): string {
  const out: string[] = [];
  const walk = (folder: string) => {
    if (!existsSync(folder)) return;
    for (const name of readdirSync(folder)) {
      const full = join(folder, name);
      if (statSync(full).isDirectory()) walk(full);
      else if (/\.(json|log|txt)$/i.test(name)) out.push(`--- ${full}\n` + readFileSync(full, 'utf8').split(/\r?\n/).slice(-40).join('\n'));
    }
  };
  walk(join(dataRoot, 'logs'));
  walk(join(dataRoot, 'pgdata', 'log'));
  for (const name of ['postgres.log', 'pgdata.log']) {
    const file = join(dataRoot, name);
    if (existsSync(file)) out.push(`--- ${file}\n` + readFileSync(file, 'utf8').split(/\r?\n/).slice(-40).join('\n'));
  }
  return out.join('\n') || '(no log files)';
}

async function launch(): Promise<{ app: ElectronApplication; page: Page }> {
  const app = await electron.launch({ executablePath: exe, env: { ...process.env, PMS_DESKTOP_DATA_ROOT: dataRoot, PMS_DESKTOP_NO_DIALOGS: '1' }, timeout: 300_000 });
  const output: string[] = [];
  app.process().stdout?.on('data', chunk => output.push(String(chunk)));
  app.process().stderr?.on('data', chunk => output.push(String(chunk)));
  let exited = false;
  app.process().once('exit', () => { exited = true; });
  // The first window is the splash screen; the app's window loads http://127.0.0.1.
  const deadline = Date.now() + 300_000;
  while (Date.now() < deadline && !exited) {
    const page = app.windows().find(w => w.url().startsWith('http://127.0.0.1'));
    if (page) {
      await page.waitForLoadState('domcontentloaded');
      return { app, page };
    }
    await new Promise(r => setTimeout(r, 500));
  }
  const windows = exited ? '(the app exited)' : app.windows().map(w => w.url()).join(', ');
  throw new Error(`The PMS window never opened. Windows: ${windows}\nApp output:\n${output.join('').slice(-4000)}\nLogs:\n${logTails()}`);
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
