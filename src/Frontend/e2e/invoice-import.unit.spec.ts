import { expect, test } from '@playwright/test';
import writeXlsxFile from 'write-excel-file/universal-single-thread';
import { decodeCsv, parseCsv } from '../src/app/features/purchases/invoice-import/csv-reader';
import { parseFileNumber } from '../src/app/features/purchases/invoice-import/import-numbers';
import {
  EMPTY_MAP, FileRow, ReviewRow, assignItem, buildRows, costConflicts, guessColumns, importResult, mapProblem, pendingCount,
  rowCodes, rowStatus, toReviewRows,
} from '../src/app/features/purchases/invoice-import/import-rows';
import { templateSheet } from '../src/app/features/purchases/invoice-import/import-template';
import type { XlsxWriter } from '../src/app/features/reports/export/excel-export';
import type { PurchasableVariant } from '../src/app/core/models/purchasing.models';
import { encodeWindows1256 } from './support/import-files';
import { readXlsx } from './support/read-xlsx';

/**
 * Unit tests for the invoice import's pure parts, run by the Playwright runner in Node: numbers as
 * suppliers write them, CSV in UTF-8 or Windows-1256, guessing columns from English or Arabic
 * headers, building rows, cost conflicts, the lines and codes handed to the editor, the template.
 * (The .xlsx reader needs the browser's DOMParser: purchase-invoice-import.spec.ts covers it.)
 */

const LIMITS = { maxQuantity: 100_000, costScale: 4, maxCodeLength: 50 };
const item = (id: string, name = id, cost = 10): PurchasableVariant =>
  ({ variantId: id, productName: name, sku: `SKU-${id}`, barcode: null, costPrice: cost, sellingPrice: cost * 2 });

test.describe('numbers in a file', () => {
  test('Western and Arabic-Indic digits, Arabic separators, thousands and decimals', () => {
    expect(parseFileNumber('12')).toBe(12);
    expect(parseFileNumber(' ١٢ ')).toBe(12);
    expect(parseFileNumber('۱۲')).toBe(12);
    expect(parseFileNumber('٣٢٫٥')).toBe(32.5);
    expect(parseFileNumber('١٬٢٥٠٫٧٥')).toBe(1250.75);
    expect(parseFileNumber('1,250.50')).toBe(1250.5);
    expect(parseFileNumber('1.250,50')).toBe(1250.5);
    expect(parseFileNumber('1,250')).toBe(1250);
    expect(parseFileNumber('12,5')).toBe(12.5);
    expect(parseFileNumber('1.250.000')).toBe(1250000);
    expect(parseFileNumber('55.00 ج.م')).toBe(55);
    expect(parseFileNumber('EGP 7')).toBe(7);
    expect(parseFileNumber(55.5)).toBe(55.5);
    expect(parseFileNumber('-3')).toBe(-3);
  });

  test('anything that is not one number is null', () => {
    for (const bad of ['', 'abc', '—', '1,2,3', '1.2.3', null, undefined, Number.NaN]) expect(parseFileNumber(bad as never)).toBeNull();
  });
});

test.describe('CSV', () => {
  test('UTF-8 with a byte-order mark, and Windows-1256 from Excel on Arabic Windows', () => {
    // Windows-1256 has no Arabic-Indic digits: Arabic Excel writes Western ones to CSV.
    const text = 'كود المورد;الكمية;التكلفة\r\nق-1;5;32.5\r\n';
    const utf8 = new Uint8Array([0xef, 0xbb, 0xbf, ...new TextEncoder().encode(text)]);
    expect(decodeCsv(utf8)).toBe(text);
    const cp1256 = new Uint8Array(encodeWindows1256(text));
    expect(() => new TextDecoder('utf-8', { fatal: true }).decode(cp1256)).toThrow();
    expect(decodeCsv(cp1256)).toBe(text);
  });

  test('delimiter detected; quotes hold delimiters, quotes and line breaks; blank lines dropped with numbering kept', () => {
    const { rows, rowNumbers } = parseCsv('code;name;qty\nA-1;"شاي; أخضر ""ممتاز""";3\n\n"B-2";"two\nlines";4', 10);
    expect(rows).toEqual([['code', 'name', 'qty'], ['A-1', 'شاي; أخضر "ممتاز"', '3'], ['B-2', 'two\nlines', '4']]);
    expect(rowNumbers).toEqual([1, 2, 4]);
    expect(parseCsv('a\tb\n1\t2', 10).rows).toEqual([['a', 'b'], ['1', '2']]);
    expect(parseCsv('a,b\r\n1,2\r\n', 10).rows).toEqual([['a', 'b'], ['1', '2']]);
  });

  test('reading stops past the limit, so the caller can say "too many rows"', () => {
    const text = Array.from({ length: 50 }, (_, i) => `r${i},1`).join('\n');
    expect(parseCsv(text, 10).rows.length).toBe(11);
  });
});

