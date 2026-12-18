/**
 * Barcode symbols drawn without any library (no licence, no CDN, works offline): EAN-13 (UPC-A as
 * EAN-13 with a leading 0) and Code 128 (set C for even-length digit runs, else set B). The
 * output is a list of bars in module units, for an SVG.
 */

export type BarcodeSymbology = 'ean13' | 'code128';

export interface EncodedBarcode {
  symbology: BarcodeSymbology;
  /** Bars as [start, width] in modules, quiet zones included in {@link width}. */
  bars: ReadonlyArray<readonly [number, number]>;
  /** Total width in modules (quiet zones included). */
  width: number;
  /** Bars that run down into the text (EAN guard bars), by index into {@link bars}. */
  guards: ReadonlySet<number>;
  /** The human-readable text under the bars. */
  text: string;
}

// ---- EAN-13 ----

const EAN_L = ['0001101', '0011001', '0010011', '0111101', '0100011', '0110001', '0101111', '0111011', '0110111', '0001011'];
const EAN_G = ['0100111', '0110011', '0011011', '0100001', '0011101', '0111001', '0000101', '0010001', '0001001', '0010111'];
const EAN_R = ['1110010', '1100110', '1101100', '1000010', '1011100', '1001110', '1010000', '1000100', '1001000', '1110100'];
/** Odd/even parity of the left six digits, chosen by the first digit. */
const EAN_PARITY = ['LLLLLL', 'LLGLGG', 'LLGGLG', 'LLGGGL', 'LGLLGG', 'LGGLLG', 'LGGGLL', 'LGLGLG', 'LGLGGL', 'LGGLGL'];
const EAN_QUIET_LEFT = 11;
const EAN_QUIET_RIGHT = 7;

/** The EAN-13 check digit of 12 digits (weights 1, 3, 1, 3… from the left) — mirrors `Ean13.CheckDigit`. */
export function ean13CheckDigit(twelve: string): number {
  let sum = 0;
  for (let i = 0; i < 12; i++) sum += Number(twelve[i]) * (i % 2 === 0 ? 1 : 3);
  return (10 - sum % 10) % 10;
}

/** 13 digits with a correct check digit. */
export function isValidEan13(code: string): boolean {
  return /^\d{13}$/.test(code) && ean13CheckDigit(code.slice(0, 12)) === Number(code[12]);
}

function encodeEan13(code: string): EncodedBarcode {
  const first = Number(code[0]);
  const parity = EAN_PARITY[first];
  let bits = '101';
  const guardRanges: Array<[number, number]> = [[0, 3]];
  for (let i = 1; i <= 6; i++) bits += (parity[i - 1] === 'L' ? EAN_L : EAN_G)[Number(code[i])];
  guardRanges.push([bits.length, bits.length + 5]);
  bits += '01010';
  for (let i = 7; i <= 12; i++) bits += EAN_R[Number(code[i])];
  guardRanges.push([bits.length, bits.length + 3]);
  bits += '101';

  const bars: Array<readonly [number, number]> = [];
  const guards = new Set<number>();
  for (let i = 0; i < bits.length; i++) {
    if (bits[i] !== '1') continue;
    let j = i;
    while (j < bits.length && bits[j] === '1') j++;
    if (guardRanges.some(([a, b]) => i >= a && i < b)) guards.add(bars.length);
    bars.push([EAN_QUIET_LEFT + i, j - i]);
    i = j - 1;
  }
  return { symbology: 'ean13', bars, width: EAN_QUIET_LEFT + bits.length + EAN_QUIET_RIGHT, guards, text: code };
}

// ---- Code 128 ----

/** Bar/space widths of every Code 128 value (0–105), each summing to 11 modules. */
const C128 = '212222 222122 222221 121223 121322 131222 122213 122312 132212 221213 221312 231212 112232 122132 122231 113222 123122 123221 223211 221132 221231 213212 223112 312131 311222 321122 321221 312212 322112 322211 212123 212321 232121 111323 131123 131321 112313 132113 132311 211313 231113 231311 112133 112331 132131 113123 113321 133121 313121 211331 231131 213113 213311 213131 311123 311321 331121 312113 312311 332111 314111 221411 431111 111224 111422 121124 121421 141122 141221 112214 112412 122114 122411 142112 142211 241211 221114 413111 241112 134111 111242 121142 121241 114212 124112 124211 411212 421112 421211 212141 214121 412121 111143 111341 131141 114113 114311 411113 411311 113141 114131 311141 411131 211412 211214 211232'.split(' ');
const C128_STOP = '2331112';
const START_B = 104;
const START_C = 105;
const C128_QUIET = 10;
/** Printable ASCII, all Code 128 set B can carry. */
const SET_B = /^[\x20-\x7E]+$/;

function encodeCode128(text: string): EncodedBarcode | null {
  if (!SET_B.test(text)) return null;
  const values: number[] = [];
  if (/^\d+$/.test(text) && text.length % 2 === 0) {
    values.push(START_C);
    for (let i = 0; i < text.length; i += 2) values.push(Number(text.slice(i, i + 2)));
  } else {
    values.push(START_B);
    for (const ch of text) values.push(ch.charCodeAt(0) - 32);
  }
  const checksum = values.reduce((sum, v, i) => sum + v * (i === 0 ? 1 : i), 0) % 103;
  const widths = [...values, checksum].map(v => C128[v]).join('') + C128_STOP;

  const bars: Array<readonly [number, number]> = [];
  let x = C128_QUIET;
  for (let i = 0; i < widths.length; i++) {
    const w = Number(widths[i]);
    if (i % 2 === 0) bars.push([x, w]);
    x += w;
  }
  return { symbology: 'code128', bars, width: x + C128_QUIET, guards: new Set(), text };
}

/**
 * The best symbol for a code: EAN-13 for a valid EAN-13 (or UPC-A), Code 128 for any other
 * printable ASCII. Null when the code can't be drawn as bars (empty, or letters outside ASCII —
 * e.g. an Arabic SKU): the label then shows the text alone.
 */
export function encodeBarcode(raw: string | null | undefined): EncodedBarcode | null {
  const code = (raw ?? '').trim();
  if (!code) return null;
  if (isValidEan13(code)) return encodeEan13(code);
  if (/^\d{12}$/.test(code) && isValidEan13('0' + code)) return { ...encodeEan13('0' + code), text: code };
  return encodeCode128(code);
}
