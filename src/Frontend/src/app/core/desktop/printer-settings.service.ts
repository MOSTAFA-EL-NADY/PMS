import { Injectable, signal } from '@angular/core';
import { desktopBridge } from './desktop-bridge';

/** What gets printed: sale receipts and return slips, or shelf labels. */
export type PrintKind = 'receipt' | 'label';

export interface PrinterChoice {
  receipt: string | null;
  label: string | null;
}

const STORAGE_KEY = 'pms.desktop.printers';

/**
 * Settings → Printers (desktop edition): which printer gets receipts and which gets labels. Kept on
 * this PC (the printers are this PC's), like the receipt layout. None chosen: the print dialog opens.
 */
@Injectable({ providedIn: 'root' })
export class PrinterSettingsService {
  readonly choice = signal<PrinterChoice>(this.read());

  printerFor(kind: PrintKind): string | null {
    return this.choice()[kind];
  }

  save(choice: PrinterChoice): void {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(choice));
    this.choice.set(choice);
  }

  private read(): PrinterChoice {
    try {
      const saved = JSON.parse(localStorage.getItem(STORAGE_KEY) ?? 'null') as Partial<PrinterChoice> | null;
      return { receipt: saved?.receipt ?? null, label: saved?.label ?? null };
    } catch {
      return { receipt: null, label: null };
    }
  }
}

/**
 * Prints a complete page straight to the printer chosen for `kind` when the app runs in the
 * desktop window and one is chosen; otherwise calls `fallback` (the browser's print dialog).
 * Reads the choice from storage, so plain functions (the receipt and label printers) can call it.
 */
export function printOnDesktopPrinter(html: string, kind: PrintKind, fallback: () => void): void {
  const bridge = desktopBridge();
  const device = bridge ? new PrinterSettingsService().printerFor(kind) : null;
  if (!bridge || !device) {
    fallback();
    return;
  }
  bridge.printHtml(html, { deviceName: device, kind }).then(ok => { if (!ok) fallback(); }, () => fallback());
}