test.describe('columns', () => {
  test('English headers', () => {
    expect(guessColumns(['Item code', 'Description', 'Barcode', 'Qty', 'Unit price', 'Total'])).toEqual({
      supplierCode: 0, name: 1, barcode: 2, quantity: 3, unitCost: 4, sku: -1,
    });
  });

  test('Arabic headers, with letter variants and diacritics', () => {
    expect(guessColumns(['كود الصنف', 'اسم الصنف', 'الكمیة', 'الكميّة', 'تكلفة الوحدة', 'SKU'])).toMatchObject({
      supplierCode: 0, name: 1, quantity: 2, unitCost: 4, sku: 5,
    });
    expect(guessColumns(['الباركود', 'البيان', 'العدد', 'السعر'])).toMatchObject({ barcode: 0, name: 1, quantity: 2, unitCost: 3 });
  });

  test('what a column choice still needs', () => {
    expect(mapProblem({ ...EMPTY_MAP, barcode: 0 })).toBe('purchases.import.errors.requiredColumns');
    expect(mapProblem({ ...EMPTY_MAP, quantity: 1, unitCost: 2 })).toBe('purchases.import.errors.codeColumn');
    expect(mapProblem({ ...EMPTY_MAP, sku: 0, quantity: 0, unitCost: 2 })).toBe('purchases.import.errors.columnTwice');
    expect(mapProblem({ ...EMPTY_MAP, sku: 0, quantity: 1, unitCost: 2 })).toBeNull();
  });
});

test.describe('rows', () => {
  const map = { ...EMPTY_MAP, supplierCode: 0, barcode: 1, name: 2, quantity: 3, unitCost: 4 };
  const table = [
    ['code', 'barcode', 'name', 'qty', 'cost'],
    [' ق-١ ', '٦٢٢١٠٣١٤٩٠٠١٧', 'شاي', '٥', '٣٢٫٥'],
    ['', '', 'nameless', '1.5', '2'],
    ['X', '', '', '2', 'free'],
    ['Y', '', '', '0', '1'],
    ['Z', '', '', '3', '1.123456'],
  ];
  const rows = buildRows(table, [1, 2, 3, 5, 6, 7], map, true, LIMITS);

  test('read through the column choice: codes trimmed with Western digits, numbers checked', () => {
    expect(rows[0]).toEqual({ rowNumber: 2, supplierCode: 'ق-1', barcode: '6221031490017', sku: '', name: 'شاي', quantity: 5, unitCost: 32.5, problem: null });
    expect(rows.map(r => r.rowNumber)).toEqual([2, 3, 5, 6, 7]);
    expect(rows.map(r => r.problem)).toEqual([null, 'quantity', 'cost', 'quantity', null]);
    expect(rows[4].unitCost).toBe(1.1235);
  });

  test('only rows with a code are matched', () => {
    expect(rowCodes(rows[0])).toEqual({ supplierCode: 'ق-1', barcode: '6221031490017' });
    expect(rowCodes(rows[1])).toBeNull();
  });
});

