import { SKU_PREFIX_MAX_LENGTH } from '../../core/config/app-constants';

/**
 * SKUs built from an item's attributes — one rule for the product form, its variant generator and
 * the purchase "New item" dialog, so the same item gets the same SKU wherever it is added.
 *
 * "بنطلون ميلتون" + {Size: L, Color: كحلي} → "بنطلونميلتون-L-كحلي".
 */

/** Upper-cased, with everything but letters, marks and digits removed. Any script survives. */
export function skuToken(value: string): string {
  return (value ?? '').toLocaleUpperCase().replace(/[^\p{L}\p{M}\p{N}]/gu, '');
}

/** The root a new item's SKUs start with: its name as one token, at most SKU_PREFIX_MAX_LENGTH long. */
export function skuPrefixFromName(name: string): string {
  return skuToken(name).slice(0, SKU_PREFIX_MAX_LENGTH);
}

/**
 * The prefix (each hyphen-separated part tokenized, so "TSH-CLS" keeps its shape) followed by one
 * token per attribute value, joined with "-". Empty parts are dropped; an empty prefix gives the
 * values alone.
 */
export function buildSku(prefix: string, values: readonly string[]): string {
  const root = (prefix ?? '').split('-').map(skuToken).filter(Boolean).join('-');
  const suffix = values.map(skuToken).filter(Boolean).join('-');
  return [root, suffix].filter(Boolean).join('-');
}

/** `sku`, or `sku-2`, `sku-3`… — the first that `taken` (upper-cased SKUs) doesn't hold. */
export function uniqueSku(sku: string, taken: ReadonlySet<string>): string {
  if (!taken.has(sku.toUpperCase())) return sku;
  let n = 2;
  while (taken.has(`${sku}-${n}`.toUpperCase())) n++;
  return `${sku}-${n}`;
}
