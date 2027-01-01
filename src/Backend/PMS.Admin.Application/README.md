# Platform admin (PMS.Admin.Application + PMS.Admin.Api)

The panel for the people who run PMS, apart from every shop. Plan: `docs/admin-app-plan.md` (in the project folder). PR A1 (2027-01-02) built the admin accounts and their sign-in; shops, subscriptions, payments and statistics follow in A2–A5.

- `PMS.Admin.Application` holds the use cases (`Features/<Area>/<UseCase>/`, the same vertical slices as the shop), its own MediatR pipeline (`AdminAuthorizationBehavior` first, then `ValidationBehavior`) and its access attributes. It uses `PMS.Application.Common` (repositories, exceptions, validation, `Common/Identity/UserEmails`) and never `PMS.Application.Features`.
- `PMS.Admin.Api` is the host: `https://localhost:5004` in Development, its own JWT key (`AdminJwt:Key`, issuer and audience `PMS.Admin`), the TOTP and QR services, the secret protector (ASP.NET Data Protection, keys in `AdminSecurity:KeysPath`, default `App_Data/keys`) and the command line (`Cli/AdminCli.cs`). It shares logging, the exception middleware and rate limits with the shop API through `PMS.Hosting`, and the database through `PMS.Infrastructure.AddPersistence`.
- No shop project references anything `PMS.Admin`; `AdminIsolationTests` checks it.

## Endpoints

Controller: `PMS.Admin.Api/Controllers/AuthController.cs` (`api/auth`). All but `login` need a token from the admin API.

| Method | Route | Request | Access | Returns |
|---|---|---|---|---|
| POST | `/api/auth/login` | `AdminLoginCommand` (`email`, `password`) | `[AllowAnonymousRequest]`, rate limit `auth` | `AdminSignInStepDto` (`stepToken`, `expiresAt`, `next` = `totpSetup` or `totpVerify`) |
| POST | `/api/auth/totp/setup` | `StartTotpSetupCommand` | `[AdminSignInStep(totpSetup)]`, rate limit `auth` | `AdminTotpSetupDto` (`qrCode` as a PNG data URI, `manualKey`, `issuer`, `accountName`) |
| POST | `/api/auth/totp/setup/confirm` | `ConfirmTotpSetupCommand` (`code`) | `[AdminSignInStep(totpSetup)]`, rate limit `auth` | `AdminSessionDto` (`token`, `expiresAt`, `admin`) |
| POST | `/api/auth/totp` | `VerifyTotpCommand` (`code`) | `[AdminSignInStep(totpVerify)]`, rate limit `auth` | `AdminSessionDto` |
| GET | `/api/auth/me` | `GetCurrentAdminQuery` | `[PlatformAdminOnly]` | `AdminProfileDto` (`id`, `email`, `name`, `lastLoginAt`) |
| POST | `/api/auth/change-password` | `ChangeAdminPasswordCommand` (`currentPassword`, `newPassword`) | `[PlatformAdminOnly]`, rate limit `auth` | `AdminSessionDto` (a new token for this session) |

A code may be sent with spaces (`123 456`); the controller keeps the digits.

## Command line

Run on the server, never over the web (there is no sign-up):

```bash
dotnet run --project src/Backend/PMS.Admin.Api -- platform-admin create --email <email> --name <name> [--password-stdin]
dotnet run --project src/Backend/PMS.Admin.Api -- platform-admin reset-2fa --email <email>
dotnet run --project src/Backend/PMS.Admin.Api -- platform-admin reset-password --email <email> [--password-stdin]
```

The password is typed twice, hidden, or read as one line from stdin; it is never an argument, so it never lands in the shell's history. `reset-2fa` makes the next sign-in set up two-step sign-in again; both resets end every session (`SessionVersion`).

## Use cases

