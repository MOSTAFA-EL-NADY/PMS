import type { Sheet } from 'write-excel-file/universal';
import { INVOICE_IMPORT } from '../../../core/config/app-constants';
import type { XlsxWriter } from '../../reports/export/excel-export';

/** Header fill of the template (the report exports' light purple). */
const HEADER_FILL = '#EDE9FE';

/**
 * The template: one sheet, a header row in the user's language that the import recognises on its
 * own, code columns stored as text (so barcodes keep their leading zeros), right-to-left in Arabic.
 */
export function templateSheet(headers: string[], sheetName: string, rightToLeft: boolean): Sheet<unknown> {
  return {
    sheet: sheetName,
    data: [headers.map(value => ({ value, fontWeight: 'bold' as const, backgroundColor: HEADER_FILL, bottomBorderStyle: 'thin' as const }))],
    columns: headers.map(() => ({ width: INVOICE_IMPORT.templateColumnWidth })),
    stickyRowsCount: 1,
    rightToLeft,
  };
}

/** Builds the template in the browser (write-excel-file loads on demand) and downloads it. */
export async function downloadTemplate(headers: string[], sheetName: string, rightToLeft: boolean): Promise<void> {
  const writer = await import('write-excel-file/browser');
  const write = writer.default as unknown as XlsxWriter;
  const buffer = await write([templateSheet(headers, sheetName, rightToLeft)]).toArrayBuffer();
  const url = URL.createObjectURL(new Blob([buffer], { type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet' }));
  const link = document.createElement('a');
  link.href = url;
  link.download = INVOICE_IMPORT.templateFileName;
  document.body.appendChild(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(url));
}
