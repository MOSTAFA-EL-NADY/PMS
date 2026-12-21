import { defineConfig, devices } from '@playwright/test';
import base from './playwright.config';

/**
 * User-guide screenshots, not a test gate: e2e/user-guide.spec.ts registers a demo business per
 * language (ar, en), fills it with realistic data through the API and saves one JPEG per screen
 * state to docs/user-guide/images/<lang>/ (the names the guide pages reference).
 *
 *   npx playwright test -c playwright.guide.config.ts
 *
 * The normal e2e run skips that spec (it needs GUIDE_SHOTS, set here). CI runs it on demand
 * (.github/workflows/user-guide-screens.yml) and uploads the images as an artifact.
 */
process.env['GUIDE_SHOTS'] ??= '1';

export default defineConfig({
  ...base,
  testMatch: 'user-guide.spec.ts',
  retries: 0,
  // Seeding plus ~70 screens per language; the spec sets its own per-test limit too.
  timeout: 60 * 60_000,
  expect: { timeout: 15_000 },
  reporter: [['list'], ['html', { open: 'never', outputFolder: 'e2e-report' }]],
  projects: [
    {
      name: 'desktop',
      // A stuck step fails within seconds (the spec moves on to the next shot) instead of using up the test's time.
      use: { ...devices['Desktop Chrome'], viewport: { width: 1440, height: 900 }, reducedMotion: 'reduce', actionTimeout: 20_000, navigationTimeout: 30_000 },
    },
  ],
});
