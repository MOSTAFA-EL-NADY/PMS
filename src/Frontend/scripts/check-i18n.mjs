// Fails (exit 1) when translations drift:
//   1. a key exists in one language file but not the other;
//   2. a backend ErrorCodes constant has no `errors.*` translation.
// Run with: npm run i18n:check
import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const languages = ['en', 'ar'];
const errorCodesFile = join(root, '..', 'Backend', 'PMS.SharedKernel', 'Common', 'ErrorCodes.cs');
const clientOnlyCodes = ['COMMON.NETWORK'];

const flatten = (obj, prefix = '') =>
  Object.entries(obj).flatMap(([key, value]) =>
    value !== null && typeof value === 'object' ? flatten(value, `${prefix}${key}.`) : [`${prefix}${key}`]);

const keys = Object.fromEntries(languages.map(lang => [
  lang,
  new Set(flatten(JSON.parse(readFileSync(join(root, 'public', 'i18n', `${lang}.json`), 'utf8')))),
]));

const problems = [];

for (const lang of languages) {
  for (const other of languages.filter(l => l !== lang)) {
    for (const key of keys[lang]) {
      if (!keys[other].has(key)) problems.push(`${other}.json is missing "${key}" (present in ${lang}.json)`);
    }
  }
}

const backendCodes = [...readFileSync(errorCodesFile, 'utf8').matchAll(/const string \w+ = "([A-Z_]+\.[A-Z_]+)"/g)]
  .map(m => m[1]);
for (const code of [...backendCodes, ...clientOnlyCodes]) {
  for (const lang of languages) {
    if (!keys[lang].has(`errors.${code}`)) problems.push(`${lang}.json has no translation for error code ${code}`);
  }
}

if (problems.length) {
  console.error(`i18n check failed (${problems.length}):\n  - ${problems.join('\n  - ')}`);
  process.exit(1);
}
console.log(`i18n check passed: ${keys.en.size} keys per language, ${backendCodes.length} backend error codes covered.`);
