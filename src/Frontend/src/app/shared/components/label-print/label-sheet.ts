import { LABEL_PRINTING, UI_TIMINGS } from '../../../core/config/app-constants';
import { printOnDesktopPrinter } from '../../../core/desktop/printer-settings.service';

/** Where the labels go: a roll of single stickers or an A4 sheet of 24. */
export type LabelSize = 'roll' | 'a4';

const ROLL = LABEL_PRINTING.roll;
const A4 = LABEL_PRINTING.a4;

/**
 * One sticker, in real millimetres. Used both by the dialog's preview (so it shows the true size)
 * and by the print frame, so what is previewed is what prints. Black on white whatever the theme.
 */
export const LABEL_CSS = `
  .lbl {
    box-sizing: border-box; display: flex; flex-direction: column; overflow: hidden;
    background: #fff; color: #000; font-family: Arial, Tahoma, 'Segoe UI', sans-serif; line-height: 1.2;
  }
  .lbl > * { flex: none; min-inline-size: 0; }
  .lbl-roll { inline-size: ${ROLL.widthMm}mm; block-size: ${ROLL.heightMm}mm; padding: 1.2mm 2mm; }
  .lbl-a4 { inline-size: ${A4.widthMm}mm; block-size: ${A4.heightMm}mm; padding: 2mm 4mm; }
  /* Name and options: one line each, tall enough for Arabic letters that dip below the line. */
  .lbl-name { font-weight: 700; font-size: 7.5pt; line-height: 1.5; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; unicode-bidi: plaintext; }
  .lbl-attrs { font-size: 6pt; line-height: 1.45; color: #333; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; unicode-bidi: plaintext; }
  /* The bars take what is left, and never spill onto the lines around them. */
  .lbl-code { flex: 1 1 auto; min-block-size: 0; overflow: hidden; margin-block-start: 0.4mm; }
  .lbl-code app-barcode, .lbl-code svg { display: block; inline-size: 100%; block-size: 100%; }
  .lbl-nocode { display: flex; align-items: center; justify-content: center; font-size: 7pt; border: 0.2mm dashed #999; }
  /* The human-readable code: centred under the bars, left-to-right in every language; a long one wraps. */
  .lbl-digits {
    direction: ltr; unicode-bidi: isolate; text-align: center; font-size: 6pt; line-height: 1.25; letter-spacing: 0.2pt;
    white-space: normal; overflow-wrap: anywhere; word-break: break-all; font-variant-numeric: tabular-nums;
  }
  .lbl-price { font-weight: 800; font-size: 9pt; line-height: 1.2; text-align: center; white-space: nowrap; font-variant-numeric: tabular-nums; }
  .lbl-a4 .lbl-name { font-size: 10pt; }
  .lbl-a4 .lbl-attrs { font-size: 7.5pt; }
  .lbl-a4 .lbl-digits { font-size: 7.5pt; }
  .lbl-a4 .lbl-price { font-size: 13pt; }
`;

/** Page set-up for each size: one sticker per page on a roll, a 3 × 8 grid on A4. */
const PAGE_CSS: Record<LabelSize, string> = {
  roll: `
    @page { size: ${ROLL.widthMm}mm ${ROLL.heightMm}mm; margin: 0; }
    .lbl { break-after: page; }
    .lbl:last-child { break-after: auto; }
  `,
  a4: `
    @page { size: A4; margin: 0; }
    .lbl-sheet { display: grid; grid-template-columns: repeat(${A4.columns}, ${A4.widthMm}mm); grid-auto-rows: ${A4.heightMm}mm; }
    .lbl:nth-child(${A4.columns * A4.rows}n) { break-after: page; }
    .lbl { break-inside: avoid; }
  `,
};

/** How many A4 sheets `count` labels fill. */
export function sheetsFor(count: number): number {
  return Math.ceil(count / (A4.columns * A4.rows));
}

/**
 * Prints the labels on their own: the rendered sheet is copied into a throwaway iframe with the
 * label and page CSS, so the printout ignores the dark theme and the dialog around it. Works with
 * no network (no fonts or scripts are loaded), through the browser's own print dialog.
 */
export function printLabels(sheet: Element, size: LabelSize, title: string, lang: string, dir: string): void {
  const html = `<!doctype html><html lang="${lang}" dir="${dir}"><head><meta charset="utf-8"><title>${escapeHtml(title)}</title>`
    + `<style>* { box-sizing: border-box; } body { margin: 0; background: #fff; -webkit-print-color-adjust: exact; print-color-adjust: exact; }`
    + `${LABEL_CSS}${PAGE_CSS[size]}</style></head><body>${sheet.outerHTML}</body></html>`;
  // Desktop edition with a label printer chosen: straight to it, no dialog.
  printOnDesktopPrinter(html, 'label', () => printLabelsInFrame(html, title));
}

function printLabelsInFrame(html: string, title: string): void {
  // Browsers name a "Save as PDF" file after the page title: use a plain ASCII one while printing.
  const pageTitle = document.title;
  const restoreTitle = () => { document.title = pageTitle; };
  document.title = title;
  const frame = document.createElement('iframe');
  frame.setAttribute('aria-hidden', 'true');
  frame.style.cssText = 'position:fixed;width:0;height:0;border:0;inset-inline-start:-9999px';
  document.body.appendChild(frame);

  const doc = frame.contentDocument!;
  doc.open();
  doc.write(html);
  doc.close();

  const win = frame.contentWindow!;
  win.addEventListener('afterprint', () => { frame.remove(); restoreTitle(); }, { once: true });
  win.focus();
  win.print();
  setTimeout(() => { if (frame.isConnected) frame.remove(); restoreTitle(); }, UI_TIMINGS.printFrameCleanupMs);
}

/**
 * "labels-PO-000123": the print job's name, which a saved PDF takes as its file name. ASCII
 * only, so every system can save it; an order number on its own gets the PO- prefix and padding.
 */
export function labelFileTitle(order: string): string {
  const trimmed = order.trim();
  if (/^\d+$/.test(trimmed)) return `labels-PO-${trimmed.padStart(LABEL_PRINTING.fileNumberDigits, '0')}`;
  const safe = trimmed.normalize('NFKD').replace(/[^A-Za-z0-9_-]+/g, '-').replace(/^-+|-+$/g, '');
  return safe ? `labels-${safe}` : 'labels';
}

function escapeHtml(text: string): string {
  return text.replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]!));
}
