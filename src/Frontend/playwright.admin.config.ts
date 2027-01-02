import { defineConfig, devices } from '@playwright/test';

/**
 * The platform admin app's e2e run (docs/admin-app-plan.md): the shop API (it applies the
 * migrations in Development), the admin API on :5004, the shops' app on :4200 (what a suspended
 * shop's owner sees) and the admin app on :4300. The global setup
 * makes a fresh admin with the admin API's command line, as the owner would.
 *
 * Secrets: the same as `npm run e2e` (the shop API's user-secrets), plus the admin API's own
 * ConnectionStrings:Postgres and AdminJwt:Key (user-secrets of src/Backend/PMS.Admin.Api, or the
 * environment variables ConnectionStrings__Postgres and AdminJwt__Key on CI).
 *
 *   npm run e2e:admin
 */
export default defineConfig({
  testDir: './e2e/admin',
  fullyParallel: false,
  workers: 1,
  // The steps share one admin whose codes can't be used twice, so a retry would start over on an
  // account that already has two-step sign-in on.
  retries: 0,
  timeout: 120_000,
  expect: { timeout: 10_000 },
  globalSetup: './e2e/admin/global-setup.ts',
  reporter: [['list'], ['html', { open: 'never', outputFolder: 'e2e-admin-report' }]],
  // Apart from the shop run's test-results, which CI uploads too.
  outputDir: 'test-results-admin',
  use: {
    baseURL: 'http://localhost:4300',
    ignoreHTTPSErrors: true,
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    { name: 'chromium', use: { ...devices['Desktop Chrome'], viewport: { width: 1440, height: 900 } } },
  ],
  // Started one after the other: the shop API migrates the database before the admin API reads it.
  webServer: [
    {
      command: 'dotnet run --project ../Backend/PMS.Api --launch-profile https',
      url: 'https://localhost:5002/health',
      ignoreHTTPSErrors: true,
      reuseExistingServer: true,
      timeout: 180_000,
      stdout: process.env['CI'] ? 'pipe' : 'ignore',
    },
    {
      command: 'dotnet run --project ../Backend/PMS.Admin.Api --launch-profile https',
      url: 'https://localhost:5004/health',
      ignoreHTTPSErrors: true,
      reuseExistingServer: true,
      timeout: 180_000,
      stdout: process.env['CI'] ? 'pipe' : 'ignore',
      // The run signs in a dozen times a minute from one address; the real limit (10 a minute) is
      // checked by the admin API's integration tests.
      env: { RateLimiting__AuthPermitLimit: '10000' },
    },
    {
      // The shops' app: the admin's "suspend" is checked from the owner's side too.
      command: 'npm start',
      url: 'http://localhost:4200',
      reuseExistingServer: true,
      timeout: 180_000,
      stdout: process.env['CI'] ? 'pipe' : 'ignore',
    },
    {
      command: 'npm run start:admin',
      url: 'http://localhost:4300',
      reuseExistingServer: true,
      timeout: 180_000,
      stdout: process.env['CI'] ? 'pipe' : 'ignore',
    },
  ],
});
