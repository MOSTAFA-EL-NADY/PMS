# Subscriptions (web edition)

A shop pays PMS by the month or the year. Plan: `docs/subscriptions-plan.md` (in the project folder), PR A3 (2027-01-02); paying (InstaPay / Vodafone Cash, confirmed by hand) PR A4. The platform admin changes subscriptions from its own API (`PMS.Admin.Application`, see its README); this module is the shop's side. The desktop edition has none of it: its license is a signed file (`Features/DesktopSystem`).

## Endpoints (`PMS.Api/Controllers/SubscriptionController.cs`, `[WebOnly]`: 404 `SUBSCRIPTION.NOT_AVAILABLE` on the desktop)

| Method | Route | Request | Access | Returns |
|---|---|---|---|---|
| GET | `/api/subscription` | `GetMySubscriptionQuery` | `[AnyAuthenticatedUser]`, `[AllowedWithoutSubscription]` | `MySubscriptionDto`: status, plan and prices (with the yearly saving, worked out on the server), PMS support, and the platform's payment accounts for users with `settings.manage` only |
| GET | `/api/subscription/payments` | `GetMySubscriptionPaymentsQuery` (paged, 10 a page) | `settings.manage`, `[AllowedWithoutSubscription]` | `PagedResult<SubscriptionPaymentDto>`, newest first |
| POST | `/api/subscription/payments` | `ReportSubscriptionPaymentCommand` (`clientRequestId`, `method`, `cycle`, `amount`, `reference`, `payerNumber`) | `settings.manage`, `[AllowedWithoutSubscription]` | the saved `SubscriptionPaymentDto` (`pending`); a second press with the same id returns it |
| GET | `/api/public/support` | `GetSupportInfoQuery` | `[AllowAnonymousRequest]`, rate limit `auth` | `SupportInfoDto` (phone, WhatsApp, email): the sign-in page of a suspended shop shows it |
| GET | `/api/public/plans?page=&pageSize=10` | `GetPublicPlansQuery` (paged) | anonymous, rate limit `public` (60 a minute per address) | `PublicPlansDto`: the public, active plans (`PlanPriceDto`, the yearly saving worked out here), `trialDays`, `graceDays`, `support` — the landing page |

`/api/auth/me` (and the register and change-password answers) carry `subscription` (`SubscriptionStatusDto`: `state`, `planCode`, `cycle`, `endsAt`, `graceEndsAt`, `daysLeft`, `showWarning`); null on the desktop.

## Tables

