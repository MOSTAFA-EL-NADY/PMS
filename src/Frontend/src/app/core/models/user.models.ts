import { AppLanguage } from './auth.models';

/** Role codes — mirror `RoleCodes` (PMS.SharedKernel/Security). Translated under `roles.*`. */
export const ROLE_CODES = ['Admin', 'Manager', 'Cashier'] as const;
export type RoleCode = typeof ROLE_CODES[number];

/** A cashier works at one branch (mirrors `UserAccounts.NeedsStore`). */
export const roleNeedsStore = (role: string): boolean => role === 'Cashier';

/**
 * Every permission key, grouped the way the user dialog shows them. Mirrors
 * `PMS.SharedKernel/Security/Permissions` — change both together. Labels: `permissions.<key>`,
 * groups: `users.permissionGroups.<group>`.
 */
export const PERMISSION_GROUPS: readonly { group: string; keys: readonly string[] }[] = [
  { group: 'selling', keys: ['pos.sell', 'pos.discount.manual', 'pos.discount.unlimited', 'sales.view.all', 'sales.void', 'sales.collect', 'returns.create'] },
  { group: 'customers', keys: ['customers.manage', 'loyalty.adjust'] },
  { group: 'catalog', keys: ['catalog.manage', 'catalog.cost.view', 'pricing.manage'] },
  { group: 'inventory', keys: ['inventory.view', 'inventory.adjust', 'inventory.transfer'] },
  { group: 'purchasing', keys: ['purchasing.manage', 'purchasing.receive', 'purchasing.pay'] },
  { group: 'money', keys: ['reports.sales', 'reports.profit', 'expenses.manage'] },
  { group: 'admin', keys: ['users.manage', 'stores.manage', 'settings.manage', 'system.manage'] },
];

export const ALL_PERMISSIONS: readonly string[] = PERMISSION_GROUPS.flatMap(g => g.keys);

/** A row of the Users screen (`UserSummaryDto`). */
export interface UserSummary {
  id: string;
  username: string;
  email: string;
  role: RoleCode;
  /** null = every branch. */
  storeId: string | null;
  storeName: string | null;
  isActive: boolean;
  mustChangePassword: boolean;
  lastLoginAt: string | null;
  preferredLanguage: AppLanguage;
  /** Whether the signed-in user may edit, disable or reset this user (a manager: cashiers only). */
  canManage: boolean;
}

export interface RoleInfo {
  id: string;
  code: RoleCode;
  permissions: string[];
  /** Whether the signed-in user may give this role. */
  assignable: boolean;
}

export interface CreateUserPayload {
  username: string;
  email: string;
  /** Temporary; the user changes it when they first sign in. */
  password: string;
  role: RoleCode;
  storeId: string | null;
  preferredLanguage: AppLanguage;
}

export interface UpdateUserPayload {
  username: string;
  role: RoleCode;
  storeId: string | null;
  preferredLanguage: AppLanguage;
}

export interface UserListQuery {
  search?: string;
  role?: RoleCode;
  isActive?: boolean;
  page: number;
}
