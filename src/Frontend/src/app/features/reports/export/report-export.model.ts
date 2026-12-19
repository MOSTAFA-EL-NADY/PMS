/**
 * One export, independent of its format: the Excel and PDF writers both read this. Everything
 * shown is already in the user's language; numbers stay numbers (`kind` says how to format them).
 * Plain TypeScript (no Angular) so the builders can be tested in Node.
 */

/** How a cell is formatted. `label` = translated text; `data` = user data shown as typed. */
export type CellKind = 'label' | 'data' | 'money' | 'unitMoney' | 'count' | 'percent' | 'date' | 'dateTime';

export type CellValue = string | number | null;

/** A cell whose kind differs from its column's (e.g. the summary sheet mixes money and counts). */
export interface TypedCell {
  value: CellValue;
  kind: CellKind;
}

export type Cell = CellValue | TypedCell;

export interface ExportColumn {
  header: string;
  kind: CellKind;
  /** Excel column width in characters. */
  width: number;
}

export interface ExportSection {
  /** Section heading (PDF) and sheet name (Excel, shortened to fit). */
  title: string;
  columns: ExportColumn[];
  rows: Cell[][];
}

export interface ExportDocument {
  /** ASCII file name without extension: `report-sales-2026-11-01_2026-11-21`. */
  fileName: string;
  title: string;
  /** Label / value lines under the title: period, store, organization, created at… */
  meta: { label: string; value: string }[];
  /** Footnotes (e.g. "amounts exclude tax"). */
  notes: string[];
  sections: ExportSection[];
  /** Shown for a section without rows. */
  emptyText: string;
  lang: string;
  dir: 'ltr' | 'rtl';
  currency: string;
  /** Zone times are written in (Excel keeps wall-clock times); the computer's own when left out. */
  timeZone?: string;
}

export function isTyped(cell: Cell): cell is TypedCell {
  return cell !== null && typeof cell === 'object';
}

export const cellValue = (cell: Cell): CellValue => (isTyped(cell) ? cell.value : cell);
export const cellKind = (cell: Cell, column: ExportColumn): CellKind => (isTyped(cell) ? cell.kind : column.kind);
