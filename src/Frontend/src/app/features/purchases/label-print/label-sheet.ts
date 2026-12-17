import { LABEL_PRINTING, UI_TIMINGS } from '../../../core/config/app-constants';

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
    background: #fff; color: #000; font-family: Arial, Tahoma, 'Segoe UI', sans-serif; line-height: 1.15;
  }
  .lbl-roll { inline-size: ${ROLL.widthMm}mm; block-size: ${ROLL.heightMm}mm; padding: 1.5mm 2mm; }
  .lbl-a4 { inline-size: ${A4.widthMm}mm; block-size: ${A4.heightMm}mm; padding: 2.5mm 4mm; }
  .lbl-name { font-weight: 700; font-size: 7.5pt; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; unicode-bidi: plaintext; }
  .lbl-attrs { font-size: 6pt; color: #333; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; unicode-bidi: plaintext; }
  .lbl-code { flex: 1 1 auto; min-block-size: 0; margin-block: 0.6mm 0.3mm; }
  .lbl-code app-barcode, .lbl-code svg { display: block; inline-size: 100%; block-size: 100%; }
  .lbl-nocode { display: flex; align-items: center; justify-content: center; font-size: 7pt; border: 0.2mm dashed #999; }
  .lbl-foot { display: flex; align-items: baseline; justify-content: space-between; gap: 1.5mm; }
  .lbl-digits { direction: ltr; unicode-bidi: isolate; font-size: 6pt; letter-spacing: 0.2pt; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
  .lbl-price { font-weight: 800; font-size: 10pt; white-space: nowrap; font-variant-numeric: tabular-nums; }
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
  const frame = document.createElement('iframe');
  frame.setAttribute('aria-hidden', 'true');
  frame.style.cssText = 'position:fixed;width:0;height:0;border:0;inset-inline-start:-9999px';
  document.body.appendChild(frame);

  const doc = frame.contentDocument!;
  doc.open();
  doc.write(`<!doctype html><html lang="${lang}" dir="${dir}"><head><meta charset="utf-8"><title>${escapeHtml(title)}</title>`
    + `<style>* { box-sizing: border-box; } body { margin: 0; background: #fff; -webkit-print-color-adjust: exact; print-color-adjust: exact; }`
    + `${LABEL_CSS}${PAGE_CSS[size]}</style></head><body>${sheet.outerHTML}</body></html>`);
  doc.close();

  const win = frame.contentWindow!;
  win.addEventListener('afterprint', () => frame.remove(), { once: true });
  win.focus();
  win.print();
  setTimeout(() => frame.isConnected && frame.remove(), UI_TIMINGS.printFrameCleanupMs);
}

function escapeHtml(text: string): string {
  return text.replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]!));
}
