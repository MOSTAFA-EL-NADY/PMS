import { spawnSync } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { join } from 'node:path';
import { ADMIN_ENV, ADMIN_KEYS, AdminKey, E2eAdmin } from './admin-account';

/**
 * Makes this run's platform admins with the admin API's command line (`platform-admin create
 * --password-stdin`), the only way an admin is ever made. Runs after the web servers are up, so the
 * project is already built and the database migrated.
 */
export default function globalSetup(): void {
  const project = join(__dirname, '..', '..', '..', 'Backend', 'PMS.Admin.Api');
  const admins = {} as Record<AdminKey, E2eAdmin>;
  for (const key of ADMIN_KEYS) {
    const admin: E2eAdmin = {
      email: `admin-e2e-${key.toLowerCase()}-${Date.now()}@pms.test`,
      // Arabic name: the panel shows admins' names as typed, in any script.
      name: 'مصطفى أدمن',
      password: `E2e-${randomBytes(9).toString('base64url')}`,
    };
    const result = spawnSync('dotnet', [
      'run', '--project', project, '--no-build', '--no-launch-profile', '--',
      'platform-admin', 'create', '--email', admin.email, '--name', admin.name, '--password-stdin',
    ], {
      input: `${admin.password}\n`,
      encoding: 'utf8',
      env: { ...process.env, ASPNETCORE_ENVIRONMENT: 'Development' },
    });
    if (result.status !== 0) {
      throw new Error(`platform-admin create failed (${result.status}):\n${result.stdout}\n${result.stderr}`);
    }
    admins[key] = admin;
  }
  process.env[ADMIN_ENV] = JSON.stringify(admins);
}
