import { expect, test } from '@playwright/test';
import { SKU_PREFIX_MAX_LENGTH } from '../src/app/core/config/app-constants';
import { buildSku, legacySkuToken, skuPrefixFromName, skuToken, skuWords, uniqueSku } from '../src/app/shared/utils/sku';

/**
 * Unit tests for the SKU builder — plain TypeScript, run by the Playwright runner in Node (no browser).
 * The report: an Arabic name came out as one word ("بنطلونميلتون-L-كحلي"); every word now keeps its
 * own place, in any script.
 */

test('words of a name keep a "-" between them, in Arabic and in English', () => {
  expect(skuPrefixFromName('بنطلون ميلتون')).toBe('بنطلون-ميلتون');
  expect(skuPrefixFromName('Cotton Shirt')).toBe('COTTON-SHIRT');
  expect(skuPrefixFromName('  قميص   كتان  ')).toBe('قميص-كتان');
  expect(buildSku(skuPrefixFromName('بنطلون ميلتون'), ['L', 'كحلي'])).toBe('بنطلون-ميلتون-L-كحلي');
  expect(buildSku(skuPrefixFromName('Cotton Shirt'), ['M', 'Navy Blue'])).toBe('COTTON-SHIRT-M-NAVY-BLUE');
});

test('values with several words are split too; punctuation only separates', () => {
  expect(skuToken('كحلي غامق')).toBe('كحلي-غامق');
  expect(skuToken('Eura Poster')).toBe('EURA-POSTER');
  expect(skuToken('30 ml')).toBe('30-ML');
  expect(skuToken('تيشيرت (قطن) / أبيض')).toBe('تيشيرت-قطن-أبيض');
  expect(skuWords('شاي، أخضر')).toEqual(['شاي', 'أخضر']);
  // Arabic marks and Eastern digits are letters/digits, kept as typed.
  expect(skuToken('مقاس ٤٢')).toBe('مقاس-٤٢');
  expect(skuToken('عَصير')).toBe('عَصير');
});

test('direction marks and zero-width characters never split a word', () => {
  expect(skuToken('بنطلون\u200Fميلتون')).toBe('بنطلونميلتون');
  expect(skuToken('\u200EShirt\u200B')).toBe('SHIRT');
});

test('the prefix keeps whole words up to its limit, and cuts only a first word that is too long', () => {
  const prefix = skuPrefixFromName('عصير مانجو طبيعي بدون سكر');
  expect(prefix.length).toBeLessThanOrEqual(SKU_PREFIX_MAX_LENGTH);
  expect(prefix).toBe('عصير-مانجو-طبيعي');
  expect(prefix.endsWith('-')).toBe(false);
  const long = 'A'.repeat(SKU_PREFIX_MAX_LENGTH + 5);
  expect(skuPrefixFromName(`${long} Shirt`)).toBe('A'.repeat(SKU_PREFIX_MAX_LENGTH));
  expect(skuPrefixFromName('')).toBe('');
  expect(skuPrefixFromName('— / —')).toBe('');
});

test('a typed prefix keeps its shape; empty parts drop out', () => {
  expect(buildSku('TSH-CLS', ['M', 'Red'])).toBe('TSH-CLS-M-RED');
  expect(buildSku('', ['M', 'Red'])).toBe('M-RED');
  expect(buildSku('TSH', ['', ' ', 'M'])).toBe('TSH-M');
  expect(buildSku('tsh--x', [])).toBe('TSH-X');
});

test('a SKU saved before words were separated is still recognised', () => {
  expect(legacySkuToken('بنطلون ميلتون')).toBe('بنطلونميلتون');
  expect(legacySkuToken('Eura Poster')).toBe('EURAPOSTER');
});

test('unique SKUs get -2, -3… as before', () => {
  const taken = new Set(['بنطلون-ميلتون-L', 'بنطلون-ميلتون-L-2']);
  expect(uniqueSku('بنطلون-ميلتون-L', taken)).toBe('بنطلون-ميلتون-L-3');
  expect(uniqueSku('بنطلون-ميلتون-M', taken)).toBe('بنطلون-ميلتون-M');
});
