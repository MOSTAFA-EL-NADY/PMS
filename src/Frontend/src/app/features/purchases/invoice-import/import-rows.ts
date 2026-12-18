import { ImportMatchedBy, ImportRowCodes, ImportRowMatch, PurchasableVariant } from '../../../core/models/purchasing.models';
import { normalizeCode } from './csv-reader';
import { parseFileNumber } from './import-numbers';

// ---------------------------------------------------------------- columns

/** The columns an invoice file may have; quantity and unit cost are required, plus one code. */
export const IMPORT_FIELDS = ['supplierCode', 'barcode', 'sku', 'name', 'quantity', 'unitCost'] as const;
export type ImportField = typeof IMPORT_FIELDS[number];
export const CODE_FIELDS: readonly ImportField[] = ['supplierCode', 'barcode', 'sku'];
export const REQUIRED_FIELDS: readonly ImportField[] = ['quantity', 'unitCost'];

/** File column (0-based) chosen for each field; -1 = not in the file. */
export type ColumnMap = Record<ImportField, number>;

export const EMPTY_MAP: ColumnMap = { supplierCode: -1, barcode: -1, sku: -1, name: -1, quantity: -1, unitCost: -1 };

/** A header as compared: lower case, Arabic letter variants folded, no spaces or punctuation. */
export function headerKey(text: string): string {
  return text.toLowerCase()
    .replace(/[\u064B-\u0652\u0640]/g, '')   // harakat, tatweel
    .replace(/[أإآ]/g, 'ا').replace(/ة/g, 'ه').replace(/[ىی]/g, 'ي')
    .replace(/[^\p{L}\p{N}]/gu, '');
}

/**
 * Header words that name each field, in English and Arabic (already folded by `headerKey`), most
 * specific first. A field takes the first unused column whose header equals one of them, then
 * one whose header contains one.
 */
const HEADER_WORDS: Record<ImportField, string[]> = {
  supplierCode: ['suppliercode', 'vendorcode', 'supplieritemcode', 'itemcode', 'productcode', 'partnumber', 'partno', 'itemno', 'code',
    'كودالمورد', 'كودالصنف', 'رقمالصنف', 'كودالمنتج', 'الكود', 'كود'],
  barcode: ['barcode', 'ean', 'upc', 'gtin', 'الباركود', 'باركود'],
  sku: ['sku', 'stockcode', 'رمزالصنف', 'رمزالمخزون'],
  name: ['itemname', 'productname', 'name', 'description', 'item', 'product', 'اسمالصنف', 'اسمالمنتج', 'الاسم', 'الصنف', 'البيان', 'الوصف'],
  quantity: ['quantity', 'qty', 'units', 'count', 'الكميه', 'كميه', 'العدد'],
  unitCost: ['unitcost', 'cost', 'unitprice', 'price', 'rate', 'تكلفهالوحده', 'التكلفه', 'سعرالوحده', 'السعر', 'سعر'],
};

/** Guesses each field's column from the header row (English or Arabic headers). */
export function guessColumns(headers: string[]): ColumnMap {
  const keys = headers.map(headerKey);
  const map: ColumnMap = { ...EMPTY_MAP };
  const used = new Set<number>();
  // Exact matches for every field first, so "Item code" isn't taken by "item" (name) on containment.
  for (const exact of [true, false]) {
    for (const field of IMPORT_FIELDS) {
      if (map[field] >= 0) continue;
      for (const word of HEADER_WORDS[field]) {
        const index = keys.findIndex((k, i) => !used.has(i) && k !== '' && (exact ? k === word : k.includes(word)));
        if (index >= 0) { map[field] = index; used.add(index); break; }
      }
    }
  }
  return map;
}

/** The translation key of what's missing from a column choice, or null when it can be read. */
export function mapProblem(map: ColumnMap): string | null {
  if (map.quantity < 0 || map.unitCost < 0) return 'purchases.import.errors.requiredColumns';
  if (CODE_FIELDS.every(f => map[f] < 0)) return 'purchases.import.errors.codeColumn';
  const chosen = IMPORT_FIELDS.map(f => map[f]).filter(i => i >= 0);
  if (new Set(chosen).size !== chosen.length) return 'purchases.import.errors.columnTwice';
  return null;
}

