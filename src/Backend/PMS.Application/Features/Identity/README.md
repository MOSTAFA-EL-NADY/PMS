# Identity

Accounts and sign-in. Registers a new business (tenant + its system roles + first branch + Admin user in one save), signs users in and issues JWTs, handles "forgot password" links and temporary passwords, lets each user change their own password and language, and lets an Admin or Manager manage the organization's users (Users screen). It also lists the fixed roles with their permission keys. Permissions themselves are checked by `Common/Security/AuthorizationBehavior` on every request; this module only sets up who holds which role.

## Endpoints

| Method | Route | Request | Permission | Returns |
|---|---|---|---|---|
| POST | `/api/auth/register` | `RegisterTenantCommand` | `AllowAnonymousRequest` (rate-limited `auth`) | `AuthResultDto` (token + `UserDto`) |
| POST | `/api/auth/login` | `LoginCommand` | `AllowAnonymousRequest` (rate-limited) | `AuthResultDto` |
| POST | `/api/auth/forgot-password` | `ForgotPasswordCommand` | `AllowAnonymousRequest` (rate-limited) | `true` always (never says whether the account exists) |
| POST | `/api/auth/reset-password` | `ResetPasswordCommand` | `AllowAnonymousRequest` (rate-limited) | `true` |
| GET | `/api/auth/me` | `GetCurrentUserQuery` | `AnyAuthenticatedUser` + `AllowedWithTemporaryPassword` | `UserDto` (404 `AUTH.USER_NOT_FOUND`) |
| PUT | `/api/auth/me/preferences` | `UpdateMyPreferencesCommand` | `AnyAuthenticatedUser` + `AllowedWithTemporaryPassword` | `true` (404 `AUTH.USER_NOT_FOUND`) |
| PUT | `/api/auth/me/password` | `ChangeMyPasswordCommand` | `AnyAuthenticatedUser` + `AllowedWithTemporaryPassword` | `AuthResultDto` (new token for this session) |
| GET | `/api/users?search&role&isActive&page&pageSize` | `GetUsersQuery` | `users.manage` | `PagedResult<UserSummaryDto>` |
| POST | `/api/users` | `CreateUserCommand` | `users.manage` | `UserSummaryDto` |
| PUT | `/api/users/{id}` | `UpdateUserCommand` | `users.manage` | `UserSummaryDto` |
| PUT | `/api/users/{id}/active` | `SetUserActiveCommand` | `users.manage` | `UserSummaryDto` |
| POST | `/api/users/{id}/reset-password` | `ResetUserPasswordCommand` | `users.manage` | `UserSummaryDto` |
| GET | `/api/roles?page&pageSize` | `GetRolesQuery` | `users.manage` | `PagedResult<RoleDto>` |

Rate limit `auth` (`RateLimitSettings`): 10 requests per 60 s per client address by default, then 429 `COMMON.TOO_MANY_REQUESTS`. The `/me` endpoints take the user id from the token (`User.GetUserId()`), 401 `AUTH.INVALID_TOKEN` without one.

## Use cases

- **RegisterTenant** — creates `Tenant` (unique slug from the name, any script; `-2`, `-3`… on clash, also when another business of the same name registers at the same moment: up to `AccountRules.RegistrationAttempts` tries), the three system roles with default permissions (`DefaultRolePermissions.CreateSystemRoles`), the first `Store` (default name "Main Store") and the Admin `User`; one `SaveChanges` = one transaction. Time zone from the browser, falls back to `TimeZones.Default` if unknown.
- **Login** — finds the user by email past the tenant filter (optional `TenantSlug` narrows it), verifies the password, then the active flag; stamps `LastLoginAt`; returns the token and the role's permission keys.
- **ForgotPassword** — for an active user of an active tenant: revokes their open links, stores the SHA-256 hash of a new random token (30 min), emails it in the user's language. Unknown/disabled/over-limit requests silently do nothing.
- **ResetPassword** — one save: new password, link used, other open links revoked, `SessionVersion++`, `MustChangePassword = false`.
- **ChangeMyPassword** — checks the current password, sets the new one, `SessionVersion++` (other sessions end), returns a fresh token. Allowed with a temporary password (that is how it gets replaced).
- **GetCurrentUser** — the signed-in user with role, permissions, tenant name, currency and main time zone.
- **UpdateMyPreferences** — sets `Users.PreferredLanguage` (language is per user).
- **GetUsers** — paged Users screen; search on username/email, filter by role and active; `CanManage` per row from the caller's role.
- **CreateUser** — new user with a temporary password (`MustChangePassword = true`).
- **UpdateUser** — name, role, branch, language (not email or password).
- **SetUserActive** — enable/disable.
- **ResetUserPassword** — gives a temporary password, `MustChangePassword = true`, `SessionVersion++` (signs the user out everywhere).
- **GetRoles** — Admin, Manager, Cashier (in that order) with their permission keys; `Assignable` = Admin sees all, Manager only Cashier.

## Tables

| Entity | Table | Notes |
|---|---|---|
| `Tenant` | `Tenants` | Written by registration. `Slug` unique. Not tenant-scoped itself. |
| `Store` | `Stores` | First branch created at registration. |
| `Role` | `Roles` | Unique `(TenantID, Name)` and `(TenantID, Code)`. |
| `RolePermission` | `RolePermissions` | PK `(TenantID, RoleId, PermissionKey)`; composite FK to `Roles(TenantID, Id)`, cascade. |
| `User` | `Users` | Composite FKs `(TenantID, RoleId)` → Roles (restrict) and `(TenantID, StoreId)` → Stores (restrict). Unique index on `Email` across every tenant (`IX_Users_Email`, migration `UniqueUserEmail`, 2026-12-21; it replaced the per-tenant `(TenantID, Email)` index), which also serves login. `SessionVersion`, `MustChangePassword`, `PreferredLanguage` (default `en`). |
| `PasswordResetToken` | `PasswordResetTokens` | Only the hash is stored; `TokenHash` unique everywhere; index `(TenantID, UserId, CreatedAt)` for the hourly limit; composite FK to Users (cascade); `xmin` concurrency token (two resets with one link → one wins, 409). |

