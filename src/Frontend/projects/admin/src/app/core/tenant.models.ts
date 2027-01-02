/** What the admin API sends about shops and their users (PMS.Admin.Application/Features/Tenants, Users). */

export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
}

/** TenantStates on the server. */
export type TenantState = 'active' | 'suspended';
export const TENANT_STATES: readonly TenantState[] = ['active', 'suspended'];

/** TenantSuspendReasons on the server. */
export const SUSPEND_REASONS = ['nonPayment', 'ownerRequest', 'abuse', 'other'] as const;
export type SuspendReason = typeof SUSPEND_REASONS[number];

export interface TenantListItem {
  id: string;
  name: string;
  slug: string;
  state: TenantState;
  createdAt: string;
  ownerName: string | null;
  ownerEmail: string | null;
  branches: number;
  users: number;
  products: number;
  lastSignInAt: string | null;
}

export interface TenantDetail {
  id: string;
  name: string;
  slug: string;
  state: TenantState;
  createdAt: string;
  currencyCode: string;
  timeZone: string;
  contactEmail: string | null;
  contactPhone: string | null;
  suspendedAt: string | null;
  suspendReasonCode: SuspendReason | null;
  ownerName: string | null;
  ownerEmail: string | null;
  branches: number;
  users: number;
  activeUsers: number;
  products: number;
  lastSignInAt: string | null;
  lastSaleAt: string | null;
}

/** A PlatformAuditActions code. */
export interface TenantEvent {
  id: string;
  action: string;
  at: string;
  adminName: string | null;
  userId: string | null;
  userName: string | null;
  reasonCode: SuspendReason | null;
  note: string | null;
}

export interface TenantNote {
  id: string;
  text: string;
  at: string;
  adminName: string;
}

/** RoleCodes on the server. */
export type RoleCode = 'Admin' | 'Manager' | 'Cashier';

export interface TenantUser {
  id: string;
  username: string;
  email: string;
  roleCode: RoleCode;
  storeName: string | null;
  isActive: boolean;
  lastLoginAt: string | null;
  createdAt: string;
}

export interface FoundUser {
  id: string;
  username: string;
  email: string;
  roleCode: RoleCode;
  isActive: boolean;
  tenantId: string;
  tenantName: string;
  tenantState: TenantState;
}
