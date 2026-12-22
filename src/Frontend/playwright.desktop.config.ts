import { defineConfig, devices } from '@playwright/test';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

/**
 * The desktop edition's e2e run: the API in `Hosting:Mode=Desktop` serves the desktop build
 * (`npm run build:desktop`) from http://127.0.0.1, with its own PostgreSQL started from
 * PMS_DESKTOP_PG_BIN (CI: the runner's PostgreSQL binaries) in a fresh data folder. The window
 * itself (Electron, printing) is tested on Windows by src/Desktop's smoke test.
 *
 *   npm run build:desktop && PMS_DESKTOP_PG_BIN=/usr/lib/postgresql/16/bin npm run e2e:desktop
 */
const port = Number(process.env['PMS_DESKTOP_PORT'] ?? 5180);
const dataRoot = process.env['PMS_DESKTOP_DATA_ROOT'] ?? join(tmpdir(), `pms-desktop-e2e-${Date.now()}`);

export default defineConfig({
  testDir: './e2e/desktop',
  fullyParallel: false,
  workers: 1,
  // No retries: the steps share one shop on one PC, so a retry would start over on a PC that is already set up.
  retries: 0,
  timeout: 120_000,
  expect: { timeout: 15_000 },
  reporter: [['list'], ['html', { open: 'never', outputFolder: 'e2e-desktop-report' }]],
  use: {
    baseURL: `http://127.0.0.1:${port}`,
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
    acceptDownloads: true,
  },
  projects: [
    { name: 'chromium', use: { ...devices['Desktop Chrome'], viewport: { width: 1440, height: 900 } } },
  ],
  webServer: {
    command: 'dotnet run --project ../Backend/PMS.Api --no-launch-profile',
    url: `http://127.0.0.1:${port}/health`,
    reuseExistingServer: false,
    timeout: 240_000,
    stdout: process.env['CI'] ? 'pipe' : 'ignore',
    env: {
      ASPNETCORE_ENVIRONMENT: 'Desktop',
      Hosting__Mode: 'Desktop',
      Desktop__Port: String(port),
      Desktop__DataRoot: dataRoot,
      Desktop__WebRoot: join(__dirname, 'dist', 'desktop', 'browser'),
      Desktop__ManagedPostgres: 'true',
      Desktop__PostgresBinPath: process.env['PMS_DESKTOP_PG_BIN'] ?? '/usr/lib/postgresql/16/bin',
      Desktop__BackupCheckMinutes: '0',
      Desktop__AppVersion: 'e2e',
    },
  },
});
