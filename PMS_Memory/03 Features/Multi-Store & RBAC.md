---
tags: [feature, rbac, stores, security]
status: partial
---

# Multi-Store & RBAC

**Status: 🟡 partial.** Stores are read-only-listable today (`StoreController` + `GetStoresQuery`); roles are seeded at registration; but there's no store create/edit UI, no user CRUD/invite flow, and no permission-level enforcement anywhere in the API.

## What's implemented
- `Stores` — created as part of tenant registration (`RegisterTenantCommand`), listed via `GET` on `StoreController`
- `Roles` — seeded; a `User` has a `RoleId`
- Every controller action requiring auth uses `[Authorize]` — but that's **authentication only**, not role/permission checks

## What's missing
- **No user management CRUD/invite flow** — `features/management/users/` is a mock screen; can't actually add a cashier from the UI yet
- **No store create/edit UI** — stores list is read-only in the frontend
- **`Permissions` / `RolePermissions` tables and granular RBAC are not implemented** — endpoints check `[Authorize]` (any authenticated tenant user), not a specific permission key like `pos.discount.override`. If you're asked to add a permission check to an endpoint, there's no existing pattern to follow yet — this would be new infrastructure, not a small addition.
- Settings (tenant/store-level config, currency, etc.) — `features/management/settings/` is a mock screen

## Spec for when this gets built
- RBAC matrix: Admin / Manager / Cashier roles map to a predefined permission set (see [[Core User Flows]] Flow 5 — User Role Management)
- Adding a user: Settings → Users → Add New User (Name, Email, Password) → assign Role → save → audit log entry → optional email notification
- `Permissions` is system-wide reference data (not tenant-scoped); `RolePermissions` maps a `Role` to granted `Permission`s, normalized (not a JSON blob) so it stays queryable/auditable
- Stock transfers between stores within a tenant already work via [[Inventory Management]] — that part of "multi-store" is done; it's the store-management and RBAC-granularity parts that aren't

## Related
[[Multi-Tenancy]] · [[Database Schema]] §1 · [[Implementation Status]]
