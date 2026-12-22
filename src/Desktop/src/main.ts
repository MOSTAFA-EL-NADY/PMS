import { BrowserWindow, Menu, app, dialog, ipcMain, session } from 'electron';
import path from 'node:path';
import { ApiProcess, freePort } from './api-process';
import { desktopPaths } from './paths';

/**
 * The PMS desktop window. It starts the API (which starts its own PostgreSQL), waits until it
 * answers, and shows the app from http://127.0.0.1:<port>. The window can reach nothing but that
 * address: every other request, navigation and pop-up is refused, so the app never talks to the
 * internet. Closing the window stops the API, and the API stops the database.
 */

const SPLASH = { width: 420, height: 260 };
const MAIN = { width: 1366, height: 860, minWidth: 1024, minHeight: 680 };
const BACKGROUND = '#0a0a0f';

let api: ApiProcess | null = null;
let mainWindow: BrowserWindow | null = null;
let quitting = false;

if (!app.requestSingleInstanceLock()) {
  // PMS is already open: the other window comes to the front (below) and this one quits.
  app.quit();
} else {
  app.on('second-instance', () => {
    if (!mainWindow) return;
    if (mainWindow.isMinimized()) mainWindow.restore();
    mainWindow.focus();
  });
  app.whenReady().then(start).catch(error => fail(String(error)));
}

async function start(): Promise<void> {
  Menu.setApplicationMenu(null);
  const paths = desktopPaths();
  const splash = new BrowserWindow({ ...SPLASH, frame: false, resizable: false, backgroundColor: BACKGROUND, show: true,
    webPreferences: { sandbox: true, contextIsolation: true, nodeIntegration: false, javascript: false } });
  void splash.loadFile(path.join(paths.staticFolder, 'loading.html'));

  const port = await freePort();
  api = new ApiProcess({ executable: paths.api, port, webRoot: paths.webRoot, postgresBin: paths.postgresBin,
    dataRoot: paths.dataRoot, appVersion: app.getVersion() });
  api.start();
  if (!(await api.waitUntilReady())) {
    splash.destroy();
    fail(api.lastOutput);
    return;
  }

  lockDown(api.origin, paths.staticFolder);
  registerBridge(api.origin);
  mainWindow = new BrowserWindow({
    ...MAIN,
    show: false,
    backgroundColor: BACKGROUND,
    title: 'PMS',
    autoHideMenuBar: true,
    webPreferences: {
      preload: path.join(__dirname, 'preload.js'),
      contextIsolation: true,
      sandbox: true,
      nodeIntegration: false,
      spellcheck: false,
      devTools: !app.isPackaged,
      additionalArguments: [`--pms-version=${app.getVersion()}`],
    },
  });
  mainWindow.once('ready-to-show', () => {
    splash.destroy();
    mainWindow?.maximize();
    mainWindow?.show();
  });
  mainWindow.on('closed', () => { mainWindow = null; });
  await mainWindow.loadURL(api.origin);
}

/** Nothing leaves 127.0.0.1: requests, navigations and new windows to anywhere else are refused. */
function lockDown(origin: string, staticFolder: string): void {
  const own = (url: string) => url === origin || url.startsWith(origin + '/');
  const staticUrl = 'file://' + staticFolder.replace(/\\/g, '/');
  session.defaultSession.webRequest.onBeforeRequest((details, callback) => {
    const url = details.url;
    const allowed = own(url) || url.startsWith('data:') || url.startsWith('blob:') || url.startsWith('about:')
      || url.startsWith('devtools:') || url.startsWith(staticUrl);
    callback({ cancel: !allowed });
  });
  // Only what the app uses: copying the recovery key and the activation code.
  session.defaultSession.setPermissionRequestHandler((_contents, permission, callback) =>
    callback(permission === 'clipboard-sanitized-write'));
  app.on('web-contents-created', (_event, contents) => {
    contents.on('will-navigate', (event, url) => { if (!own(url)) event.preventDefault(); });
    contents.setWindowOpenHandler(() => ({ action: 'deny' }));
    contents.on('will-attach-webview', event => event.preventDefault());
  });
}

/** The few things the app asks the window for (`window.pmsDesktop`, see preload.ts). Only from our own page. */
function registerBridge(origin: string): void {
  const fromApp = (event: Electron.IpcMainInvokeEvent) => (event.senderFrame?.url ?? '').startsWith(origin);

  ipcMain.handle('pms:list-printers', async event => {
    if (!fromApp(event)) return [];
    const printers = await event.sender.getPrintersAsync();
    return printers.map(p => ({ name: p.name, displayName: p.displayName, isDefault: Boolean((p as { isDefault?: boolean }).isDefault) }));
  });

  ipcMain.handle('pms:print-html', async (event, html: unknown, options: unknown) => {
    if (!fromApp(event) || typeof html !== 'string') return false;
    const deviceName = (options as { deviceName?: unknown } | null)?.deviceName;
    if (typeof deviceName !== 'string') return false;
    const printers = await event.sender.getPrintersAsync();
    if (!printers.some(p => p.name === deviceName)) return false;
    return printSilently(html, deviceName);
  });

  ipcMain.handle('pms:choose-folder', async event => {
    if (!fromApp(event) || !mainWindow) return null;
    const result = await dialog.showOpenDialog(mainWindow, { properties: ['openDirectory', 'createDirectory'] });
    return result.canceled ? null : result.filePaths[0] ?? null;
  });
}

/** Prints a ready, self-contained page (the receipt or labels the app built) with no dialog. */
async function printSilently(html: string, deviceName: string): Promise<boolean> {
  const page = new BrowserWindow({ show: false, webPreferences: { sandbox: true, contextIsolation: true, nodeIntegration: false, javascript: false } });
  try {
    await page.loadURL('data:text/html;charset=utf-8,' + encodeURIComponent(html));
    return await new Promise<boolean>(resolve =>
      page.webContents.print({ silent: true, deviceName, printBackground: true }, success => resolve(success)));
  } finally {
    page.destroy();
  }
}

function fail(details: string): void {
  // Unattended runs (the CI smoke test) print the reason instead of waiting on a dialog nobody can close.
  if (process.env.PMS_DESKTOP_NO_DIALOGS === '1') {
    console.error('PMS could not start.\n' + details.slice(-4000));
    app.exit(1);
    return;
  }
  dialog.showErrorBox('PMS could not start / تعذّر تشغيل PMS',
    'PMS could not start its database or its server. Close it and open it again; if it keeps happening, ' +
    'export the logs folder (%ProgramData%\\PMS\\logs) for support.\n\n' +
    'تعذّر تشغيل قاعدة البيانات أو الخادم. اقفل البرنامج وافتحه تاني، ولو المشكلة اتكررت ابعت فولدر السجلات ' +
    '(%ProgramData%\\PMS\\logs) للدعم.\n\n' + details.slice(-2000));
  app.exit(1);
}

app.on('window-all-closed', () => app.quit());

app.on('before-quit', event => {
  if (quitting || !api) return;
  event.preventDefault();
  quitting = true;
  void api.stop().finally(() => app.quit());
});