// ---------------------------------------------------------------- rows

export type RowProblem = 'quantity' | 'cost';

/** One data row of the file, read through the column choice. */
export interface FileRow {
  /** The row's number in the file. */
  rowNumber: number;
  supplierCode: string;
  barcode: string;
  sku: string;
  name: string;
  quantity: number | null;
  unitCost: number | null;
  /** Why the row can't go onto the invoice as it is. */
  problem: RowProblem | null;
}

export interface RowLimits { maxQuantity: number; costScale: number; maxCodeLength: number }

/** Data rows (after the header, when there is one), each with its numbers read and checked. */
export function buildRows(table: string[][], rowNumbers: number[], map: ColumnMap, hasHeader: boolean, limits: RowLimits): FileRow[] {
  const cell = (row: string[], field: ImportField) => (map[field] >= 0 ? row[map[field]] ?? '' : '').trim();
  const code = (row: string[], field: ImportField) => normalizeCode(cell(row, field)).slice(0, limits.maxCodeLength);
  const factor = 10 ** limits.costScale;
  return table.slice(hasHeader ? 1 : 0).map((row, i) => {
    const quantity = parseFileNumber(cell(row, 'quantity'));
    const cost = parseFileNumber(cell(row, 'unitCost'));
    const unitCost = cost === null ? null : Math.round(cost * factor) / factor;
    let problem: RowProblem | null = null;
    if (quantity === null || !Number.isInteger(quantity) || quantity < 1 || quantity > limits.maxQuantity) problem = 'quantity';
    else if (unitCost === null || unitCost < 0) problem = 'cost';
    return {
      rowNumber: rowNumbers[i + (hasHeader ? 1 : 0)] ?? i + 1,
      supplierCode: code(row, 'supplierCode'),
      barcode: code(row, 'barcode'),
      sku: code(row, 'sku'),
      name: cell(row, 'name'),
      quantity, unitCost, problem,
    };
  });
}

/** What the server is asked to match for a row; null when the row has no code at all. */
export function rowCodes(row: FileRow): ImportRowCodes | null {
  const codes: ImportRowCodes = {};
  if (row.supplierCode) codes.supplierCode = row.supplierCode;
  if (row.barcode) codes.barcode = row.barcode;
  if (row.sku) codes.sku = row.sku;
  return Object.keys(codes).length ? codes : null;
}

// ---------------------------------------------------------------- review

/** How a row stands in the review; drives its chip, rail colour and filters. */
export type RowStatus = 'matched' | 'picked' | 'created' | 'notFound' | 'inactive' | 'duplicate' | 'invalid' | 'skipped';

/** A file row with what the server matched and what the user decided. */
export interface ReviewRow extends FileRow {
  /** Index in the file order (stable id for tracking). */
  index: number;
  match: ImportRowMatch | null;
  /** The item the row goes onto the invoice as: the match, or one the user picked or created. */
  item: PurchasableVariant | null;
  /** How the item was found: the server's match, the user's pick, or a new item. */
  source: ImportMatchedBy | 'picked' | 'created' | null;
  skipped: boolean;
}

export function toReviewRows(rows: FileRow[], matches: (ImportRowMatch | null)[]): ReviewRow[] {
  return rows.map((row, index) => {
    const match = matches[index] ?? null;
    const matched = match?.status === 'Matched' && match.item ? match.item : null;
    return { ...row, index, match, item: matched, source: matched ? match!.matchedBy ?? null : null, skipped: false };
  });
}

/** An item already on the invoice before the import (its quantity and cost), by variant id. */
export interface ExistingLine { quantity: number; unitCost: number }

/** One item appearing on several rows (or on a row and already on the invoice) at different costs. */
export interface CostConflict {
  variantId: string;
  productName: string;
  /** The distinct costs, in the order they first appear (the invoice's own first). */
  costs: number[];
  /** Units at each cost. */
  quantities: number[];
  /** Total units the line will have. */
  quantity: number;
  /** Cost weighted by units, at the cost scale. */
  average: number;
}

/** Rows that will go onto the invoice. */
export const isUsable = (r: ReviewRow) => !r.skipped && r.problem === null && r.item !== null;

