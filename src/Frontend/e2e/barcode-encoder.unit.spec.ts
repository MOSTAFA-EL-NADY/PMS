import { expect, test } from '@playwright/test';
import { EncodedBarcode, ean13CheckDigit, encodeBarcode, isValidEan13 } from '../src/app/shared/barcode/barcode-encoder';

/**
 * Unit tests for the label barcode encoder — plain TypeScript, run by the Playwright runner in Node
 * (no browser). The expected module patterns come from python-barcode, an independent encoder.
 */

/** The bars as a 1/0 module string, without the quiet zones. */
function modules(e: EncodedBarcode): string {
  const cells = Array(e.width).fill('0');
  for (const [x, w] of e.bars) for (let i = x; i < x + w; i++) cells[i] = '1';
  return cells.join('').replace(/^0+|0+$/g, '');
}

test('EAN-13 check digits match GS1', () => {
  expect(ean13CheckDigit('400638133393')).toBe(1);
  expect(ean13CheckDigit('622123456789')).toBe(1);
  expect(ean13CheckDigit('978020137962')).toBe(4);
  expect(ean13CheckDigit('200000000001')).toBe(5);
  expect(isValidEan13('4006381333931')).toBe(true);
  expect(isValidEan13('4006381333932')).toBe(false);
  expect(isValidEan13('400638133393')).toBe(false);
});

test('a valid EAN-13 draws the standard 95-module symbol, guard bars marked', () => {
  const e = encodeBarcode('4006381333931')!;
  expect(e.symbology).toBe('ean13');
  expect(e.text).toBe('4006381333931');
  expect(modules(e)).toBe('10100011010100111010111101111010001001011001101010100001010000101000010111010010000101100110101');
  // 3 start + 2 centre + 3 end guard bars run long.
  expect(e.guards.size).toBe(6);
  // Quiet zones: 11 modules before, 7 after.
  expect(e.width).toBe(11 + 95 + 7);
});

test('an internal 200… code is an EAN-13', () => {
  expect(encodeBarcode('2000000000015')?.symbology).toBe('ean13');
});

test('a UPC-A code is drawn as its EAN-13 equivalent', () => {
  const upc = encodeBarcode('036000291452')!;
  expect(upc.symbology).toBe('ean13');
  expect(modules(upc)).toBe(modules(encodeBarcode('0036000291452')!));
});

test('anything else is Code 128: set C for even-length digits, set B for text', () => {
  const b = encodeBarcode('TEE-S')!;
  expect(b.symbology).toBe('code128');
  expect(modules(b)).toBe('110100100001101110001010001101000100011010001001101110011011101000110110110001100011101011');
  const c = encodeBarcode('123456')!;
  expect(c.symbology).toBe('code128');
  expect(modules(c)).toBe('11010011100101100111001000101100011100010110100011011101100011101011');
  // A 13-digit code with a wrong check digit is not an EAN-13.
  expect(encodeBarcode('4006381333932')?.symbology).toBe('code128');
});

test('nothing is drawn for an empty or non-ASCII code', () => {
  expect(encodeBarcode('')).toBeNull();
  expect(encodeBarcode('   ')).toBeNull();
  expect(encodeBarcode(null)).toBeNull();
  expect(encodeBarcode('قميص-1')).toBeNull();
});
