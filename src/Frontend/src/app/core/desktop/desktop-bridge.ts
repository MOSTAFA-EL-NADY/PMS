import { IS_DESKTOP } from './edition';

/** A printer Windows knows, as the desktop window lists it. */
export interface DesktopPrinter {
  name: string;
  displayName: string;
  isDefault: boolean;
}

/**
 * What the desktop window (Electron, `src/Desktop/src/preload.ts`) offers the app. Kept small on
 * purpose: print a ready page on a chosen printer without a dialog, list the printers, pick a folder.
 * Absent in a browser (the web edition, or the desktop build opened in Chrome for tests).
 */
export interface PmsDesktopBridge {
  readonly version: string;
  listPrinters(): Promise<DesktopPrinter[]>;
  /** Prints a complete, self-contained HTML page on `deviceName` with no dialog. False when it failed. */
  printHtml(html: string, options: { deviceName: string; kind: string }): Promise<boolean>;
  /** The folder dialog (for the backup copy folder); null when cancelled. */
  chooseFolder(): Promise<string | null>;
}

declare global {
  interface Window {
    pmsDesktop?: PmsDesktopBridge;
  }
}

/** The desktop window's bridge, or null (web edition, or a plain browser). */
export function desktopBridge(): PmsDesktopBridge | null {
  return IS_DESKTOP ? window.pmsDesktop ?? null : null;
}
