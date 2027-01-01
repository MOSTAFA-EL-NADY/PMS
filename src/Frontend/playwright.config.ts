import { defineConfig, devices } from '@playwright/test';

/**
 * End-to-end suite: localization audit of every screen + the implemented features.
 * Needs PostgreSQL running (the API applies migrations on startup in Development).
 * Starts the API and the Angular dev server unless they're already running.
 *
 *   npm run e2e            # headless
 *   npm run e2e -- --ui    # interactive
 */
export default defineConfig({
  testDir: './e2e',
  // The desktop edition's specs run against the desktop build (playwright.desktop.config.ts) and
  // the admin panel's against the admin app (playwright.admin.config.ts).
  testIgnore: ['desktop/**', 'admin/**'],
  // Specs share a dev database and build on each other's tenants only within a file.
  fullyParallel: false,
  workers: 1,
  // CI starts the API and dev server cold; one retry absorbs first-load timing, and the report
  // still marks the test "flaky" so it stays visible.
  retries: process.env['CI'] ? 1 : 0,
  timeout: 90_000,
  expect: { timeout: 10_000 },
  reporter: [['list'], ['html', { open: 'never', outputFolder: 'e2e-report' }]],
  use: {
    baseURL: 'http://localhost:4200',
    ignoreHTTPSErrors: true,
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    { name: 'chromium', use: { ...devices['Desktop Chrome'], viewport: { width: 1440, height: 900 } } },
  ],
  webServer: [
    {
      command: 'dotnet run --project ../Backend/PMS.Api --launch-profile https',
      url: 'https://localhost:5002/swagger/index.html',
      ignoreHTTPSErrors: true,
      reuseExistingServer: true,
      timeout: 180_000,
    },
    {
      command: 'npm start',
      url: 'http://localhost:4200',
      reuseExistingServer: true,
      timeout: 180_000,
      // On CI, show the dev server's log (re-bundling, reloads, build errors) next to the test output.
      stdout: process.env['CI'] ? 'pipe' : 'ignore',
    },
  ],
});
