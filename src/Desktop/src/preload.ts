import { contextBridge, ipcRenderer } from 'electron';

/**
 * `window.pmsDesktop` for the app (typed in src/Frontend/src/app/core/desktop/desktop-bridge.ts).
 * Only these calls, each checked again in the main process. No Node.js in the page.
 */
const versionArgument = process.argv.find(a => a.startsWith('--pms-version='));

contextBridge.exposeInMainWorld('pmsDesktop', {
  version: versionArgument ? versionArgument.split('=')[1] : '',
  listPrinters: () => ipcRenderer.invoke('pms:list-printers'),
  printHtml: (html: string, options: { deviceName: string; kind: string }) => ipcRenderer.invoke('pms:print-html', html, options),
  chooseFolder: () => ipcRenderer.invoke('pms:choose-folder'),
});
