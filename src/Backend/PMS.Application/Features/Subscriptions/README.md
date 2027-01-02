# Subscriptions (web edition)

A shop pays PMS by the month or the year. Plan: `docs/subscriptions-plan.md` (in the project folder), PR A3 (2027-01-02). The platform admin changes subscriptions from its own API (`PMS.Admin.Application`, see its README); this module is the shop's side. The desktop edition has none of it: its license is a signed file (`Features/DesktopSystem`).

## Endpoints (`PMS.Api/Controllers/SubscriptionController.cs`, `[WebOnly]`: 404 `SUBSCRIPTION.NOT_AVAILABLE` on the desktop)

| Method | Route | Request | Access | Returns |
|---|---|---|---|---|
| GET | `/api/subscription` | `GetMySubscriptionQuery` | `[AnyAuthenticatedUser]`, `[AllowedWithoutSubscription]` | `MySubscriptionDto`: status, plan and prices (with the yearly saving, worked out on the server), PMS support, and the platform's payment accounts for users with `settings.manage` only |
| GET | `/api/public/support` | `GetSupportInfoQuery` | `[AllowAnonymousRequest]`, rate limit `auth` | `SupportInfoDto` (phone, WhatsApp, email): the sign-in page of a suspended shop shows it |

`/api/auth/me` (and the register and change-password answers) carry `subscription` (`SubscriptionStatusDto`: `state`, `planCode`, `cycle`, `endsAt`, `graceEndsAt`, `daysLeft`, `showWarning`); null on the desktop.

## Tables

- `Plans` — platform-wide (not tenant-scoped): `Code` (unique: `standard`, `internal`), `NameAr`, `NameEn`, `PriceMonthly`, `PriceYearly` (null: that cycle isn't offered), `CurrencyCode` (EGP), `IsPublic`, `IsActive`, `SortOrder`, xmin.
- `TenantSubscriptions` — tenant-scoped, one row per tenant (unique `TenantID`): `PlanId`, `Status` (`trial` / `active`), `BillingCycle` (`monthly` / `yearly` / `none`), `TrialEndsAt`, `CurrentPeriodEnd` (null: no end), xmin.
- `PlatformSettings` — one row (`PlatformSettings.SingletonId`): `TrialDays` (14), `GraceDays` (7), `InstaPayAccount`, `VodafoneCashNumber`, `PaymentAccountName`, `SupportPhone`, `SupportWhatsApp`, `SupportEmail`. Prices, accounts and support details are typed in the admin panel, never in this public repository.
- Migration `AddPlansAndSubscriptions` makes both plans (no prices), the settings row, and gives every shop that was already here the internal plan, active, with no end: nobody is shut out the day it ships.
- `scripts/db/roles.sql`: the shops' login reads the three tables and inserts a subscription (registration) but never updates one; only `pms_admin` changes them.

## Rules

| Rule | Code | Where |
|---|---|---|
| A new shop (web) starts a free trial of `standard` for `TrialDays`, in registration's transaction | — | `RegisterTenantCommandHandler` |
| Where a shop stands is worked out on every request from its row, the clock and `GraceDays`, never by a job: trial / active until the end, grace for `GraceDays` after it, then expired; no row or no end = active; a suspended shop = suspended | — | `Domain/Subscriptions/SubscriptionState.Effective` |
| Expired: every request, query or command, is refused but the anonymous ones and `[AllowedWithoutSubscription]` ones (`GetCurrentUser`, `GetMySubscription`, `ChangeMyPassword`, `UpdateMyPreferences`, `ReportClientErrors`, `SyncOfflineSales`; fixed in `RequestAccessConventionTests`) | `SUBSCRIPTION.EXPIRED` (403, param `endedAt`) | `Common/Subscriptions/SubscriptionBehavior` (after authorization: a role's refusal comes first) |
| The subscription is read with the user in the same query on every request (`CurrentUserPermissions`), so an admin's change counts on the shop's next request | — | `Common/Security/CurrentUserPermissions` |
| The warning bar: 3 days before a trial ends, 7 before a paid period ends, and all through grace (`ShowWarning`, decided on the server) | — | `Common/Subscriptions/SubscriptionStatusBuilder` |
| Offline sales made before the end still sync (money taken, goods gone); the till rings up no new offline sale once the device's clock passes `graceEndsAt` | — | `SyncOfflineSales` is allowed; `features/pos/pos.component.ts` |
| Payment accounts only for `settings.manage`; everyone else is told to ask the owner | — | `GetMySubscriptionQueryHandler` |

## Frontend

`core/subscription/` (API, models, `subscriptionGuard` on the shell's children, `renewPageGuard`), the interceptor sends a 403 `SUBSCRIPTION.EXPIRED` to `/subscription/renew`, the shell reloads `/me` and shows the warning bar (owner and managers), `features/subscription/renew.component.ts` (outside the shell: status, prices, payment accounts or "ask the owner", support, "Check again", sign out, language), Settings → Subscription (`shared/components/subscription/subscription-summary.component.ts`), and the sign-in page shows PMS support under the "suspended" message.

## Tests

`tests/PMS.Application.UnitTests/Subscriptions/SubscriptionStateTests` (every step by the clock, the warning, the yearly saving), `tests/PMS.Api.IntegrationTests/SubscriptionTests` (trial at registration, grace works, expired refuses every role but the renewal page, the admin's change counts at once, grace days count for every shop, a shop with no row is never locked), `DesktopEditionTests.Subscriptions_AreWebOnly`, `DatabaseRolesScriptTests`, and Playwright `e2e/admin/admin-subscriptions.spec.ts` (admin ends a shop's period → its owner lands on the renewal page → the admin adds a month → "Check again" opens the shop, en + ar).
