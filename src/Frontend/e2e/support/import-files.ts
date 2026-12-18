import writeXlsxFile from 'write-excel-file/universal-single-thread';
import type { Sheet } from 'write-excel-file/universal';
import type { XlsxWriter } from '../../src/app/features/reports/export/excel-export';

/**
 * Supplier invoice files for the import tests, made in Node: an .xlsx (cells typed as text or
 * numbers, like Excel saves them) and a CSV in Windows-1256, the encoding Excel on an Arabic
 * Windows uses for "CSV". Node can decode that code page but not encode it, so the encoder is the
 * decoder's table turned around.
 */

let table: Map<string, number> | null = null;

export function encodeWindows1256(text: string): Buffer {
  if (!table) {
    table = new Map();
    const decoder = new TextDecoder('windows-1256');
    for (let b = 0; b < 256; b++) table.set(decoder.decode(new Uint8Array([b])), b);
  }
  return Buffer.from([...text].map(ch => {
    const byte = table!.get(ch);
    if (byte === undefined) throw new Error(`"${ch}" has no Windows-1256 byte`);
    return byte;
  }));
}

export type Cell = string | number | null;

export async function xlsxFile(rows: Cell[][], sheet = 'فاتورة'): Promise<Buffer> {
  const write = writeXlsxFile as unknown as XlsxWriter;
  const sheets: Sheet<unknown>[] = [{
    sheet,
    data: rows.map(r => r.map(v => (v === null ? null : typeof v === 'number' ? { value: v, type: Number } : { value: v, type: String }))),
  }];
  return Buffer.from(await write(sheets).toArrayBuffer());
}

export const XLSX_TYPE = 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet';