Login, registration, `PMS.Application/Common/Identity/UserEmails` (shared with the admin app, which also checks `PlatformAdmins`) and `Common/PasswordResetLookups` are the only places allowed to use `IgnoreQueryFilters` (Semgrep ERROR rule).

## Business rules

| Rule | Error code | Where |
|---|---|---|
| Email, password required; email format | `VALIDATION.*` | validators |
| Password 8–128 characters (`AccountRules`) | `VALIDATION.MIN_LENGTH` / `MAX_LENGTH` | `UserRequestRules.ValidPassword` (create user, reset, change, reset-by-link); registration checks the minimum only |
| Email unique across **all** tenants (login finds the account by email alone) | `AUTH.EMAIL_TAKEN` (register), `USER.EMAIL_TAKEN` (create user) | handlers, via `UserEmails.IsTakenAnywhereAsync`; two requests at the same moment are settled by the unique index, and the one that loses gets the same code (`UserEmails.SaveNewAccountAsync`), never a 500 |
| Wrong email or wrong password give the same answer | `AUTH.INVALID_CREDENTIALS` | `LoginCommandHandler` |
| Disabled user can't sign in (checked only after a correct password) | `AUTH.USER_DISABLED` (401) | `LoginCommandHandler`; also on every request in `CurrentUserPermissions` |
| Token older than the last password change/reset | `AUTH.SESSION_CHANGED` (401) | `CurrentUserPermissions` (token's `SessionVersion` < DB) |
| With a temporary password, only `/me`, `/me/preferences`, `/me/password` work | `AUTH.PASSWORD_CHANGE_REQUIRED` (403) | `AuthorizationBehavior` (`[AllowedWithTemporaryPassword]`) |
| Reset link wrong, expired, used, replaced, or its user/tenant disabled — one answer | `AUTH.RESET_TOKEN_INVALID` | `ResetPasswordCommandHandler`, `PasswordResetToken.IsUsable` |
| At most 3 links per user per hour; only the newest link works | none (silent) | `ForgotPasswordCommandHandler`, `PasswordResetRules` (`PMS.Application/Common/Identity`, shared with the admin's password link) |
| Registration (web edition) also starts the shop's free trial, and `/me`, the register and change-password answers carry `subscription` (see `Features/Subscriptions/README.md`) | — | `RegisterTenantCommandHandler`, `GetCurrentUserQueryHandler` |
| A business PMS suspended: nobody signs in, signed-in users are signed out, no reset link is sent | `AUTH.TENANT_SUSPENDED` (403 at login after the right password, 401 on any other request) | `LoginCommandHandler`, `Common/Security/CurrentUserPermissions`, `ForgotPasswordCommandHandler` |
| Current password must be right; new must differ | `AUTH.WRONG_PASSWORD`; `AUTH.PASSWORD_UNCHANGED` | handler; validator |
| Language must be supported (`en`, `ar`) | `USER.UNSUPPORTED_LANGUAGE` | validators |
| Role code must be a system role | `ROLE.NOT_FOUND` | `UserRequestRules.ValidRole`; `RoleAsync` (404) |
| A Cashier needs a branch | `USER.STORE_REQUIRED` | `UserRequestRules.StoreForRole` |
| Branch must exist and be active (only checked when it changes) | `STORE.NOT_FOUND` (404) | `UserAccounts.EnsureActiveStoreAsync` |
| Admin manages everyone; Manager only Cashiers (target's current and new role) | `USER.ROLE_NOT_ALLOWED` (403) | `UserAccounts.EnsureMayManage` |
| Organization keeps at least one active Admin (demote or disable) | `USER.LAST_ADMIN` | `UserAccounts.EnsureAnotherActiveAdminAsync` |
| Nobody disables themselves | `USER.CANNOT_DISABLE_SELF` | `SetUserActiveCommandHandler` |
| Unknown user id | `USER.NOT_FOUND` (404) | update / set-active / reset handlers |

Logging: emails, passwords and tokens are never logged — only user and tenant ids (`LoginCommandHandler` is the pattern). Failed sign-ins are Warning.
- **Reset links end with a password change** (2026-12-21): changing your own password, or an admin giving a temporary password, revokes the user's open "forgot password" links (`OpenForUserAsync`), so an older email can't undo it. Registration's password has the same 8–128 rule as every other path (`ValidPassword`).

## Calculations

None of money. Slug: lower-cased name, runs of non-letter/digit (`[^\p{L}\p{M}\p{N}]+`) → `-`, empty → `tenant`, then `-N` until unique. Reset token: 32 random bytes, base64url (43 chars); stored as lower-case hex SHA-256.

## Related

- Vault: `PMS_Memory/03 Features/Multi-Store & RBAC.md`, `PMS_Memory/01 Architecture/Multi-Tenancy.md`
- Plans: `docs/rbac-plan.md` (roles, decisions 2/6/7), `docs/logging-plan.md` (what is never logged)
- Code outside the module: `Common/Security/` (`AuthorizationBehavior`, `CurrentUserPermissions`, `DefaultRolePermissions`), `PMS.SharedKernel/Security/Permissions.cs`, `PMS.Hosting/AuthRateLimiting.cs`