test.describe('review', () => {
  const row = (rowNumber: number, quantity: number, unitCost: number, supplierCode = ''): FileRow =>
    ({ rowNumber, supplierCode, barcode: '', sku: '', name: '', quantity, unitCost, problem: null });
  const tea = item('tea', 'شاي');
  const matched = (i: PurchasableVariant) => ({ status: 'Matched' as const, matchedBy: 'Barcode' as const, item: i });

  test('an item at two costs is a conflict, weighted by units; the same cost merges quietly', () => {
    const review = toReviewRows([row(2, 10, 31), row(3, 5, 32.5), row(4, 2, 31)], [matched(tea), matched(tea), matched(tea)]);
    const [c] = costConflicts(review, new Map(), 4);
    expect(c).toMatchObject({ variantId: 'tea', costs: [31, 32.5], quantities: [12, 5], quantity: 17 });
    expect(c.average).toBe(31.4412);
    expect(rowStatus(review[0], new Set(['tea']))).toBe('duplicate');
    expect(pendingCount(review, [c], new Map())).toBe(3);
    expect(pendingCount(review, [c], new Map([['tea', 32.5]]))).toBe(0);

    const result = importResult(review, new Map([['tea', 32.5]]));
    expect(result.lines).toEqual([{ item: tea, quantity: 17, unitCost: 32.5 }]);
  });

  test('an item already on the invoice at another cost is a conflict too; at the same cost it is not', () => {
    const review = toReviewRows([row(2, 4, 30)], [matched(tea)]);
    expect(costConflicts(review, new Map([['tea', { quantity: 2, unitCost: 30 }]]), 4)).toEqual([]);
    const [c] = costConflicts(review, new Map([['tea', { quantity: 2, unitCost: 28 }]]), 4);
    expect(c).toMatchObject({ costs: [28, 30], quantities: [2, 4], quantity: 6, average: 29.3333 });
  });

  test('picking or creating an item resolves every row with the same supplier code, and its code is learned once', () => {
    let review: ReviewRow[] = toReviewRows(
      [row(2, 1, 5, 'K-9'), row(3, 2, 5, 'k-9'), row(4, 3, 5, 'Q-1'), row(5, 1, 7, 'C-1')],
      [{ status: 'NotFound' }, { status: 'NotFound' }, { status: 'NotFound' }, matched(item('cola'))]);
    expect(review.map(r => rowStatus(r, new Set()))).toEqual(['notFound', 'notFound', 'notFound', 'matched']);
    review = assignItem(review, 0, tea, 'picked');
    expect(review.map(r => r.item?.variantId ?? null)).toEqual(['tea', 'tea', null, 'cola']);
    review = assignItem(review, 2, item('new', 'بسكويت'), 'created');
    expect(rowStatus(review[2], new Set())).toBe('created');

    const result = importResult(review, new Map());
    expect(result.lines.map(l => [l.item.variantId, l.quantity])).toEqual([['tea', 3], ['new', 3], ['cola', 1]]);
    // Matched by the server (barcode) teaches nothing; picked and created rows do, each code once.
    expect(result.codes).toEqual([{ variantId: 'tea', code: 'k-9' }, { variantId: 'new', code: 'Q-1' }]);
  });

  test('skipped and invalid rows add nothing; an invalid row needs a decision until skipped', () => {
    const bad: FileRow = { ...row(2, 1, 1, 'A'), quantity: null, problem: 'quantity' };
    let review = toReviewRows([bad, row(3, 1, 1)], [matched(tea), matched(item('x'))]);
    expect(rowStatus(review[0], new Set())).toBe('invalid');
    expect(pendingCount(review, [], new Map())).toBe(1);
    review = review.map(r => r.index === 0 ? { ...r, skipped: true } : r);
    expect(rowStatus(review[0], new Set())).toBe('skipped');
    expect(pendingCount(review, [], new Map())).toBe(0);
    expect(importResult(review, new Map()).lines.map(l => l.item.variantId)).toEqual(['x']);
  });
});

test('the template: one header row the import recognises, right-to-left in Arabic', async () => {
  const headers = ['كود المورد', 'الباركود', 'SKU', 'اسم الصنف', 'الكمية', 'تكلفة الوحدة'];
  const write = writeXlsxFile as unknown as XlsxWriter;
  const bytes = new Uint8Array(await write([templateSheet(headers, 'فاتورة', true)]).toArrayBuffer());
  const book = readXlsx(bytes);
  const sheet = book.worksheets[0];
  expect(sheet.name).toBe('فاتورة');
  expect(sheet.rightToLeft).toBe(true);
  expect(sheet.frozenRows).toBe(1);
  expect(Array.from({ length: 6 }, (_, i) => sheet.cell(1, i + 1).value)).toEqual(headers);
  expect(guessColumns(headers)).toEqual({ supplierCode: 0, barcode: 1, sku: 2, name: 3, quantity: 4, unitCost: 5 });
});