- `Login` — checks the password; a wrong one counts towards the lockout. A locked account is told so only after the right password (so the lock says nothing to someone guessing). A disabled admin gets `AUTH.USER_DISABLED`. Returns a 5-minute step token for setting up or entering the code.
- `StartTotpSetup` — makes a new secret (160 bits), keeps it encrypted in `PendingTotpSecret`, returns the QR code and the key to type.
- `ConfirmTotpSetup` — the first code from the app turns two-step sign-in on (`TotpSecret`), and signs in.
- `VerifyTotp` — a later sign-in's code. Codes of the step before and after the current one are accepted (clock drift), never a step at or before `LastTotpStep`.
- `GetCurrentAdmin` — the signed-in admin.
- `ChangeAdminPassword` — needs the current password; ends every other session.
- `Provisioning/PlatformAdminProvisioning` — what the command line calls (create, reset 2FA, reset password).

Every success and security event is written to `PlatformAuditLog` (`PlatformAuditActions`: `admin.created`, `admin.signedIn`, `admin.totpEnabled`, `admin.totpReset`, `admin.passwordChanged`) and logged by admin id only.

## Tokens and access

- **Step token** (`kind=step`, `purpose=totpSetup|totpVerify`, 5 minutes) — only for the code step it was issued for.
- **Session token** (`kind=session`, 8 hours, `AdminJwt:ExpiryMinutes`) — for everything else; carries the admin's `SessionVersion` (`sv`).
- Every request declares exactly one of `[PlatformAdminOnly]`, `[AdminSignInStep(purpose)]` or `[AllowAnonymousRequest]` (only `AdminLoginCommand`). `AdminAuthorizationBehavior` checks the token's kind and purpose, that the admin exists, is active, has two-step sign-in on (for a session) and that `sv` still matches; an undeclared request → 403 `PLATFORM.FORBIDDEN`.
- A shop's token never works here and an admin's never works in the shop API: different keys, issuers and audiences.

## Tables

- `PlatformAdmins` — the accounts (email unique, and never a shop user's email: `UserEmails.IsTakenAnywhereAsync` checks both tables). TOTP secrets are stored encrypted.
- `PlatformAuditLog` — append-only.
- Neither is tenant-scoped. `scripts/db/roles.sql` keeps the shop's database login (`pms_app`) away from them, except the `Email` column for the uniqueness check, and lets the admin's login (`pms_admin`) read every table but write only these two.

## Business rules

| Rule | Code | Where |
|---|---|---|
| Wrong email or password | `AUTH.INVALID_CREDENTIALS` (400) | `AdminLoginCommandHandler` |
| 5 wrong passwords or codes lock the account for 15 minutes | `PLATFORM.ACCOUNT_LOCKED` (param `minutes`) | `Common/Accounts/AdminSignIns`, `AdminAccountRules` |
| A wrong, expired or reused code | `PLATFORM.TOTP_INVALID` | `ConfirmTotpSetup`, `VerifyTotp` |
| Confirming a setup that was never started | `PLATFORM.TOTP_SETUP_NOT_STARTED` | `ConfirmTotpSetup` |
| A disabled admin | `AUTH.USER_DISABLED` (401) | login and `AdminAuthorizationBehavior` |
| A token from before a password change or 2FA reset | `AUTH.SESSION_CHANGED` (401) | `AdminAuthorizationBehavior` |
| A token of the wrong kind or purpose, or none | `AUTH.INVALID_TOKEN` (401) | `AdminAuthorizationBehavior` |
| A request with no access rule | `PLATFORM.FORBIDDEN` (403) | `AdminAuthorizationBehavior` |
| Wrong current password / the same new password | `AUTH.WRONG_PASSWORD` / `AUTH.PASSWORD_UNCHANGED` | `ChangeAdminPassword` |
| Password length 8–128 (`Domain/Common/PasswordRules`, same as shop users) | `VALIDATION.LENGTH_RANGE` | validators |
| An email already used by an admin or a shop user | `AUTH.EMAIL_TAKEN` | provisioning; the shop's registration and new users check admins too |

## Tests

`tests/PMS.Admin.Api.IntegrationTests` (sign-in, setup, codes reused, lockout, rate limit, password change, provisioning; a fake clock for codes and locks), `tests/PMS.ArchitectureTests/AdminIsolationTests`, `tests/PMS.Api.IntegrationTests/PlatformAdminEmailTests` and `DatabaseRolesScriptTests`, and the admin app's Playwright run (`src/Frontend/e2e/admin`, `npm run e2e:admin`).
