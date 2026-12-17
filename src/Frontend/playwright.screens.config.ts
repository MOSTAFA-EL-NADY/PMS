import { defineConfig, devices } from '@playwright/test';
import base from './playwright.config';

/**
 * UI review screenshots, not a test gate: replays the localization audit (every screen, dialog and
 * state, en + ar) at desktop and tablet widths and saves a full-page screenshot of each state.
 *
 *   UI_SHOTS=ui-shots npx playwright test -c playwright.screens.config.ts
 *
 * CI runs it on demand (.github/workflows/ui-screens.yml) and uploads the folder as an artifact.
 */
process.env['UI_SHOTS'] ??= 'ui-shots';

export default defineConfig({
  ...base,
  testMatch: 'localization.spec.ts',
  grep: /login and register|every screen and dialog/,
  retries: 0,
  reporter: [['list']],
  projects: [
    { name: 'desktop', use: { ...devices['Desktop Chrome'], viewport: { width: 1440, height: 900 } } },
    { name: 'tablet', use: { ...devices['Desktop Chrome'], viewport: { width: 820, height: 1180 } } },
  ],
});
