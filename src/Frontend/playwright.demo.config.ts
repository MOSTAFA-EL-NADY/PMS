import { defineConfig } from '@playwright/test';

/**
 * Not a test suite: seeds a demo tenant for browsing the reports (`npm run seed:reports-demo`).
 * Kept apart from playwright.config.ts so `npm run e2e` never runs it.
 */
export default defineConfig({
  testDir: './e2e/demo',
  testMatch: '*.seed.ts',
  workers: 1,
  reporter: [['list']],
  webServer: [
    {
      command: 'dotnet run --project ../Backend/PMS.Api --launch-profile https',
      url: 'https://localhost:5002/swagger/index.html',
      ignoreHTTPSErrors: true,
      reuseExistingServer: true,
      timeout: 180_000,
    },
  ],
});
