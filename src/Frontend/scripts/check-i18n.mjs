// Fails (exit 1) when translations drift, in each app of this workspace:
//   1. a key exists in one language file but not the other;
//   2. a backend ErrorCodes constant that the app can receive has no `errors.*` translation.
// The shop app (public/i18n) covers every code except PLATFORM.*; the admin app
// (projects/admin/public/i18n) covers PLATFORM.* and the shared codes its API sends.
// Run with: npm run i18n:check
import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const languages = ['en', 'ar'];
const errorCodesFile = join(root, '..', 'Backend', 'PMS.SharedKernel', 'Common', 'ErrorCodes.cs');
const clientOnlyCodes = ['COMMON.NETWORK', 'COMMON.UNEXPECTED_WITH_REFERENCE'];
const platformPrefix = 'PLATFORM.';

// Codes the admin API can return besides its own PLATFORM.* codes.
const adminSharedCodes = [
  'COMMON.UNEXPECTED', 'COMMON.TOO_MANY_REQUESTS',
  'COMMON.CONCURRENCY_CONFLICT', 'COMMON.MALFORMED_REQUEST', 'COMMON.DUPLICATE',
  'AUTH.INVALID_CREDENTIALS', 'AUTH.INVALID_TOKEN', 'AUTH.USER_DISABLED', 'AUTH.SESSION_CHANGED',
  'AUTH.WRONG_PASSWORD', 'AUTH.PASSWORD_UNCHANGED', 'AUTH.USER_NOT_FOUND', 'AUTH.EMAIL_TAKEN',
  'VALIDATION.REQUIRED', 'VALIDATION.MAX_LENGTH', 'VALIDATION.MIN_LENGTH', 'VALIDATION.LENGTH_RANGE',
  'VALIDATION.EMAIL', 'VALIDATION.NOT_EQUAL', 'VALIDATION.INVALID_FORMAT', 'VALIDATION.EQUAL',
  'VALIDATION.INVALID_OPTION', 'USER.LAST_ADMIN', 'USER.NOT_FOUND',
  'VALIDATION.BETWEEN', 'VALIDATION.GREATER_THAN', 'VALIDATION.GREATER_THAN_OR_EQUAL', 'VALIDATION.LESS_THAN_OR_EQUAL',
  'VALIDATION.PRECISION',
  'SUBSCRIPTION_PAYMENT.REFERENCE_USED', 'SUBSCRIPTION_PAYMENT.ALREADY_DECIDED', 'SUBSCRIPTION_PAYMENT.NOT_FOUND',
];

const flatten = (obj, prefix = '') =>
  Object.entries(obj).flatMap(([key, value]) =>
    value !== null && typeof value === 'object' ? flatten(value, `${prefix}${key}.`) : [`${prefix}${key}`]);

const backendCodes = [...readFileSync(errorCodesFile, 'utf8').matchAll(/const string \w+ = "([A-Z_]+\.[A-Z_]+)"/g)]
  .map(m => m[1]);
const platformCodes = backendCodes.filter(c => c.startsWith(platformPrefix));
const shopCodes = backendCodes.filter(c => !c.startsWith(platformPrefix));

const missingShared = adminSharedCodes.filter(c => !backendCodes.includes(c) && !clientOnlyCodes.includes(c));

const apps = [
  { name: 'shop', folder: join(root, 'public', 'i18n'), codes: [...shopCodes, ...clientOnlyCodes] },
  { name: 'admin', folder: join(root, 'projects', 'admin', 'public', 'i18n'),
    codes: [...platformCodes, ...adminSharedCodes, ...clientOnlyCodes] },
];

const problems = missingShared.map(c => `check-i18n.mjs lists ${c} for the admin app, but ErrorCodes.cs has no such code`);
const summary = [];

for (const app of apps) {
  const keys = Object.fromEntries(languages.map(lang => [
    lang,
    new Set(flatten(JSON.parse(readFileSync(join(app.folder, `${lang}.json`), 'utf8')))),
  ]));

  for (const lang of languages) {
    for (const other of languages.filter(l => l !== lang)) {
      for (const key of keys[lang]) {
        if (!keys[other].has(key)) problems.push(`[${app.name}] ${other}.json is missing "${key}" (present in ${lang}.json)`);
      }
    }
  }

  for (const code of app.codes) {
    for (const lang of languages) {
      if (!keys[lang].has(`errors.${code}`)) problems.push(`[${app.name}] ${lang}.json has no translation for error code ${code}`);
    }
  }
  summary.push(`${app.name}: ${keys.en.size} keys per language, ${app.codes.length} error codes covered`);
}

if (problems.length) {
  console.error(`i18n check failed (${problems.length}):\n  - ${problems.join('\n  - ')}`);
  process.exit(1);
}
console.log(`i18n check passed. ${summary.join('; ')}.`);
