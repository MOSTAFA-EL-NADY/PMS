import { test } from '@playwright/test';
import { writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { seedReportData } from '../support/report-data';

/**
 * Creates a tenant you can sign in to, holding the same heavy data set the @heavy reports spec
 * uses: 72 items in 30 categories, 3 stores, thousands of sales over the last 90 days, today's
 * sales, voids, returns and a cost change. Run with `npm run seed:reports-demo` (the API must be
 * able to start or already run). Each run makes a NEW tenant.
 *
 * The sign-in details go to `reports-demo.local.json` next to package.json — throwaway local test
 * credentials, git-ignored, never printed. Sales count: REPORT_DEMO_SALES (default 5,000).
 */

const SALES = Number(process.env['REPORT_DEMO_SALES'] ?? 5_000);
const OUTPUT = join(__dirname, '..', '..', 'reports-demo.local.json');

test('seed a reports demo tenant', async () => {
  test.setTimeout(30 * 60_000);
  const createdAt = new Date().toISOString();
  const ds = await seedReportData({ historySales: SALES, organizationName: `Reports Demo ${createdAt.slice(0, 10)}` });

  writeFileSync(OUTPUT, JSON.stringify({
    note: 'Local test tenant created by npm run seed:reports-demo. Throwaway credentials - do not reuse.',
    appUrl: 'http://localhost:4200',
    email: ds.session.email,
    password: ds.session.password,
    organization: ds.session.user.tenantName,
    createdAt,
    sales: ds.sales.length,
    voided: ds.sales.filter(s => s.voided).length,
    returns: ds.returns.length,
    stores: ['Store A', 'Store B', 'Store C (stock only)'],
    timeZoneOfTestData: 'Days were laid out for Asia/Tokyo; any time zone works for browsing.',
  }, null, 2) + '\n', 'utf8');

  console.log(`Reports demo tenant ready (${ds.sales.length} sales). Sign-in details: ${OUTPUT}`);
});
