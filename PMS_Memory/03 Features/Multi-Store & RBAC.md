---
tags: [feature, rbac, stores, security]
status: partial
---

# Multi-Store & RBAC

**Status: 🟡 partial.** Store management is built (list/create/edit/deactivate). **RBAC phase 1 (2026-12-18, PR #37):** fixed roles with permissions, and the API checks a permission on every command and query. **Phase 2 (2026-12-18, PR #38):** real user management and temporary passwords. **Phase 3 (2026-12-18, PR #40):** the UI follows the role (sidebar, start page, route guard, buttons). **Phase 4 (2026-12-19):** cashier limits: no cost figures, a manual discount limit, one branch, own sales only, and offline sales re-checked on sync. Phases 5–6 (manager PIN, role editor) are optional. The plan lives in the project files (`docs/rbac-plan.md`, 6 phases, one PR each).

## What's implemented
- `Stores` — created as part of tenant registration (`RegisterTenantCommand`), plus full management on `StoreController`:
  - `GET /api/store?includeInactive=` — `GetStoresQuery`, **active-only by default** so pickers never offer a closed store
  - `POST /api/store` — `CreateStoreCommand`; store names are unique per tenant (case-insensitive)
  - `PUT /api/store/{id}` — `UpdateStoreCommand`
  - Frontend screen at `/stores` (`features/management/stores/`) via `core/api/organization.api.ts`
- **Roles** — three fixed system roles per tenant, `Admin` / `Manager` / `Cashier` (`RoleCodes`), with a stable `Roles.Code` (unique per tenant) and `IsSystem`. Created with their default permissions at registration (`DefaultRolePermissions.CreateSystemRoles`); the `AddRolePermissions` migration backfills tenants that already existed.
- **Permissions** — 24 keys in `PMS.SharedKernel/Security/Permissions` (`pos.sell`, `sales.void`, `sales.collect`, `reports.profit`, …). `RolePermissions (TenantID, RoleId, PermissionKey)` maps a role to its keys (tenant-scoped, composite FK to `Roles`).
- **Every request declares who may send it**, on the request type:
  - `[RequiresPermission(key, orAnyOf…)]` — one attribute = any of its keys; several attributes = all of them
  - `[AnyAuthenticatedUser]` — any active signed-in user (`/me`, preferences, store/category lookups, default tax rate, loyalty settings, media files)
  - `[AllowAnonymousRequest]` — login and registration only
  - `AuthorizationBehavior` runs first in the MediatR pipeline (before validation): a missing permission → **403 `AUTH.FORBIDDEN`** (`params.permission`); a request with no declaration is refused even for an Admin (fail closed). `RequestAccessConventionTests` (architecture) fails the build for a request without exactly one declaration; `RequestAccessMatrixTests` holds the hand-written table of which roles may send each request.
- **Checked on every request, not baked into the token** — `CurrentUserPermissions` reads the user row each request (disabled → **401 `AUTH.USER_DISABLED`**, role change works on the next request with the same token) and caches each role's keys for 5 minutes (`PermissionCaching`).
- `GET /api/auth/me`, login and registration return `role` (the code), `permissions` (sorted keys) and `mustChangePassword` for the UI; the API never trusts that list.
- **Users (phase 2)** — `UsersController` / `RolesController`, all behind `users.manage`:
  - `GET /api/users?search=&role=&isActive=&page=&pageSize=` — by name; search name or email; `canManage` per row for the signed-in user
  - `POST /api/users` — name, email (unique across organizations), **temporary password**, role, branch (required for a cashier — `USER.STORE_REQUIRED`), language; the user has `MustChangePassword`
  - `PUT /api/users/{id}` — name, role, branch, language (email is fixed)
  - `PUT /api/users/{id}/active` — disable / enable; never yourself (`USER.CANNOT_DISABLE_SELF`)
  - `POST /api/users/{id}/reset-password` — new temporary password; their sessions end
  - `GET /api/roles` — the three roles with their permissions and `assignable`
  - `PUT /api/auth/me/password` — any signed-in user; wrong current → `AUTH.WRONG_PASSWORD`, same as current → `AUTH.PASSWORD_UNCHANGED`; returns a fresh token
- **Rules:** a manager adds, edits, disables and resets **cashiers only**, and can't promote them (`USER.ROLE_NOT_ALLOWED`, 403); the organization always keeps an active Admin (`USER.LAST_ADMIN`); a user with a temporary password gets 403 `AUTH.PASSWORD_CHANGE_REQUIRED` on everything but `/me`, preferences and the password change (`[AllowedWithTemporaryPassword]`); a password change or reset bumps `Users.SessionVersion` and older tokens get 401 `AUTH.SESSION_CHANGED`; a disabled user's correct password at sign-in gets 401 `AUTH.USER_DISABLED` (a wrong one stays `AUTH.INVALID_CREDENTIALS`).
- **Screens:** `/users` (real; table with role, branch, status, temporary-password badge, last sign-in; add/edit dialog shows what the chosen role may do; disable with a confirm; reset password) and `/change-password` (outside the shell; the only page open while the password is temporary; also linked from the sidebar footer). After sign-in a cashier starts at the POS.

### Default role permissions
| Role | Permissions |
|---|---|
| Admin (owner) | all 23 |
| Manager | everything except `purchasing.pay`, `expenses.manage`, `reports.profit`, `stores.manage`, `settings.manage` (has `users.manage` — adds cashiers only, phase 2) |
| Cashier | `pos.sell`, `pos.discount.manual`, `returns.create`, `customers.manage`, `inventory.view` |

- **UI by permission (phase 3):** `SCREEN_PERMISSIONS` (frontend) maps each screen to the permissions its main query needs; the sidebar shows only those screens, `screenGuard` sends a typed address elsewhere, and the start page is the first allowed screen (cashier → POS, manager and owner → dashboard). Hidden by permission: void (`sales.void`), return (`returns.create`), stock add/adjust/transfer and reorder point (`inventory.adjust` / `inventory.transfer`), receive (`purchasing.receive`), supplier payments (`purchasing.pay`), the purchase invoice button (needs `purchasing.receive` too), loyalty adjust (`loyalty.adjust`), and the profit, suppliers and stock-value report tabs (`reports.profit`). Since 2026-12-19 a cashier opens Reports for the **cashier report only** (`SCREEN_PERMISSIONS.reports` also lists `pos.sell` and `sales.view.all`), and the API answers them with their own row only (no `sales.view.all`). The shell reloads `/me` on start and after a 403, so a role change shows without signing in again. `e2e/roles.spec.ts` (en + ar) checks cashier, manager and owner.

- **Cashier limits (phase 4):**
  - **Cost:** the stock overview sends its value block and every cost figure as `null` without `catalog.cost.view` (decision 3). Products, purchase orders and the profit reports open only with permissions that every role holding them also has `catalog.cost.view` for; `DefaultRolePermissionsTests.EveryRoleThatOpensCostScreens_MaySeeCost` fails the day that stops being true.
  - **Manual discount limit (decision 4):** typing a discount needs `pos.discount.manual` (403 `AUTH.FORBIDDEN`); without `pos.discount.unlimited` each manual discount is at most `PosSettings.MaxManualDiscountPercent` (default 10%) of what it comes off — a line against its gross, the sale discount against the sale after line discounts (`ManualDiscountLimit`, mirrored by the POS in `state/discount-limit.ts`). Above it → 400 `DISCOUNT.ABOVE_LIMIT` (param `max`). Promotions don't count. Set in Settings → Discounts (`GET/PUT /api/pos/settings`, 400 `DISCOUNT.LIMIT_INVALID`); the till reads it and keeps it for offline.
  - **One branch (decision 2):** a Cashier with a branch on their record sells only there (`StoreBinding`); checkout elsewhere → 403 `AUTH.STORE_NOT_ALLOWED`. The POS shows only that branch. Managers and owners sell at every branch.
  - **Collect what a customer owes (2026-12-19):** `sales.collect` (owner, manager, cashier — taking money, like selling); a cashier collects at their own branch only (`AUTH.STORE_NOT_ALLOWED`). Granted to existing tenants by `AddPartialPayments`.
  - **Own sales:** without `sales.view.all`, `GET /api/pos/orders` lists the caller's own sales, plus a sale searched by its exact receipt number (so a cashier can take a return on any sale). The sales screen says so.
  - **Offline re-check (decision 8):** `/api/pos/sync` checks each sale against its cashier's rights as they are at sync (disabled or no `pos.sell`, discount without permission, above the limit, another branch). Such a sale is **recorded anyway** and flagged: `SalesOrders.NeedsReview` + `ReviewReasons` (`cannot-sell`, `discount-not-allowed`, `discount-above-limit`, `store-not-allowed`), returned in the sync result too. Sales history has a "Needs review" filter and badge for whoever has `sales.view.all`, the sale shows why, and `POST /api/pos/orders/{id}/reviewed` (`sales.void`) clears the flag and records who reviewed it.
  - Tests: `CashierLimitsTests` (7), `ManualDiscountLimitTests`, `e2e/cashier-limits.spec.ts` (en + ar).

## What's missing
- No email invite: the admin hands over the temporary password. (Forgot password by email exists since 2026-12-19 — users reset their own; it sends real mail once SMTP is set up.)
- Returns and the customer page aren't narrowed to a cashier's own sales (a cashier may take a return on any sale, by decision 5).
- Product and purchase screens don't null their cost fields per field; they rely on the role rule above (matters only with a future role editor, phase 6).
- Manager PIN override — later, by decision.
- Settings (tenant/store-level config) — owner only (`settings.manage`). Real: General (business name + phone via `PUT /api/settings/general/business`, `UpdateBusinessProfileCommand`; read-only currency; main time zone), Taxes, Discounts, Loyalty, Categories, Security (links to Users and change password). Integrations removed 2026-12-20. Payment methods (card / wallet switches, 2026-12-21; see [[POS & Checkout]]). Receipts (header line, closing message, address / phone / points switches, live preview; 2026-12-21) (plan `docs/settings-completion-plan.md` in the project folder).

## Rules
- Roles are fixed (no role editor) by decision; permissions are stored in a table so that can change later without code.
- A new permission key needs: the constant in `Permissions`, the role defaults in `DefaultRolePermissions`, a migration granting it to existing tenants' roles, and the `RequestAccessMatrixTests` table.
- Stores are **never hard-deleted** (inventory, transfers and sales reference them) — deactivation via `IsActive` is the delete path, and the update handler refuses to deactivate a tenant's only active store

## Localization
- Stores screen is fully localized; store names are data (any language — Arabic names covered by `MultilingualDataTests` and e2e). Duplicate names → `STORE.NAME_TAKEN` with `name` param; `STORE.LAST_ACTIVE_STORE`.
- Roles are **codes** (`Admin` / `Manager` / `Cashier` → `roles.*`); never show the raw role name.
- `AUTH.FORBIDDEN` and `AUTH.USER_DISABLED` are translated in `errors.AUTH.*` (en + ar); `e2e/permissions.spec.ts` checks the message in both languages. Phase 4 adds `AUTH.STORE_NOT_ALLOWED`, `DISCOUNT.ABOVE_LIMIT`, `DISCOUNT.LIMIT_INVALID`, `pos.discount.limit`, `sales.review.*` (reason codes translated under `sales.review.reasons.*`) and `settings.discounts.*`.
- **Language is per user** (`Users.PreferredLanguage`) — picked when the user is added, editable on the user form.
- Users: `users.*`, `permissions.*`, `auth.changePassword.*`; errors listed in [[Localization]]. `e2e/users.spec.ts` (en + ar) adds a cashier with an Arabic name, forces the password change, and disables them.

## Related
[[Multi-Tenancy]] · [[Database Schema]] §1 · [[Localization]] · [[Backend Architecture]] · [[Implementation Status]]

## Fixes from the documentation pass (2026-12-21)
- A cashier takes returns at their own branch only, and sees only the returns they took (list, totals, detail); the return wizard offers them their own branch.
- Reports under `reports.sales` (sales summary, products, categories, slow movers) send cost, profit and margin only with `catalog.cost.view`; sorting products by profit or margin without it is 403.
- Full list of what the pass found, fixed and left: `docs/documentation-findings.md` (project folder).

## Regression fixes (2026-12-22)

- **Regression B09 (2026-12-23):** branch names unique ignoring case in the database (`IX_Stores_TenantID_LowerName`); existing duplicates renamed " (2)" by the migration.
