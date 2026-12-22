import { defineConfig } from '@playwright/test';

/**
 * Smoke test of the built desktop app (Windows CI, after electron-builder): starts PMS.exe from
 * build/desktop/installer/win-unpacked with a fresh data folder and walks the first run.
 */
export default defineConfig({
  testDir: './e2e',
  workers: 1,
  timeout: 420_000,
  expect: { timeout: 30_000 },
  reporter: [['list'], ['html', { open: 'never', outputFolder: 'smoke-report' }]],
  use: { trace: 'retain-on-failure', screenshot: 'only-on-failure' },
});
