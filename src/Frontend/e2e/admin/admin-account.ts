/** The admins the global setup makes for this run, one per spec file (each sets up its own two-step sign-in). */
export interface E2eAdmin {
  email: string;
  name: string;
  password: string;
}

/** Which spec file an admin is for. */
export const ADMIN_KEYS = ['signIn', 'tenants', 'subscriptions', 'payments', 'stats', 'landing'] as const;
export type AdminKey = typeof ADMIN_KEYS[number];

export const ADMIN_ENV = 'PMS_E2E_ADMINS';

export function e2eAdmin(key: AdminKey): E2eAdmin {
  const raw = process.env[ADMIN_ENV];
  if (!raw) throw new Error(`${ADMIN_ENV} is not set: run through playwright.admin.config.ts, whose global setup makes the admins.`);
  return (JSON.parse(raw) as Record<AdminKey, E2eAdmin>)[key];
}
