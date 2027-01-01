/** The admin the global setup makes for this run; the specs read it from the environment it sets. */
export interface E2eAdmin {
  email: string;
  name: string;
  password: string;
}

export const ADMIN_ENV = 'PMS_E2E_ADMIN';

export function e2eAdmin(): E2eAdmin {
  const raw = process.env[ADMIN_ENV];
  if (!raw) throw new Error(`${ADMIN_ENV} is not set: run through playwright.admin.config.ts, whose global setup makes the admin.`);
  return JSON.parse(raw) as E2eAdmin;
}
