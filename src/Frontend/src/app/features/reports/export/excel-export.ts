import type { CellObject, Feature, Row, Sheet } from 'write-excel-file/universal';
import type { Meta } from 'write-excel-file/features';
import { EXPORT } from '../../../core/config/app-constants';
import { sheetName } from './report-export.builder';
import { CellKind, CellValue, ExportDocument, ExportSection, cellKind, cellValue } from './report-export.model';
import { wallClockIn } from '../../../core/time/zoned-date';

/**
 * Writes an {@link ExportDocument} as an .xlsx workbook: one sheet per section, each with the
 * report header, a bold frozen header row with a filter, and real number / date cells (formatted in
 * the tenant's currency). Sheets read right to left for an Arabic user.
 *
 * `buildSheets` is plain data, so it runs in Node tests; `downloadExcel` loads write-excel-file on
 * demand (its own chunk — the app's first load doesn't pay for it) and saves the file.
 */

/** The library's `writeXlsxFile` for many sheets: the browser build and the Node test build share it. */
export type XlsxWriter = (
  sheets: Sheet<unknown>[],
  options?: { features?: Feature<unknown>[] },
) => { toArrayBuffer(): Promise<ArrayBuffer> };
export type MetaFeature = (meta: Meta) => Feature<unknown>;

const HEADER_FILL = '#EDE9FE';   // light purple, readable when printed
const TITLE_SIZE = 14;

/**
 * A UTC date whose fields are an instant's wall-clock fields in `timeZone` (the computer's own
 * when left out) — Excel stores dates without a zone.
 */
function asExcelDate(instant: Date, timeZone?: string): Date {
  if (timeZone) {
    const w = wallClockIn(instant, timeZone);
    return new Date(Date.UTC(w.year, w.month - 1, w.day, w.hour, w.minute));
  }
  return new Date(Date.UTC(instant.getFullYear(), instant.getMonth(), instant.getDate(), instant.getHours(), instant.getMinutes()));
}

/** Excel value for one cell. Percentages arrive as 34.5 and become 0.345 shown as "34.5%". */
export function excelValue(value: CellValue, kind: CellKind, timeZone?: string): string | number | Date | null {
  if (value === null || value === '') return null;
  switch (kind) {
    case 'percent': return typeof value === 'number' ? value / 100 : value;
    case 'date': {
      if (typeof value !== 'string' || !/^\d{4}-\d{2}-\d{2}$/.test(value)) return value;
      const [y, m, d] = value.split('-').map(Number);
      return new Date(Date.UTC(y, m - 1, d));
    }
    case 'dateTime': return typeof value === 'string' && !isNaN(Date.parse(value)) ? asExcelDate(new Date(value), timeZone) : value;
    default: return value;
  }
}

function numberFormat(kind: CellKind, currency: string): string | undefined {
  const formats = EXPORT.numberFormat as Record<string, string>;
  return formats[kind]?.replace('{c}', currency);
}

/** One data cell: numbers and dates carry their format; text stays text. */
function dataCell(value: string | number | Date | null, format: string | undefined): CellObject | null {
  if (value === null) return null;
  if (typeof value === 'string') return { value };
  if (value instanceof Date) return { value, type: Date, format: format ?? EXPORT.numberFormat.date };
  return format ? { value, type: Number, format } : { value };
}

function buildSheet(doc: ExportDocument, section: ExportSection, used: Set<string>): Sheet<unknown> {
  const data: Row[] = [
    [{ value: doc.title, fontWeight: 'bold', fontSize: TITLE_SIZE }],
    [{ value: section.title, fontWeight: 'bold' }],
    ...doc.meta.map(m => [m.label, m.value]),
    ...doc.notes.map(note => [{ value: note, fontStyle: 'italic' as const }]),
    [],
    section.columns.map(c => ({
      value: c.header, fontWeight: 'bold' as const, backgroundColor: HEADER_FILL, bottomBorderStyle: 'thin' as const,
    })),
  ];
  const headerRow = data.length;   // 1-based row number of the header

  if (section.rows.length === 0) data.push([{ value: doc.emptyText, fontStyle: 'italic' }]);
  for (const cells of section.rows) {
    data.push(cells.map((cell, i) => {
      const kind = cellKind(cell, section.columns[i]);
      return dataCell(excelValue(cellValue(cell), kind, doc.timeZone), numberFormat(kind, doc.currency));
    }));
  }

  return {
    sheet: sheetName(section.title, used),
    data,
    columns: section.columns.map(c => ({ width: c.width })),
    stickyRowsCount: headerRow,
    rightToLeft: doc.dir === 'rtl',
    ...(section.rows.length > 0 && {
      autoFilter: { from: { row: headerRow, column: 1 }, to: { row: data.length, column: section.columns.length } },
    }),
  };
}

export function buildSheets(doc: ExportDocument): Sheet<unknown>[] {
  const used = new Set<string>();
  return doc.sections.map(section => buildSheet(doc, section, used));
}

/** The file's document properties (File → Info in Excel). */
export function workbookProperties(doc: ExportDocument, created = new Date()): Meta {
  return { title: doc.title, creator: 'PMS', language: doc.lang, created };
}

/** The .xlsx file's bytes. Takes the writer so the same code runs in the browser and in Node tests. */
export function writeWorkbook(doc: ExportDocument, write: XlsxWriter, meta: MetaFeature): Promise<ArrayBuffer> {
  return write(buildSheets(doc), { features: [meta(workbookProperties(doc))] }).toArrayBuffer();
}

/** Builds the workbook in the browser and downloads `<fileName>.xlsx`. */
export async function downloadExcel(doc: ExportDocument): Promise<void> {
  const [writer, features] = await Promise.all([import('write-excel-file/browser'), import('write-excel-file/features')]);
  const buffer = await writeWorkbook(doc, writer.default as unknown as XlsxWriter, features.meta as MetaFeature);
  const blob = new Blob([buffer], { type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet' });
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = `${doc.fileName}.xlsx`;
  document.body.appendChild(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(url));
}
