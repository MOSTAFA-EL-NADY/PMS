---
tags: [feature, rbac, stores, security]
status: partial
---

# Multi-Store & RBAC

**Status: 🟡 partial.** Store management is built (list/create/edit/deactivate). **RBAC phase 1 is built (2026-12-18):** fixed roles with permissions, and the API checks a permission on every command and query. Still to come: user management (phase 2), hiding screens and buttons by permission (phase 3), cashier limits (phase 4). The plan lives in the project files (`docs/rbac-plan.md`, 6 phases, one PR each).

## What's implemented
- `Stores` — created as part of tenant registration (`RegisterTenantCommand`), plus full management on `StoreController`:
  - `GET /api/store?includeInactive=` — `GetStoresQuery`, **active-only by default** so pickers never offer a closed store
  - `POST /api/store` — `CreateStoreCommand`; store names are unique per tenant (case-insensitive)
  - `PUT /api/store/{id}` — `UpdateStoreCommand`
  - Frontend screen at `/stores` (`features/management/stores/`) via `core/api/organization.api.ts`
- **Roles** — three fixed system roles per tenant, `Admin` / `Manager` / `Cashier` (`RoleCodes`), with a stable `Roles.Code` (unique per tenant) and `IsSystem`. Created with their default permissions at registration (`DefaultRolePermissions.CreateSystemRoles`); the `AddRolePermissions` migration backfills tenants that already existed.
- **Permissions** — 23 keys in `PMS.SharedKernel/Security/Permissions` (`pos.sell`, `sales.void`, `reports.profit`, …). `RolePermissions (TenantID, RoleId, PermissionKey)` maps a role to its keys (tenant-scoped, composite FK to `Roles`).
- **Every request declares who may send it**, on the request type:
  - `[RequiresPermission(key, orAnyOf…)]` — one attribute = any of its keys; several attributes = all of them
  - `[AnyAuthenticatedUser]` — any active signed-in user (`/me`, preferences, store/category lookups, default tax rate, loyalty settings, media files)
  - `[AllowAnonymousRequest]` — login and registration only
  - `AuthorizationBehavior` runs first in the MediatR pipeline (before validation): a missing permission → **403 `AUTH.FORBIDDEN`** (`params.permission`); a request with no declaration is refused even for an Admin (fail closed). `RequestAccessConventionTests` (architecture) fails the build for a request without exactly one declaration; `RequestAccessMatrixTests` holds the hand-written table of which roles may send each request.
- **Checked on every request, not baked into the token** — `CurrentUserPermissions` reads the user row each request (disabled → **401 `AUTH.USER_DISABLED`**, role change works on the next request with the same token) and caches each role's keys for 5 minutes (`PermissionCaching`).
- `GET /api/auth/me`, login and registration return `role` (the code) and `permissions` (sorted keys) for the UI to show and hide things; the API never trusts that list.

### Default role permissions
| Role | Permissions |
|---|---|
| Admin (owner) | all 23 |
| Manager | everything except `purchasing.pay`, `expenses.manage`, `reports.profit`, `stores.manage`, `settings.manage` (has `users.manage` — adds cashiers only, phase 2) |
| Cashier | `pos.sell`, `pos.discount.manual`, `returns.create`, `customers.manage`, `inventory.view` |

## What's missing
- **No user management CRUD/invite flow** — `features/management/users/` is a mock screen; can't add a cashier from the UI yet (phase 2: manager adds cashiers only, temporary password changed on first login).
- **UI doesn't hide anything by permission yet** (phase 3) — a cashier would see menu items that answer 403.
- **Cashier limits** (phase 4): costs still visible on inventory/product screens (`catalog.cost.view` not enforced on fields yet), manual discount limit (10%, configurable), one branch per cashier, own sales only, offline sales re-checked on sync and flagged.
- Manager PIN override — later, by decision.
- Settings (tenant/store-level config) — mostly a mock screen; Taxes and Loyalty are real.

## Rules
- Roles are fixed (no role editor) by decision; permissions are stored in a table so that can change later without code.
- A new permission key needs: the constant in `Permissions`, the role defaults in `DefaultRolePermissions`, a migration granting it to existing tenants' roles, and the `RequestAccessMatrixTests` table.
- Stores are **never hard-deleted** (inventory, transfers and sales reference them) — deactivation via `IsActive` is the delete path, and the update handler refuses to deactivate a tenant's only active store

## Localization
- Stores screen is fully localized; store names are data (any language — Arabic names covered by `MultilingualDataTests` and e2e). Duplicate names → `STORE.NAME_TAKEN` with `name` param; `STORE.LAST_ACTIVE_STORE`.
- Roles are **codes** (`Admin` / `Manager` / `Cashier` → `roles.*`); never show the raw role name.
- `AUTH.FORBIDDEN` and `AUTH.USER_DISABLED` are translated in `errors.AUTH.*` (en + ar); `e2e/permissions.spec.ts` checks the message in both languages.
- **Language is per user** (`Users.PreferredLanguage`) — when user CRUD/invites are built, let the inviter pick the invitee's initial language and expose it on the user edit form.

## Related
[[Multi-Tenancy]] · [[Database Schema]] §1 · [[Localization]] · [[Backend Architecture]] · [[Implementation Status]]
