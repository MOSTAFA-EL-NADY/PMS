# Platform admin (PMS.Admin.Application + PMS.Admin.Api)

The panel for the people who run PMS, apart from every shop. Plan: `docs/admin-app-plan.md` (in the project folder). PR A1 (2027-01-02) built the admin accounts and their sign-in; PR A2 the shops and their users (list, detail, suspend and resume, turn a user off or on, password link, notes, timeline, search by email). PR A3 the subscriptions (a shop's plan, cycle and dates, the plans' prices, the platform settings). Payments and statistics follow in A4–A5.

- `PMS.Admin.Application` holds the use cases (`Features/<Area>/<UseCase>/`, the same vertical slices as the shop), its own MediatR pipeline (`AdminAuthorizationBehavior` first, then `ValidationBehavior`) and its access attributes. It uses `PMS.Application.Common` (repositories, exceptions, validation, `Common/Identity/UserEmails`) and never `PMS.Application.Features`.
- `PMS.Admin.Api` is the host: `https://localhost:5004` in Development, its own JWT key (`AdminJwt:Key`, issuer and audience `PMS.Admin`), the TOTP and QR services, the secret protector (ASP.NET Data Protection, keys in `AdminSecurity:KeysPath`, default `App_Data/keys`) and the command line (`Cli/AdminCli.cs`). It shares logging, the exception middleware and rate limits with the shop API through `PMS.Hosting`, and the database through `PMS.Infrastructure.AddPersistence`.
- No shop project references anything `PMS.Admin`; `AdminIsolationTests` checks it.
- **Reading across shops** goes only through `Common/CrossTenantReads.AcrossTenants()` (the one place the admin turns the tenant filter off; Semgrep's `IgnoreQueryFilters` rule excludes that file alone). The admin has no tenant of its own, so without it every shop query would come back empty. Writes keep the rows' own `TenantID`: an insert (a password link) sets it explicitly.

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

Shops (`Controllers/TenantsController.cs`, `api/tenants`) and users (`Controllers/UsersController.cs`, `api/users`), all `[PlatformAdminOnly]`:

| Method | Route | Request | Returns |
|---|---|---|---|
| GET | `/api/tenants?search=&state=active\|suspended&sort=name\|-createdAt…&page=&pageSize=` | `GetTenantsQuery` (paged, sorted on the server; search = shop name, slug or any of its users' email) | `PagedResult<TenantListItemDto>` (name, slug, state, owner, branches, users, products, signed up, last sign-in) |
| GET | `/api/tenants/{id}` | `GetTenantQuery` | `TenantDetailDto` (the same figures, active users, contact, currency, time zone, last sale, suspended since and why) |
| POST | `/api/tenants/{id}/suspend` | `SuspendTenantCommand` (`reasonCode`: `nonPayment`, `ownerRequest`, `abuse`, `other`; `note` optional) | `TenantDetailDto` |
| POST | `/api/tenants/{id}/resume` | `ResumeTenantCommand` (`note` optional) | `TenantDetailDto` |
| GET | `/api/tenants/{id}/events` | `GetTenantEventsQuery` (paged, newest first) | `PagedResult<TenantEventDto>` (action, admin, the user it was about, reason, note) |
| GET / POST | `/api/tenants/{id}/notes` | `GetTenantNotesQuery` / `AddTenantNoteCommand` (`text`) | `PagedResult<TenantNoteDto>` / `TenantNoteDto` |
| GET | `/api/tenants/{id}/users?search=` | `GetTenantUsersQuery` (paged) | `PagedResult<TenantUserDto>` (name, email, role, branch, on or off, last sign-in) |
| POST | `/api/tenants/{id}/users/{userId}/disable` · `/enable` | `SetTenantUserActiveCommand` | `TenantUserDto` |
| POST | `/api/tenants/{id}/users/{userId}/send-reset` | `SendTenantUserPasswordLinkCommand` | nothing (the user gets the shop's usual reset email; the admin never sees a password or the link) |
| GET | `/api/users?email=` | `SearchUsersQuery` (paged; at least 3 letters) | `PagedResult<UserSearchResultDto>` (the user and their shop) |
| PUT | `/api/tenants/{id}/subscription` | `ChangeTenantSubscriptionCommand` (`planId`, `cycle`: `monthly`, `yearly`, `none`; `note`) | `TenantDetailDto` (the dates stay; `none` = active with no end; a shop with no row gets one) |
| POST | `/api/tenants/{id}/extend` | `ExtendSubscriptionCommand` (`months` 1–36 **or** `until`, a day in the shop's main time zone, may be past; `note`) | `TenantDetailDto` (months count from when it ends now, or from now if that passed; a trial becomes paid) |
| POST | `/api/tenants/{id}/trial` | `StartTrialCommand` (`days` 1–365, `note`) | `TenantDetailDto` |
| GET / PUT | `/api/plans` · `/api/plans/{id}` | `GetPlansQuery` (paged) / `UpdatePlanCommand` (names ar + en, prices or null, `isPublic`, `isActive`) | `PlanDto` (with its shop count and the yearly saving) |
| GET | `/api/payments` | `GetPaymentsQuery` (paged; `status` pending/confirmed/rejected, `tenantId`, `method`, `search` = reference or shop name, `sort` reportedAt/amount/decidedAt) | `PagedResult<PlatformPaymentDto>` (with the shop's plan price for the cycle and whether the amount differs) |
| GET | `/api/payments/summary` | `GetPaymentsSummaryQuery` | `PaymentsSummaryDto`: waiting count, confirmed in the last 30 days (count, total by currency), over every shop |
| POST | `/api/payments/{id}/confirm` | `ConfirmPaymentCommand` (`note`) | `PlatformPaymentDto`; the shop's period moves on by the payment's cycle from when it ends (a trial's end too), or from now if it has ended; the shop is active again |
| POST | `/api/payments/{id}/reject` | `RejectPaymentCommand` (`reason`, required, the owner sees it) | `PlatformPaymentDto`; the period stays; the reference is free again |
| POST | `/api/payments` | `RecordPaymentCommand` (`tenantId`, `method`, `cycle`, `amount`, `reference`, `payerNumber`?, `note`) | `PlatformPaymentDto`, confirmed at once (money sent another way) |
| GET | `/api/stats/overview` | `GetOverviewStatsQuery` (PR A5, `Controllers/StatsController.cs`) | `OverviewStatsDto`: shops per subscription state, new shops in the last 30 days and the 30 before (with the percent change), trials and periods ending within 7 days, waiting payments, payments confirmed and monthly recurring revenue (one line per currency), active users, the shops' own sales (count, and amount per currency) |
| GET | `/api/stats/signups?days=30` | `GetSignupTrendQuery` (days 7–365) | `SignupTrendDto`: new shops per day in the platform's zone (Africa/Cairo), every day listed, zeros too, and the total |
| GET | `/api/stats/top-tenants?days=30&page=&pageSize=10` | `GetTopTenantsQuery` (paged on the server) | `PagedResult<TopTenantDto>`: the shops with the most sales (voided ones left out), then the highest amount |
| GET | `/api/tenants/{id}/stats?days=30` | `GetTenantStatsQuery` (days 7–365) | `TenantStatsDto`: the shop's sales, amount, average sale and the same for the days before (with percent changes), its last sale, and every day's sales in its own time zone |
| GET / PUT | `/api/settings` | `GetPlatformSettingsQuery` / `UpdatePlatformSettingsCommand` (trial days 1–365, grace days 0–365, InstaPay, Vodafone Cash, account name, support phone, WhatsApp, email) | `PlatformSettingsDto` |

The shops list also takes `subscription=trial|active|grace|expired` (judged in the database with the same rule as `SubscriptionState.Effective`, `Common/Subscriptions/TenantSubscriptionFilters`) and sorts by `endsAt`; each row and the detail carry the subscription's state, cycle and end (`TenantSubscriptionDto` on the detail).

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

- `Tenants/GetTenants`, `GetTenant` — the figures are counted in the database for the shops on the page (`Features/Tenants/Common/TenantFigures`, grouped queries, no per-row subqueries); the owner is the shop's first Admin.
- `Tenants/SuspendTenant`, `ResumeTenant` — set `Tenants.IsActive`, `SuspendedAt`, `SuspendReasonCode`; the reason and note go in the audit row's `Details`.
- `Tenants/GetTenantEvents` — the shop's timeline: its `PlatformAuditLog` rows.
- `Tenants/GetTenantNotes`, `AddTenantNote` — notes only admins see (`PlatformTenantNotes`).
- `Users/GetTenantUsers`, `SetTenantUserActive`, `SendTenantUserPasswordLink`, `SearchUsers`.
- `Payments/GetPayments`, `GetPaymentsSummary`, `ConfirmPayment`, `RejectPayment`, `RecordPayment` (PR A4) — `Features/Payments/Common/PaymentPeriods.Confirm` moves a period on; `PaymentDecisions` allows a decision on a pending payment only, once.

- `Stats/GetOverviewStats`, `GetSignupTrend`, `GetTopTenants`, `Tenants/GetTenantStats` (PR A5) — aggregates in the database over every shop (`CrossTenantReads.AcrossTenants()`), grouped by the rows' own columns, never by a navigation; money is added up per currency, never across (`Stats/Common/StatsRules`: the period's days in a zone, `PercentChange`, `SoldBetween` without voided sales). A day is worked out with `PMS.Application/Common/Time/ReportDbFunctions.LocalDate` in the platform's zone, or in the shop's own for its stats.
- `Common/Notifications/SubscriptionNotifier` (PR A5) — the emails. Shops whose trial ends within 3 days, whose paid period ends within 7, or whose subscription has ended (within the grace days): their active Admins get one email each (`ISubscriptionEmails`, in their language, with a link to Settings → Subscription). A reported payment: every active platform admin gets one. It saves the `PlatformNotices` row first (unique `(Kind, Key)`), so an email goes once even if two servers run at the same moment; at most 200 a run. `PMS.Admin.Api/Services/SubscriptionNotificationService` runs it every `Notifications:IntervalMinutes` (10). Confirming or rejecting a payment emails the shop's Admins after the save (`Payments/Common/PaymentEmails`); a failed email is logged with its kind only and never undoes the decision.

Every success and security event is written to `PlatformAuditLog` (`PlatformAuditActions`: `admin.created`, `admin.signedIn`, `admin.totpEnabled`, `admin.totpReset`, `admin.passwordChanged`, `tenant.suspended`, `tenant.resumed`, `tenant.noteAdded`, `user.disabled`, `user.enabled`, `user.passwordLinkSent`, `subscription.changed`, `subscription.extended`, `subscription.trialStarted`, `plan.updated`, `settings.updated`, `payment.confirmed`, `payment.rejected`, `payment.recorded`; a subscription change or a payment keeps its before and after in the row's `From` / `To`) and logged by admin id only.

**What a suspension does in the shop app:** the shop's login answers 403 `AUTH.TENANT_SUSPENDED` after the right password (a wrong one still gets `AUTH.INVALID_CREDENTIALS`, so it tells a guesser nothing), every request of a signed-in user answers 401 `AUTH.TENANT_SUSPENDED` (`Common/Security/CurrentUserPermissions`, read from the database on every request), the shop app signs them out and its sign-in page says to contact PMS support, and forgot-password sends nothing. A user turned off gets `AUTH.USER_DISABLED` the same way.

## Tokens and access

- **Step token** (`kind=step`, `purpose=totpSetup|totpVerify`, 5 minutes) — only for the code step it was issued for.
- **Session token** (`kind=session`, 8 hours, `AdminJwt:ExpiryMinutes`) — for everything else; carries the admin's `SessionVersion` (`sv`).
- Every request declares exactly one of `[PlatformAdminOnly]`, `[AdminSignInStep(purpose)]` or `[AllowAnonymousRequest]` (only `AdminLoginCommand`). `AdminAuthorizationBehavior` checks the token's kind and purpose, that the admin exists, is active, has two-step sign-in on (for a session) and that `sv` still matches; an undeclared request → 403 `PLATFORM.FORBIDDEN`.
- A shop's token never works here and an admin's never works in the shop API: different keys, issuers and audiences.

## Tables

- `PlatformAdmins` — the accounts (email unique, and never a shop user's email: `UserEmails.IsTakenAnywhereAsync` checks both tables). TOTP secrets are stored encrypted.
- `PlatformAuditLog` — append-only; a shop's timeline is read by `(TenantId, CreatedAt)`.
- `PlatformTenantNotes` — admins' notes on a shop (`TenantId`, `AdminId`, `Text` up to `FieldLengths.AdminNote` = 1000; index `(TenantId, CreatedAt desc)`).
- `Tenants.SuspendedAt`, `Tenants.SuspendReasonCode` (migration `AdminTenantManagement`).
- `PlatformNotices` (PR A5) — each email sent once: `Kind` (`trialEnding`, `periodEnding`, `ended`, `paymentReported`), `Key` (the shop and the end date it is about, or the payment's id), `TenantId`, `CreatedAt`; unique `(Kind, Key)`. A new end date (an extension) makes a new key, so a reminder comes again for the new period.
- None of the admin's tables is tenant-scoped. `scripts/db/roles.sql` keeps the shop's database login (`pms_app`) away from them, except the `Email` column for the uniqueness check, and lets the admin's login (`pms_admin`) read every table but write only its own tables (the audit log by INSERT only) and these columns: `Tenants(IsActive, SuspendedAt, SuspendReasonCode, UpdatedAt)`, `Users(IsActive, UpdatedAt)`, and new rows plus `RevokedAt` on `PasswordResetTokens`. It can't change a shop's name, a user's password or anything the shop sells.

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
| A shop or a user of it that doesn't exist (a user of another shop too) | `PLATFORM.TENANT_NOT_FOUND`, `USER.NOT_FOUND` (404) | `Tenants/Common/TenantLookups` |
| Suspending a suspended shop / resuming an active one | `PLATFORM.TENANT_ALREADY_SUSPENDED` / `PLATFORM.TENANT_NOT_SUSPENDED` | `SuspendTenant`, `ResumeTenant` |
| A suspend reason outside the list; a note over 1,000 characters | `VALIDATION.INVALID_OPTION`, `VALIDATION.MAX_LENGTH` | validators |
| Turning off the shop's last active Admin | `USER.LAST_ADMIN` | `SetTenantUserActive` |
| A password link for a suspended shop, a user who is off, or a 4th in an hour | `PLATFORM.TENANT_SUSPENDED`, `PLATFORM.USER_INACTIVE`, `PLATFORM.RESET_LIMIT_REACHED` (param `max`, `Common/Identity/PasswordResetRules`) | `SendTenantUserPasswordLink` |
| A user search shorter than 3 letters | `VALIDATION.MIN_LENGTH` (param `minLength`) | `SearchUsersValidator` |
| A plan that's off (unless the shop is already on it), or a cycle it has no price for | `PLATFORM.CYCLE_UNAVAILABLE` (param `cycle`) | `ChangeTenantSubscription` |
| No such plan | `PLATFORM.PLAN_NOT_FOUND` (404) | `ChangeTenantSubscription`, `UpdatePlan` |
| Extending or a trial for a shop with no subscription row | `PLATFORM.SUBSCRIPTION_MISSING` | `Features/Subscriptions/Common/SubscriptionLookups` |
| Extending a subscription with no billing cycle | `PLATFORM.SUBSCRIPTION_HAS_NO_END` | `ExtendSubscription` |
| Extending with both or neither of `months` and `until` | `VALIDATION.INVALID_OPTION` | `ExtendSubscriptionValidator` |
| Confirming or rejecting a payment that isn't pending; two confirmations at the same moment (the payment's xmin refuses the second: the period moves once) | `SUBSCRIPTION_PAYMENT.ALREADY_DECIDED` (param `status`) | `Payments/Common/PaymentDecisions` |
| No such payment | `SUBSCRIPTION_PAYMENT.NOT_FOUND` (404) | `Payments/Common/PaymentRows` |
| Recording a reference any shop already has (not rejected) | `SUBSCRIPTION_PAYMENT.REFERENCE_USED` | `RecordPayment` (checked again if the unique index refuses the save) |
| Rejecting without a reason | `VALIDATION.REQUIRED` | `RejectPaymentValidator` |
| A stats period outside 7–365 days | `VALIDATION.BETWEEN` (params `min`, `max`) | `Stats/Common/StatsRules.ValidDays`, the stats validators |
| Stats for a shop that doesn't exist | `PLATFORM.TENANT_NOT_FOUND` (404) | `GetTenantStats` |

## Tests

`tests/PMS.Admin.Api.IntegrationTests` (sign-in, setup, codes reused, lockout, rate limit, password change, provisioning; a fake clock for codes and locks; `AdminTenantTests` and `AdminTenantUserTests` for A2, with more shops than one page; `AdminSubscriptionTests` for A3; `AdminPaymentTests` for A4: confirm from a trial's end, from now when expired, reject and reuse the reference, record, four confirmations at once, list and figures against the database; `AdminStatsTests` for A5: the overview against the database's own count, the busiest shops over more than one page, a shop's days against the days before, every day of the sign-ups listed, reminders sent once in the owner's language and again for a new end, the admins told of a payment, the owner told of a decision), `tests/PMS.Api.IntegrationTests/TenantSuspensionTests`, `tests/PMS.ArchitectureTests/AdminIsolationTests`, `tests/PMS.Api.IntegrationTests/PlatformAdminEmailTests` and `DatabaseRolesScriptTests`, and the admin app's Playwright run (`src/Frontend/e2e/admin`, `npm run e2e:admin`).
