import { UI_TIMINGS } from '../../../core/config/app-constants';
import { CellKind, CellValue, ExportDocument, cellKind, cellValue } from './report-export.model';

/**
 * "PDF" export: a clean, light A4 copy of the report printed from a throwaway iframe — the user
 * picks "Save as PDF" in the print dialog. The browser lays the text out itself, so Arabic shaping
 * and right-to-left are exactly as on screen, with no PDF library or embedded fonts.
 */

/** The formatting the app uses on screen (LocaleFormatService), in the user's language. */
export interface PrintFormatter {
  money(value: number): string;
  unitMoney(value: number): string;
  count(value: number): string;
  percent(value: number): string;
  date(value: Date): string;
  dateTime(value: string): string;
}

const escapeHtml = (text: string) =>
  text.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');

export function formatCell(value: CellValue, kind: CellKind, fmt: PrintFormatter): string {
  if (value === null || value === '') return '';
  if (typeof value === 'string') {
    if (kind === 'date' && /^\d{4}-\d{2}-\d{2}$/.test(value)) {
      const [y, m, d] = value.split('-').map(Number);
      return fmt.date(new Date(y, m - 1, d));
    }
    if (kind === 'dateTime' && !isNaN(Date.parse(value))) return fmt.dateTime(value);
    return value;
  }
  switch (kind) {
    case 'money': return fmt.money(value);
    case 'unitMoney': return fmt.unitMoney(value);
    case 'percent': return fmt.percent(value);
    default: return fmt.count(value);
  }
}

const NUMERIC: CellKind[] = ['money', 'unitMoney', 'count', 'percent'];

const PRINT_CSS = `
  @page { size: A4; margin: 14mm 12mm; }
  * { box-sizing: border-box; }
  body { margin: 0; font: 11px/1.45 'Segoe UI', Tahoma, Arial, sans-serif; color: #111; background: #fff; }
  h1 { font-size: 18px; margin: 0 0 6px; }
  h2 { font-size: 13px; margin: 18px 0 6px; break-after: avoid; }
  .meta { display: grid; grid-template-columns: max-content 1fr; gap: 2px 12px; margin-bottom: 6px; }
  .meta dt { color: #555; } .meta dd { margin: 0; }
  .note { color: #555; font-style: italic; margin: 2px 0; }
  table { width: 100%; border-collapse: collapse; }
  thead { display: table-header-group; }
  tr { break-inside: avoid; }
  th { background: #ede9fe; text-align: start; font-weight: 600; }
  th, td { padding: 4px 6px; border-bottom: 1px solid #ddd; }
  td.num, th.num { text-align: end; white-space: nowrap; font-variant-numeric: tabular-nums; }
  td.data { unicode-bidi: plaintext; }
  .empty { color: #555; font-style: italic; }
`;

export function buildPrintHtml(doc: ExportDocument, fmt: PrintFormatter): string {
  const meta = doc.meta.map(m => `<dt>${escapeHtml(m.label)}</dt><dd>${escapeHtml(m.value)}</dd>`).join('');
  const notes = doc.notes.map(n => `<p class="note">${escapeHtml(n)}</p>`).join('');
  const sections = doc.sections.map(section => {
    const head = section.columns
      .map(c => `<th class="${NUMERIC.includes(c.kind) ? 'num' : ''}">${escapeHtml(c.header)}</th>`).join('');
    const body = section.rows.length === 0
      ? `<tr><td class="empty" colspan="${section.columns.length}">${escapeHtml(doc.emptyText)}</td></tr>`
      : section.rows.map(cells => '<tr>' + cells.map((cell, i) => {
          const kind = cellKind(cell, section.columns[i]);
          const css = NUMERIC.includes(kind) && typeof cellValue(cell) === 'number' ? 'num' : kind === 'data' ? 'data' : '';
          return `<td class="${css}">${escapeHtml(formatCell(cellValue(cell), kind, fmt))}</td>`;
        }).join('') + '</tr>').join('');
    return `<section><h2>${escapeHtml(section.title)}</h2><table><thead><tr>${head}</tr></thead><tbody>${body}</tbody></table></section>`;
  }).join('');

  return `<!doctype html><html lang="${doc.lang}" dir="${doc.dir}"><head><meta charset="utf-8">`
    + `<title>${escapeHtml(doc.fileName)}</title><style>${PRINT_CSS}</style></head>`
    + `<body><h1>${escapeHtml(doc.title)}</h1><dl class="meta">${meta}</dl>${notes}${sections}</body></html>`;
}

/**
 * Prints the report from a hidden iframe. Returns the iframe's document so tests can read it
 * (e2e stubs `print`); the frame removes itself after printing.
 */
export function printReport(doc: ExportDocument, fmt: PrintFormatter): Document {
  const frame = document.createElement('iframe');
  frame.setAttribute('aria-hidden', 'true');
  frame.className = 'report-print-frame';
  frame.style.cssText = 'position:fixed;width:0;height:0;border:0;inset-inline-start:-9999px';
  document.body.appendChild(frame);

  const printDoc = frame.contentDocument!;
  printDoc.open();
  printDoc.write(buildPrintHtml(doc, fmt));
  printDoc.close();

  const win = frame.contentWindow!;
  win.addEventListener('afterprint', () => frame.remove(), { once: true });
  win.focus();
  win.print();
  setTimeout(() => frame.isConnected && frame.remove(), UI_TIMINGS.printFrameCleanupMs);
  return printDoc;
}
