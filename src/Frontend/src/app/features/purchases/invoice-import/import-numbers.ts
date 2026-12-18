/**
 * Numbers as suppliers write them in a file: Western or Arabic-Indic digits (٠١٢ / ۰۱۲), the Arabic
 * decimal and thousands separators (٫ ٬), "1,250.50" or "1.250,50", a currency word around it.
 * Returns null for anything that is not one number.
 */
const ARABIC_INDIC = /[\u0660-\u0669]/g;
const EXTENDED_ARABIC_INDIC = /[\u06F0-\u06F9]/g;

export function toWesternDigits(text: string): string {
  return text
    .replace(ARABIC_INDIC, d => String(d.charCodeAt(0) - 0x0660))
    .replace(EXTENDED_ARABIC_INDIC, d => String(d.charCodeAt(0) - 0x06f0));
}

export function parseFileNumber(raw: string | number | null | undefined): number | null {
  if (typeof raw === 'number') return Number.isFinite(raw) ? raw : null;
  if (raw === null || raw === undefined) return null;
  let text = toWesternDigits(raw.trim())
    .replace(/\u066B/g, '.')          // Arabic decimal separator
    .replace(/[\u066C\u2019']/g, ',') // Arabic thousands separator, apostrophe grouping
    .replace(/[\s\u00A0\u202F]/g, '');
  const negative = /^-|^\(.*\)$/.test(text);
  // Keep digits and separators; separators left at either end came from a currency ("ج.م").
  text = text.replace(/[^0-9.,]/g, '').replace(/^[.,]+|[.,]+$/g, '');
  if (!/\d/.test(text)) return null;

  const lastDot = text.lastIndexOf('.');
  const lastComma = text.lastIndexOf(',');
  if (lastDot >= 0 && lastComma >= 0) {
    // Both: the later one is the decimal separator.
    const decimal = lastDot > lastComma ? '.' : ',';
    const group = decimal === '.' ? ',' : '.';
    text = text.split(group).join('').replace(decimal, '.');
  } else if (lastComma >= 0) {
    // Only commas: groups of exactly three digits are thousands ("1,250"); one other comma is a decimal ("12,5").
    const parts = text.split(',');
    const grouping = parts.length > 1 && parts.slice(1).every(p => p.length === 3) && parts[0].length > 0 && parts[0].length <= 3;
    if (grouping) text = parts.join('');
    else if (parts.length === 2) text = parts.join('.');
    else return null;
  } else if ((text.match(/\./g) ?? []).length > 1) {
    // "1.250.000": dots as thousands.
    const parts = text.split('.');
    if (!parts.slice(1).every(p => p.length === 3)) return null;
    text = parts.join('');
  }
  if (!/^\d*\.?\d+$/.test(text)) return null;
  const value = Number(text);
  return Number.isFinite(value) ? (negative ? -value : value) : null;
}
