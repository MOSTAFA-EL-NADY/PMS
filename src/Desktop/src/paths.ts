import { app } from 'electron';
import path from 'node:path';

/**
 * Where the parts of the desktop edition are. Installed: under the app's resources folder
 * (electron-builder's extraResources: api/ with the Angular app in api/wwwroot, pgsql/). A developer
 * or the smoke test can point at other places with PMS_DESKTOP_* environment variables.
 */
export function desktopPaths() {
  const resources = app.isPackaged ? process.resourcesPath : path.resolve(__dirname, '..', '..', '..', 'build', 'desktop');
  const exe = process.platform === 'win32' ? 'PMS.Api.exe' : 'PMS.Api';
  const api = process.env.PMS_DESKTOP_API ?? path.join(resources, 'api', exe);
  return {
    api,
    webRoot: process.env.PMS_DESKTOP_WEB_ROOT ?? path.join(path.dirname(api), 'wwwroot'),
    postgresBin: process.env.PMS_DESKTOP_PG_BIN ?? path.join(resources, 'pgsql', 'bin'),
    /** Empty: the API's default (%ProgramData%\PMS on Windows). */
    dataRoot: process.env.PMS_DESKTOP_DATA_ROOT ?? '',
    staticFolder: path.resolve(__dirname, '..', 'static'),
  };
}
