import { unzipSync, strFromU8 } from 'fflate';
import { XMLParser } from 'fast-xml-parser';

/**
 * A small .xlsx reader for the tests: sheet names, the frozen header row, right-to-left, the filter
 * range, and each cell's value and number format. Numbers formatted as dates come back as `Date`
 * (UTC, the way Excel stores them). It reads only what the report exports write.
 */

export interface XlsxCell { value: string | number | boolean | Date | null; numFmt?: string }
export interface XlsxSheet {
  name: string;
  rightToLeft: boolean;
  /** Rows frozen at the top (0 when nothing is frozen). */
  frozenRows: number;
  /** The `<pane state>`: "frozen" when rows are frozen. */
  state?: string;
  autoFilter?: string;
  /** The last row and column that hold a cell (1-based). */
  rowCount: number;
  columnCount: number;
  cell(row: number, column: number): XlsxCell;
}
export interface XlsxWorkbook { worksheets: XlsxSheet[]; properties: Record<string, string> }

const BUILT_IN_FORMATS: Record<number, string> = {
  0: 'General', 1: '0', 2: '0.00', 3: '#,##0', 4: '#,##0.00', 9: '0%', 10: '0.00%', 14: 'mm-dd-yy',
  15: 'd-mmm-yy', 16: 'd-mmm', 17: 'mmm-yy', 18: 'h:mm AM/PM', 19: 'h:mm:ss AM/PM', 20: 'h:mm', 21: 'h:mm:ss', 22: 'm/d/yy h:mm', 49: '@',
};

const parser = new XMLParser({
  ignoreAttributes: false, attributeNamePrefix: '', parseTagValue: false, parseAttributeValue: false, trimValues: false,
  isArray: name => ['sheet', 'Relationship', 'si', 'r', 'numFmt', 'xf', 'row', 'c'].includes(name),
});

const list = <T>(value: T | T[] | undefined): T[] => (value === undefined ? [] : Array.isArray(value) ? value : [value]);
const text = (node: unknown): string =>
  node === undefined || node === null ? '' : typeof node === 'object' ? String((node as { '#text'?: unknown })['#text'] ?? '') : String(node);

/** True for a number format that shows a date or a time ("yyyy-mm-dd", "hh:mm"), not for "#,##0" or "0.0%". */
function isDateFormat(format: string | undefined): boolean {
  if (!format) return false;
  const bare = format.replace(/"[^"]*"/g, '').replace(/\[[^\]]*\]/g, '');
  return /[ymdhs]/i.test(bare) && !/[#0]/.test(bare);
}

/** "B12" → [12, 2]. */
function address(ref: string): [number, number] {
  const [, letters, digits] = /^([A-Z]+)(\d+)$/.exec(ref)!;
  const column = [...letters].reduce((n, ch) => n * 26 + ch.charCodeAt(0) - 64, 0);
  return [Number(digits), column];
}

export function readXlsx(bytes: Uint8Array): XlsxWorkbook {
  const files = unzipSync(bytes);
  const xml = (path: string) => (files[path] ? parser.parse(strFromU8(files[path])) : undefined);

  const shared = list(xml('xl/sharedStrings.xml')?.sst?.si).map((si: { t?: unknown; r?: { t?: unknown }[] }) =>
    si.t !== undefined ? text(si.t) : list(si.r).map(r => text(r.t)).join(''));

  const styles = xml('xl/styles.xml')?.styleSheet;
  const custom = new Map<number, string>(list(styles?.numFmts?.numFmt).map((f: { numFmtId: string; formatCode: string }) =>
    [Number(f.numFmtId), f.formatCode]));
  const cellFormats = list(styles?.cellXfs?.xf).map((xf: { numFmtId?: string }) => {
    const id = Number(xf.numFmtId ?? 0);
    return custom.get(id) ?? BUILT_IN_FORMATS[id];
  });

  const rels = new Map<string, string>(list(xml('xl/_rels/workbook.xml.rels')?.Relationships?.Relationship)
    .map((r: { Id: string; Target: string }) => [r.Id, r.Target]));

  const worksheets = list(xml('xl/workbook.xml')?.workbook?.sheets?.sheet).map((entry: Record<string, string>) => {
    const target = rels.get(entry['r:id'])!.replace(/^\/?(xl\/)?/, '');
    const ws = xml(`xl/${target}`)?.worksheet;
    const view = list(ws?.sheetViews?.sheetView)[0] as { rightToLeft?: string; pane?: { ySplit?: string; state?: string } } | undefined;
    const cells = new Map<string, XlsxCell>();
    let rowCount = 0;
    let columnCount = 0;

    for (const row of list(ws?.sheetData?.row) as { c?: Record<string, unknown>[] }[]) {
      for (const c of list(row.c)) {
        const [r, col] = address(String(c['r']));
        const numFmt = cellFormats[Number(c['s'] ?? 0)];
        const type = String(c['t'] ?? 'n');
        const raw = type === 'inlineStr' ? text((c['is'] as { t?: unknown })?.t) : text(c['v']);
        let value: XlsxCell['value'];
        if (type === 's') value = shared[Number(raw)];
        else if (type === 'str' || type === 'inlineStr') value = raw;
        else if (type === 'b') value = raw === '1';
        else if (raw === '') value = null;
        else if (isDateFormat(numFmt)) value = new Date(Math.round((Number(raw) - 25569) * 86_400_000));
        else value = Number(raw);
        if (value === null || value === '') continue;
        cells.set(`${r}:${col}`, { value, numFmt });
        rowCount = Math.max(rowCount, r);
        columnCount = Math.max(columnCount, col);
      }
    }

    const sheet: XlsxSheet = {
      name: entry['name'],
      rightToLeft: view?.rightToLeft === '1' || view?.rightToLeft === 'true',
      frozenRows: Number(view?.pane?.ySplit ?? 0),
      state: view?.pane?.state,
      autoFilter: ws?.autoFilter?.ref,
      rowCount,
      columnCount,
      cell: (row, column) => cells.get(`${row}:${column}`) ?? { value: null },
    };
    return sheet;
  });

  const core = xml('docProps/core.xml')?.['cp:coreProperties'] ?? {};
  const properties: Record<string, string> = {};
  for (const [key, node] of Object.entries(core)) if (!key.includes('xmlns')) properties[key.replace(/^\w+:/, '')] = text(node);

  return { worksheets, properties };
}
