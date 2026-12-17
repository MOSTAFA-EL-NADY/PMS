/**
 * The scan bar's quantity shortcut: `12*CODE` or `12×CODE` (spaces around the sign optional) and
 * `12x CODE` adds CODE twelve times with one lookup. The letter x needs a space after it, so a code
 * such as `2X4-PLANK` is still looked up as typed.
 */
const MULTIPLIED = /^(\d+)\s*(?:[*×]\s*|[xX]\s+)(\S.*)$/;

export interface MultipliedScan {
  /** The units asked for — not yet checked against `POS.maxScanMultiplier` (may be 0). */
  quantity: number;
  code: string;
}

/** The quantity and code of a `N*CODE` scan, or null for a plain code. */
export function parseMultipliedScan(text: string): MultipliedScan | null {
  const match = MULTIPLIED.exec(text.trim());
  if (!match) return null;
  return { quantity: Number(match[1]), code: match[2].trim() };
}
