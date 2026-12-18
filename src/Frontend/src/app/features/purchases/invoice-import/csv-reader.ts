import { toWesternDigits } from './import-numbers';

/**
 * A CSV file's text: UTF-8 (with or without a byte-order mark) when it decodes as such, otherwise
 * Windows-1256 — what Excel on an Arabic Windows saves as "CSV".
 */
export function decodeCsv(bytes: Uint8Array): string {
  try {
    return new TextDecoder('utf-8', { fatal: true, ignoreBOM: false }).decode(bytes);
  } catch {
    return new TextDecoder('windows-1256').decode(bytes);
  }
}

const DELIMITERS = [',', ';', '\t'] as const;

/** The delimiter used most often outside quotes on the first non-empty line. */
function detectDelimiter(text: string): string {
  const end = text.search(/\r?\n/);
  const line = end < 0 ? text : text.slice(0, end);
  let best: string = DELIMITERS[0];
  let bestCount = -1;
  for (const d of DELIMITERS) {
    let count = 0;
    let quoted = false;
    for (const ch of line) {
      if (ch === '"') quoted = !quoted;
      else if (ch === d && !quoted) count++;
    }
    if (count > bestCount) { best = d; bestCount = count; }
  }
  return best;
}

/**
 * RFC 4180 rows (with each one's record number in the file): quoted fields may hold the delimiter, quotes ("") and line breaks. Blank lines
 * are dropped; cells are trimmed. Stops once `maxRows + 1` rows are read (the caller reports
 * "too many rows" from that).
 */
export function parseCsv(text: string, maxRows: number): { rows: string[][]; rowNumbers: number[] } {
  const delimiter = detectDelimiter(text);
  const rows: string[][] = [];
  const rowNumbers: number[] = [];
  let record = 0;
  let row: string[] = [];
  let field = '';
  let quoted = false;

  const endRow = () => {
    row.push(field);
    field = '';
    record++;
    if (row.some(c => c.trim() !== '')) { rows.push(row.map(c => c.trim())); rowNumbers.push(record); }
    row = [];
  };

  for (let i = 0; i < text.length && rows.length <= maxRows; i++) {
    const ch = text[i];
    if (quoted) {
      if (ch === '"') {
        if (text[i + 1] === '"') { field += '"'; i++; } else quoted = false;
      } else field += ch;
    } else if (ch === '"' && field.trim() === '') {
      field = '';
      quoted = true;
    } else if (ch === delimiter) {
      row.push(field);
      field = '';
    } else if (ch === '\n' || ch === '\r') {
      if (ch === '\r' && text[i + 1] === '\n') i++;
      endRow();
    } else field += ch;
  }
  if (rows.length <= maxRows && (field !== '' || row.length)) endRow();
  return { rows, rowNumbers };
}

/** Digits a code may have been typed with (Arabic-Indic) made Western, so "٦٢٢١" finds barcode 6221. */
export function normalizeCode(code: string): string {
  return toWesternDigits(code.trim());
}
