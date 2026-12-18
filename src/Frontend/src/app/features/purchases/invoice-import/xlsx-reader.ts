import { strFromU8, unzipSync } from 'fflate';

/** Why a workbook could not be read; the dialog turns it into `purchases.import.errors.*`. */
export class WorkbookError extends Error {
  constructor(readonly reason: 'unreadable' | 'tooLarge' | 'encrypted' | 'noSheet') { super(reason); }
}

export interface Worksheet {
  /** The name of the sheet read (the workbook's first). */
  name: string;
  /** Non-empty rows' cell text by column; numbers as Excel stored them ("6221234567890", "55.5"). */
  rows: string[][];
  /** Each row's number in the file (1-based), for "row 17" in the review. */
  rowNumbers: number[];
}

const WORKBOOK = 'xl/workbook.xml';
const WORKBOOK_RELS = 'xl/_rels/workbook.xml.rels';
const SHARED_STRINGS = 'xl/sharedStrings.xml';
/** An encrypted (password-protected) workbook is an OLE file, not a zip: it starts with this. */
const OLE_SIGNATURE = [0xd0, 0xcf, 0x11, 0xe0];

function xml(bytes: Uint8Array | undefined): Document | null {
  if (!bytes) return null;
  const doc = new DOMParser().parseFromString(strFromU8(bytes), 'application/xml');
  return doc.getElementsByTagName('parsererror').length ? null : doc;
}

/** Elements by local name, whatever namespace prefix the writer used. */
const byName = (node: Document | Element, name: string) => Array.from(node.getElementsByTagNameNS('*', name));

/** "BC12" → 54 (0-based column of B C). */
function columnIndex(ref: string): number {
  let index = 0;
  for (const ch of ref) {
    const code = ch.charCodeAt(0);
    if (code < 65 || code > 90) break;
    index = index * 26 + (code - 64);
  }
  return index - 1;
}

/** A shared or inline string: its runs' text joined (rich text keeps every run). */
function stringText(node: Element): string {
  return byName(node, 't').map(t => t.textContent ?? '').join('');
}

/**
 * Reads the first worksheet of an .xlsx in the browser. Only the parts needed are unpacked, and
 * only after their declared sizes are checked against `maxUnzippedBytes`, so a zip bomb is refused
 * before it is expanded. Stops after `maxRows + 1` non-empty rows.
 */
export function readXlsx(bytes: Uint8Array, maxUnzippedBytes: number, maxRows: number): Worksheet {
  if (OLE_SIGNATURE.every((b, i) => bytes[i] === b)) throw new WorkbookError('encrypted');

  let unzippedTotal = 0;
  const wanted = (name: string) => name === WORKBOOK || name === WORKBOOK_RELS || name === SHARED_STRINGS
    || /^xl\/worksheets\/[^/]+\.xml$/.test(name);
  let files: Record<string, Uint8Array>;
  try {
    files = unzipSync(bytes, {
      filter: file => {
        if (!wanted(file.name)) return false;
        unzippedTotal += file.originalSize;
        if (unzippedTotal > maxUnzippedBytes) throw new WorkbookError('tooLarge');
        return true;
      },
    });
  } catch (e) {
    throw e instanceof WorkbookError ? e : new WorkbookError('unreadable');
  }

  const workbook = xml(files[WORKBOOK]);
  if (!workbook) throw new WorkbookError('unreadable');
  const sheet = byName(workbook, 'sheet')[0];
  if (!sheet) throw new WorkbookError('noSheet');
  const name = sheet.getAttribute('name') ?? '';
  const relId = sheet.getAttributeNS('http://schemas.openxmlformats.org/officeDocument/2006/relationships', 'id')
    ?? sheet.getAttribute('r:id');

  let path = 'xl/worksheets/sheet1.xml';
  const rels = xml(files[WORKBOOK_RELS]);
  const target = rels && byName(rels, 'Relationship').find(r => r.getAttribute('Id') === relId)?.getAttribute('Target');
  if (target) path = target.startsWith('/') ? target.slice(1) : `xl/${target.replace(/^\.\//, '')}`;
  const sheetDoc = xml(files[path]);
  if (!sheetDoc) throw new WorkbookError('noSheet');

  const sharedDoc = xml(files[SHARED_STRINGS]);
  const shared = sharedDoc ? byName(sharedDoc, 'si').map(stringText) : [];

  const rows: string[][] = [];
  const rowNumbers: number[] = [];
  let rowCount = 0;
  for (const rowNode of byName(sheetDoc, 'row')) {
    rowCount = Number(rowNode.getAttribute('r')) || rowCount + 1;
    if (rows.length > maxRows) break;
    const cells: string[] = [];
    let next = 0;
    for (const c of byName(rowNode, 'c')) {
      const ref = c.getAttribute('r');
      const col = ref ? columnIndex(ref) : next;
      next = col + 1;
      const type = c.getAttribute('t');
      const v = byName(c, 'v')[0]?.textContent ?? '';
      let value: string;
      if (type === 's') value = shared[Number(v)] ?? '';
      else if (type === 'inlineStr') value = stringText(c);
      else if (type === 'b') value = v === '1' ? 'TRUE' : 'FALSE';
      else if (type === 'e') value = '';
      else value = v;
      cells[col] = value.trim();
    }
    const filled = Array.from(cells, c => c ?? '');
    if (filled.some(c => c !== '')) { rows.push(filled); rowNumbers.push(rowCount); }
  }
  return { name, rows, rowNumbers };
}