- `Plans` — platform-wide (not tenant-scoped): `Code` (unique: `standard`, `internal`), `NameAr`, `NameEn`, `PriceMonthly`, `PriceYearly` (null: that cycle isn't offered), `CurrencyCode` (EGP), `IsPublic`, `IsActive`, `SortOrder`, xmin.
- `TenantSubscriptions` — tenant-scoped, one row per tenant (unique `TenantID`): `PlanId`, `Status` (`trial` / `active`), `BillingCycle` (`monthly` / `yearly` / `none`), `TrialEndsAt`, `CurrentPeriodEnd` (null: no end), xmin.
- `PlatformSettings` — one row (`PlatformSettings.SingletonId`): `TrialDays` (14), `GraceDays` (7), `InstaPayAccount`, `VodafoneCashNumber`, `PaymentAccountName`, `SupportPhone`, `SupportWhatsApp`, `SupportEmail`. Prices, accounts and support details are typed in the admin panel, never in this public repository.
- `SubscriptionPayments` — tenant-scoped: `ClientRequestId`, `Amount` (as sent), `CurrencyCode`, `Method` (`instapay` / `vodafoneCash`), `Reference` (normalized), `PayerNumber`, `Cycle`, `Status` (`pending` / `confirmed` / `rejected`), `ReportedByUserId` (composite FK to `Users`) or `RecordedByAdminId`, `DecidedByAdminId`, `DecidedAt`, `PeriodFrom`, `PeriodTo`, `RejectReason`, xmin. Partial unique indexes: `(Method, Reference)` where not rejected, `TenantID` where pending, `(TenantID, ClientRequestId)`. Migration `AddSubscriptionPayments`.
- Migration `AddPlansAndSubscriptions` makes both plans (no prices), the settings row, and gives every shop that was already here the internal plan, active, with no end: nobody is shut out the day it ships.
- `scripts/db/roles.sql`: the shops' login reads the tables, inserts a subscription (registration) and a reported payment, but never updates either; only `pms_admin` changes them (confirm, reject, record).

## Rules

| Rule | Code | Where |
|---|---|---|
| A new shop (web) starts a free trial of `standard` for `TrialDays`, in registration's transaction, on the cycle picked on the landing page (`RegisterRequest.BillingCycle`, default monthly; a cycle other than monthly or yearly → `VALIDATION.INVALID_OPTION`) | — | `RegisterTenantCommandHandler`, its validator |
| Where a shop stands is worked out on every request from its row, the clock and `GraceDays`, never by a job: trial / active until the end, grace for `GraceDays` after it, then expired; no row or no end = active; a suspended shop = suspended | — | `Domain/Subscriptions/SubscriptionState.Effective` |
| Expired: every request, query or command, is refused but the anonymous ones and `[AllowedWithoutSubscription]` ones (`GetCurrentUser`, `GetMySubscription`, `ChangeMyPassword`, `UpdateMyPreferences`, `ReportClientErrors`, `SyncOfflineSales`; fixed in `RequestAccessConventionTests`) | `SUBSCRIPTION.EXPIRED` (403, param `endedAt`) | `Common/Subscriptions/SubscriptionBehavior` (after authorization: a role's refusal comes first) |
| The subscription is read with the user in the same query on every request (`CurrentUserPermissions`), so an admin's change counts on the shop's next request | — | `Common/Security/CurrentUserPermissions` |
| The warning bar: 3 days before a trial ends, 7 before a paid period ends, and all through grace (`ShowWarning`, decided on the server) | — | `Common/Subscriptions/SubscriptionStatusBuilder` |
| Offline sales made before the end still sync (money taken, goods gone); the till rings up no new offline sale once the device's clock passes `graceEndsAt` | — | `SyncOfflineSales` is allowed; `features/pos/pos.component.ts` |
| Payment accounts only for `settings.manage`; everyone else is told to ask the owner | — | `GetMySubscriptionQueryHandler` |
| Paying is the owner's: reporting and the list need `settings.manage` (a cashier gets 403) | `AUTH.FORBIDDEN` | `[RequiresPermission]` |
| One payment waits at a time per shop (checked, then the partial unique index settles two at once) | `SUBSCRIPTION_PAYMENT.PENDING_EXISTS` | `ReportSubscriptionPaymentCommandHandler` |
| A transfer's reference is reported once across every shop, until PMS rejects it; compared without spaces or dashes, in upper case | `SUBSCRIPTION_PAYMENT.REFERENCE_USED` (param `reference`) | `Common/Subscriptions/SubscriptionPaymentReferences` (the one place here past the tenant filter, yes or no only) |
| The cycle must have a price in the shop's plan; the method must have a PMS account; a plan with no billing cycle has nothing to pay | `SUBSCRIPTION_PAYMENT.CYCLE_UNAVAILABLE` / `METHOD_UNAVAILABLE` / `NOTHING_TO_PAY` | handler |
| Method, paid cycle, amount (> 0, money precision), reference (required), payer number (required) | `VALIDATION.*` | `Common/Subscriptions/SubscriptionPaymentFields` (shared with the admin's record) |
| The reference and the payer number never reach a log (ids and codes only) | — | handler |
| Emails (PR A5, sent by the admin API, each once through `PlatformNotices`): the shop's active Admins hear 3 days before a trial ends, 7 before a paid period ends, when it has ended, and when PMS confirms (until when) or rejects (why) their payment; PMS's admins hear of a reported payment. In the owner's language, dates in the shop's time zone, with a link to Settings → Subscription (`App:PublicUrl`). A failed email is logged with its kind only and changes nothing | — | `Common/Interfaces/ISubscriptionEmails`, `Infrastructure/Email/SubscriptionEmails`, `PMS.Admin.Application/Common/Notifications/SubscriptionNotifier` |

## Frontend

The public landing page `features/landing` (web, signed out, on `/`) reads `api/public/plans` and links to `/register?cycle=…`; the sign-up shows the chosen cycle and sends it.

`core/subscription/` (API, models, `subscriptionGuard` on the shell's children, `renewPageGuard`), the interceptor sends a 403 `SUBSCRIPTION.EXPIRED` to `/subscription/renew`, the shell reloads `/me` and shows the warning bar (owner and managers), `features/subscription/renew.component.ts` (outside the shell: status, prices, payment accounts or "ask the owner", support, "Check again", sign out, language), Settings → Subscription (`shared/components/subscription/subscription-summary.component.ts`; for the owner, `subscription-payments.component.ts` under the accounts: the "I sent the money" form, the payment that waits, and the payments sent before with their status, how long they paid for or why PMS didn't accept them), and the sign-in page shows PMS support under the "suspended" message.

## Tests

`tests/PMS.Application.UnitTests/Subscriptions/SubscriptionStateTests` (every step by the clock, the warning, the yearly saving), `tests/PMS.Api.IntegrationTests/SubscriptionTests` (trial at registration, grace works, expired refuses every role but the renewal page, the admin's change counts at once, grace days count for every shop, a shop with no row is never locked), `DesktopEditionTests.Subscriptions_AreWebOnly`, `DatabaseRolesScriptTests`, `tests/PMS.Api.IntegrationTests/SubscriptionPaymentTests` (report, second press, one pending, a reference across shops and freed by a rejection, cycle and method refused, expired shop can report, cashier refused, four presses at once, paged list), `SubscriptionPaymentRulesTests`, `PublicPlansTests` (the public plans and saving, a private plan hidden, the cycle kept on the trial, a cycle that can't be paid refused), and Playwright `e2e/landing.spec.ts` (visitor, phone, signed-in user, en + ar), `e2e/admin/admin-landing.spec.ts` (the admin's prices on the landing page, yearly picked and kept on the trial, en + ar), `e2e/admin/admin-subscriptions.spec.ts` (admin ends a shop's period → its owner lands on the renewal page → the admin adds a month → "Check again" opens the shop, en + ar) and `e2e/admin/admin-payments.spec.ts` (expired owner reports on the renewal page → admin confirms on Payments → the shop opens; a second payment rejected with a reason the owner reads, en + ar).