export function costConflicts(rows: ReviewRow[], existing: Map<string, ExistingLine>, costScale: number): CostConflict[] {
  const groups = new Map<string, { name: string; costs: number[]; quantities: number[] }>();
  for (const r of rows.filter(isUsable)) {
    const id = r.item!.variantId;
    let group = groups.get(id);
    if (!group) {
      group = { name: r.item!.productName, costs: [], quantities: [] };
      const before = existing.get(id);
      if (before) { group.costs.push(before.unitCost); group.quantities.push(before.quantity); }
      groups.set(id, group);
    }
    const at = group.costs.indexOf(r.unitCost!);
    if (at >= 0) group.quantities[at] += r.quantity!;
    else { group.costs.push(r.unitCost!); group.quantities.push(r.quantity!); }
  }
  const factor = 10 ** costScale;
  return [...groups.entries()].filter(([, g]) => g.costs.length > 1).map(([variantId, g]) => {
    const quantity = g.quantities.reduce((a, b) => a + b, 0);
    const value = g.costs.reduce((sum, c, i) => sum + c * g.quantities[i], 0);
    return { variantId, productName: g.name, costs: g.costs, quantities: g.quantities, quantity, average: Math.round(value / quantity * factor) / factor };
  });
}

export function rowStatus(row: ReviewRow, conflicted: Set<string>): RowStatus {
  if (row.skipped) return 'skipped';
  if (row.problem) return 'invalid';
  if (!row.item) return row.match?.status === 'Inactive' ? 'inactive' : 'notFound';
  if (conflicted.has(row.item.variantId)) return 'duplicate';
  if (row.source === 'picked') return 'picked';
  if (row.source === 'created') return 'created';
  return 'matched';
}

/** Rows still needing a decision: no item, a bad number, or a cost conflict without a choice. */
export function pendingCount(rows: ReviewRow[], conflicts: CostConflict[], chosen: Map<string, number>): number {
  const unresolved = rows.filter(r => !r.skipped && (r.problem !== null || r.item === null)).length;
  const conflictIds = new Set(conflicts.filter(c => !chosen.has(c.variantId)).map(c => c.variantId));
  return unresolved + rows.filter(r => isUsable(r) && conflictIds.has(r.item!.variantId)).length;
}

/** A line the import adds to the invoice (merged per item), with the code to learn if any. */
export interface ImportedLine {
  item: PurchasableVariant;
  /** Units from the file (added to the line's own if the item is on the invoice already). */
  quantity: number;
  unitCost: number;
}

export interface ImportResult {
  lines: ImportedLine[];
  /** Supplier codes of rows matched by hand or created: learned when the invoice is saved. */
  codes: { variantId: string; code: string }[];
}

/**
 * The lines to add: usable rows merged per item. An item with one cost keeps it; with several,
 * the user's choice. Codes are learned from rows whose item the user picked or created.
 */
export function importResult(rows: ReviewRow[], chosen: Map<string, number>): ImportResult {
  const lines = new Map<string, ImportedLine>();
  const codes = new Map<string, { variantId: string; code: string }>();
  for (const r of rows.filter(isUsable)) {
    const id = r.item!.variantId;
    const line = lines.get(id);
    if (line) line.quantity += r.quantity!;
    else lines.set(id, { item: r.item!, quantity: r.quantity!, unitCost: r.unitCost! });
    if (r.supplierCode && (r.source === 'picked' || r.source === 'created'))
      codes.set(r.supplierCode.toLowerCase(), { variantId: id, code: r.supplierCode });
  }
  for (const [id, cost] of chosen) {
    const line = lines.get(id);
    if (line) line.unitCost = cost;
  }
  return { lines: [...lines.values()], codes: [...codes.values()] };
}

/**
 * Gives a row the item the user found or created, and every other undecided row with the same
 * supplier code the same item (the code means one item for this supplier).
 */
export function assignItem(rows: ReviewRow[], index: number, item: PurchasableVariant, source: 'picked' | 'created'): ReviewRow[] {
  const target = rows[index];
  const code = target.supplierCode.toLowerCase();
  return rows.map(r => {
    const same = r.index === index || (code !== '' && !r.item && !r.skipped && r.supplierCode.toLowerCase() === code);
    return same ? { ...r, item, source } : r;
  });
}
