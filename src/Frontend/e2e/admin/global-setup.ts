import { spawnSync } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { join } from 'node:path';
import { ADMIN_ENV, E2eAdmin } from './admin-account';

/**
 * Makes this run's platform admin with the admin API's command line (`platform-admin create
 * --password-stdin`), the only way an admin is ever made. Runs after the web servers are up, so the
 * project is already built and the database migrated.
 */
export default function globalSetup(): void {
  const admin: E2eAdmin = {
    email: `admin-e2e-${Date.now()}@pms.test`,
    // Arabic name: the panel shows admins' names as typed, in any script.
    name: 'مصطفى أدمن',
    password: `E2e-${randomBytes(9).toString('base64url')}`,
  };

  const project = join(__dirname, '..', '..', '..', 'Backend', 'PMS.Admin.Api');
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
  process.env[ADMIN_ENV] = JSON.stringify(admin);
}
