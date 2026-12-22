import { UI_TIMINGS } from '../../../core/config/app-constants';
import { printOnDesktopPrinter } from '../../../core/desktop/printer-settings.service';
import { PaymentMethodCode } from '../../../core/models/pos.models';

/** Payment methods as printed (slips are English-only). */
export const RECEIPT_METHOD_LABELS: Record<PaymentMethodCode, string> = { cash: 'Cash', card: 'Card', wallet: 'Wallet', points: 'Points' };

/** Light, 80 mm stylesheet shared by every printed slip (sale receipt, return slip). */
const PRINT_CSS = `
  @page { size: 80mm auto; margin: 4mm; }
  * { box-sizing: border-box; }
  body { margin: 0; font: 12px/1.45 'Courier New', monospace; color: #000; background: #fff; }
  .receipt-print { width: 72mm; }
  .r-center { text-align: center; }
  .r-strong { font-weight: 700; }
  .r-total { font-size: 14px; }
  .r-muted { color: #333; }
  .r-rule { border-top: 1px dashed #000; margin: 6px 0; }
  .r-row { display: flex; justify-content: space-between; gap: 8px; }
  .r-row > span:last-child { text-align: right; white-space: nowrap; }
  .r-line { margin-bottom: 4px; }
  .r-data { unicode-bidi: plaintext; overflow-wrap: anywhere; }
  .r-indent { padding-left: 2ch; }
`;

/**
 * Prints a receipt-shaped element (`.receipt-print`) on its own: copies it into a throwaway iframe
 * with {@link PRINT_CSS}, so the printout is independent of the dark app theme, the RTL page and
 * whatever dialog is open. Printed slips are English-only by product decision.
 */
export function printReceipt(receipt: Element, title: string): void {
  const html = `<!doctype html><html lang="en" dir="ltr"><head><meta charset="utf-8"><title>${title}</title>`
    + `<style>${PRINT_CSS}</style></head><body>${receipt.outerHTML}</body></html>`;
  // Desktop edition with a receipt printer chosen: straight to it, no dialog.
  printOnDesktopPrinter(html, 'receipt', () => printInFrame(html));
}

function printInFrame(html: string): void {
  const frame = document.createElement('iframe');
  frame.setAttribute('aria-hidden', 'true');
  frame.style.cssText = 'position:fixed;width:0;height:0;border:0;inset-inline-start:-9999px';
  document.body.appendChild(frame);

  const doc = frame.contentDocument!;
  doc.open();
  doc.write(html);
  doc.close();

  const win = frame.contentWindow!;
  win.addEventListener('afterprint', () => frame.remove(), { once: true });
  win.focus();
  win.print();
  // Browsers that don't fire afterprint for iframes: clean up once printing has surely started.
  setTimeout(() => frame.isConnected && frame.remove(), UI_TIMINGS.printFrameCleanupMs);
}
