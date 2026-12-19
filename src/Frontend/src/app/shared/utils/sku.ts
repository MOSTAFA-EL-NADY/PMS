import { SKU_PREFIX_MAX_LENGTH } from '../../core/config/app-constants';

/**
 * SKUs built from an item's attributes — one rule for the product form, its variant generator and
 * the purchase "New item" dialog, so the same item gets the same SKU wherever it is added.
 *
 * Every word keeps its own place, in any script, with "-" between words and between parts:
 * "بنطلون ميلتون" + {Size: L, Color: كحلي} → "بنطلون-ميلتون-L-كحلي",
 * "Cotton Shirt" + {Size: M, Color: Navy Blue} → "COTTON-SHIRT-M-NAVY-BLUE".
 * Arabic is kept as typed, not transliterated: the scanner reads the item's barcode, so the SKU only
 * has to be readable and typeable by the people who search for it.
 */

/** Between the words of a part, and between the parts of a SKU. */
export const SKU_SEPARATOR = '-';

/** Anything that isn't a letter, a mark or a digit separates words. */
const WORD_BREAK = /[^\p{L}\p{M}\p{N}]+/u;
/** Invisible format characters (direction marks, zero-width joiners) are dropped, never a break. */
const FORMAT_CHARS = /\p{Cf}/gu;

/** The upper-cased words of a value. Any script survives; spaces and punctuation only separate. */
export function skuWords(value: string): string[] {
  return (value ?? '').replace(FORMAT_CHARS, '').toLocaleUpperCase().split(WORD_BREAK).filter(Boolean);
}

/** One part of a SKU: the value's words joined with "-". "كحلي غامق" → "كحلي-غامق". */
export function skuToken(value: string): string {
  return skuWords(value).join(SKU_SEPARATOR);
}

/**
 * The same value as SKUs built before words were separated wrote it ("بنطلونميلتون"), so a SKU
 * saved then can still be taken apart into its prefix and its values.
 */
export function legacySkuToken(value: string): string {
  return skuWords(value).join('');
}

/**
 * The root a new item's SKUs start with: its name's words, as many whole words as fit in
 * SKU_PREFIX_MAX_LENGTH (a first word longer than that is cut).
 */
export function skuPrefixFromName(name: string): string {
  const [first, ...rest] = skuWords(name);
  if (!first) return '';
  let prefix = first.slice(0, SKU_PREFIX_MAX_LENGTH);
  for (const word of rest) {
    const next = `${prefix}${SKU_SEPARATOR}${word}`;
    if (next.length > SKU_PREFIX_MAX_LENGTH) break;
    prefix = next;
  }
  return prefix;
}

/**
 * The prefix followed by one part per attribute value, joined with "-". A prefix typed with
 * hyphens ("TSH-CLS") keeps its shape. Empty parts are dropped; an empty prefix gives the values alone.
 */
export function buildSku(prefix: string, values: readonly string[]): string {
  return [prefix, ...values].map(skuToken).filter(Boolean).join(SKU_SEPARATOR);
}

/** `sku`, or `sku-2`, `sku-3`… — the first that `taken` (upper-cased SKUs) doesn't hold. */
export function uniqueSku(sku: string, taken: ReadonlySet<string>): string {
  if (!taken.has(sku.toUpperCase())) return sku;
  let n = 2;
  while (taken.has(`${sku}${SKU_SEPARATOR}${n}`.toUpperCase())) n++;
  return `${sku}${SKU_SEPARATOR}${n}`;
}
