import type { Workbook, Worksheet } from 'exceljs';
import { EXPORT } from '../../../core/config/app-constants';
import { sheetName } from './report-export.builder';
import { CellKind, CellValue, ExportDocument, ExportSection, cellKind, cellValue } from './report-export.model';

/**
 * Writes an {@link ExportDocument} as an .xlsx workbook: one sheet per section, each with the
 * report header, a bold frozen header row and real number / date cells (formatted in the tenant's
 * currency). Sheets read right to left for an Arabic user.
 *
 * `buildWorkbook` takes the ExcelJS constructor so it runs in Node tests too; `downloadExcel` loads
 * ExcelJS on demand (its own chunk — the app's first load doesn't pay for it) and saves the file.
 */

type WorkbookCtor = new () => Workbook;

const HEADER_FILL = 'FFEDE9FE';   // light purple, readable when printed
const TITLE_SIZE = 14;

/** A UTC date whose fields are the given local wall-clock fields — Excel stores dates without a zone. */
function asExcelDate(local: Date): Date {
  return new Date(Date.UTC(local.getFullYear(), local.getMonth(), local.getDate(), local.getHours(), local.getMinutes()));
}

/** Excel value for one cell. Percentages arrive as 34.5 and become 0.345 shown as "34.5%". */
export function excelValue(value: CellValue, kind: CellKind): string | number | Date | null {
  if (value === null || value === '') return null;
  switch (kind) {
    case 'percent': return typeof value === 'number' ? value / 100 : value;
    case 'date': {
      if (typeof value !== 'string' || !/^\d{4}-\d{2}-\d{2}$/.test(value)) return value;
      const [y, m, d] = value.split('-').map(Number);
      return new Date(Date.UTC(y, m - 1, d));
    }
    case 'dateTime': return typeof value === 'string' && !isNaN(Date.parse(value)) ? asExcelDate(new Date(value)) : value;
    default: return value;
  }
}

function numberFormat(kind: CellKind, currency: string): string | undefined {
  const formats = EXPORT.numberFormat as Record<string, string>;
  return formats[kind]?.replace('{c}', currency);
}

function addSheet(workbook: Workbook, doc: ExportDocument, section: ExportSection, used: Set<string>): Worksheet {
  const sheet = workbook.addWorksheet(sheetName(section.title, used));
  sheet.columns = section.columns.map(c => ({ width: c.width }));

  const title = sheet.addRow([doc.title]);
  title.font = { bold: true, size: TITLE_SIZE };
  sheet.addRow([section.title]).font = { bold: true };
  for (const m of doc.meta) sheet.addRow([m.label, m.value]);
  for (const note of doc.notes) sheet.addRow([note]).font = { italic: true };
  sheet.addRow([]);

  const head = sheet.addRow(section.columns.map(c => c.header));
  head.font = { bold: true };
  head.eachCell(cell => {
    cell.fill = { type: 'pattern', pattern: 'solid', fgColor: { argb: HEADER_FILL } };
    cell.border = { bottom: { style: 'thin' } };
  });
  const headerRow = head.number;

  if (section.rows.length === 0) {
    sheet.addRow([doc.emptyText]).font = { italic: true };
  }
  for (const cells of section.rows) {
    const row = sheet.addRow(cells.map((cell, i) => excelValue(cellValue(cell), cellKind(cell, section.columns[i]))));
    cells.forEach((cell, i) => {
      const kind = cellKind(cell, section.columns[i]);
      const format = numberFormat(kind, doc.currency);
      if (format && row.getCell(i + 1).value !== null && typeof row.getCell(i + 1).value !== 'string') {
        row.getCell(i + 1).numFmt = format;
      }
    });
  }

  sheet.views = [{ state: 'frozen', ySplit: headerRow, rightToLeft: doc.dir === 'rtl' }];
  if (section.rows.length > 0) {
    sheet.autoFilter = { from: { row: headerRow, column: 1 }, to: { row: headerRow, column: section.columns.length } };
  }
  return sheet;
}

export function buildWorkbook(doc: ExportDocument, ExcelWorkbook: WorkbookCtor): Workbook {
  const workbook = new ExcelWorkbook();
  workbook.creator = 'PMS';
  workbook.created = new Date();
  workbook.title = doc.title;
  const used = new Set<string>();
  for (const section of doc.sections) addSheet(workbook, doc, section, used);
  return workbook;
}

/** What `import('exceljs')` resolves to: the named exports, or (CommonJS bundled as-is) them under `default`. */
export type ExcelJsModule = { Workbook?: WorkbookCtor; default?: { Workbook?: WorkbookCtor } };

/** The ExcelJS `Workbook` constructor, whichever shape the bundler gave the module. */
export function excelWorkbookCtor(mod: ExcelJsModule): WorkbookCtor {
  const ctor = mod.Workbook ?? mod.default?.Workbook;
  if (!ctor) throw new Error('ExcelJS loaded without a Workbook export');
  return ctor;
}

/** Builds the workbook in the browser and downloads `<fileName>.xlsx`. */
export async function downloadExcel(doc: ExportDocument): Promise<void> {
  const ExcelWorkbook = excelWorkbookCtor(await import('exceljs') as unknown as ExcelJsModule);
  const buffer = await buildWorkbook(doc, ExcelWorkbook).xlsx.writeBuffer();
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
