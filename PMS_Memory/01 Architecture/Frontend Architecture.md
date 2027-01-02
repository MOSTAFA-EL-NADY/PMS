---
tags: [architecture, frontend]
---

# Frontend Architecture

Angular 20, **standalone components only** (no NgModules). Routing in `app.routes.ts`; authenticated routes are children of `ShellComponent` (sidebar + topbar layout). Routes use `loadComponent()` for lazy loading. Default route → `/dashboard`.

## Actual structure (`src/Frontend/src/app/`)

```
app.component.ts, app.config.ts, app.routes.ts
core/
  api/          api.service.ts (base HTTP wrapper → ApiRequestError), catalog.api.ts, inventory.api.ts, organization.api.ts, pos.api.ts (PosApi, TaxRateApi)
  auth/         auth.service.ts, auth.guard.ts, auth.interceptor.ts
  i18n/         language.service.ts, error-message.service.ts, locale-format.service.ts, transloco-loader.ts
  models/       auth.models.ts, catalog.models.ts, inventory.models.ts
features/
  auth/         login/, register/
  dashboard/    dashboard.component.ts          (real: report summary/trend/products + sales history + low stock)
  pos/          pos.component.ts               (real API: scan, grid, checkout, split tender) + state/cart.store.ts (NgRx SignalStore) + state/sale-math.ts + receipt/receipt.component.ts (English-only printed receipt) + customer/ (sale customer bar, customer picker, recent customers kept for offline)
  sales/        sales.component.ts             (real API: sales history, sale detail, reprint, void) — route `/sales`
  catalog/
    products/   products.component.ts          (real API via catalog.api.ts)
  inventory/    inventory.component.ts          (real API via inventory.api.ts; branch picker `?store=`, server-paged table)
                overview/inventory-overview.component.ts (figures from GET /api/inventory/overview)
  reports/      reports.component.ts            (real: sales / products / stock tabs, paged tables)
  customers/    customers.component.ts          (real API via customers.api.ts) + customer-form/ (add/edit dialog, reused by the POS) + customer-detail/ (`/customers/:id`)
  purchases/    purchases.component.ts          (real API — list; po-editor/, po-detail/ with receive/close dialogs)
  suppliers/    suppliers.component.ts          (real API)
  pricing/      pricing.component.ts + promotion-form/   (real API — promotions.api.ts)
  returns/      returns.component.ts            (real API via returns.api.ts) + return-wizard/, return-slip/
  management/
    users/      users.component.ts              (real API via users.api.ts, 2026-12-18) + user-form/ (add/edit with the role's permissions)
    settings/   settings.component.ts           (real API, every section: general-settings/, payment-settings/, discount-settings/, loyalty-settings/, receipt-settings/, Taxes, Security)
    categories/ categories.component.ts         (real API)
    stores/     stores.component.ts             (real API via organization.api.ts)
shared/
  components/   shell/, sidebar/, topbar/, particle-canvas/, language-switcher/
  pipes/        locale-format.pipes.ts          (appDate, appNumber, money, appPercent)
  utils/        initials.ts
```
Also: `public/i18n/{en,ar}.json` (translations), `scripts/check-i18n.mjs`, `e2e/` + `playwright.config.ts` (Playwright suite).

This is flatter than the docs describe (`docs/archive/product_management_structure.md` envisions `pos/components/{CheckoutView,PaymentComponent,ScannerInput}`, `inventory/{stock-adjustment,stock-transfer}`, `catalog/{product-editor,variant-matrix}`, `shared/ui-components/{BigButtons,TouchKeypad,ScannerFeedback}`) — those subcomponent breakdowns haven't been built out yet; each feature is currently a single top-level component.

## Error logging (2026-12-21)
`core/logging/`: `GlobalErrorHandler` (Angular `ErrorHandler`, still prints to the console) and `window` error / unhandled-rejection listeners feed `ClientLogService`, which sends browser errors to `POST /api/client-logs` for a signed-in user without a temporary password only: gathered 2 s, the same error on the same screen once a minute with a count, at most 20 a minute, up to 20 kept offline. The route is sent without its query string. Limits in `CLIENT_LOGS` (`app-constants.ts`, mirrors the backend's `LogLimits`). `ApiRequestError.traceId` holds the request's correlation id; `ErrorMessageService` shows `errors.COMMON.UNEXPECTED_WITH_REFERENCE` (with the reference) for an unexpected server error.

## State management
- Docs specify **NgRx** for cart, session, and store-context state.
- **`@ngrx/signals` is installed** and used for the POS: `features/pos/state/cart.store.ts` (`CartStore`, root-provided SignalStore — cart lines, store context, tax rate, client order id). Session is still `AuthService` (signals); other features use plain services + signals. New cross-screen state should follow the `CartStore` pattern.

## Real vs. mock data
- `core/api/` + `core/models/` = real HTTP integration for **catalog** (`catalog.api.ts`), **inventory** (`inventory.api.ts`), **stores** (`organization.api.ts`), **POS, sales history/void + tax rate** (`pos.api.ts`), **returns** (`returns.api.ts`), **suppliers + purchase orders** (`purchasing.api.ts`) and auth/preferences (`auth.service.ts`).
- **Tunable numbers live in `core/config/app-constants.ts`** (page sizes, input maxlengths, timings, POS quick-cash steps, money scale) — never inline. Values that mirror a backend constant say which.
- Every API list is paged. Pickers that need the whole set (stores, categories, stockable variants, product media) use `ApiService.getAll()`, which reads page 1 at the max page size (200) and fetches any remaining pages in parallel — so the client methods still return plain arrays.
- **No mock data left (2026-12-20):** `core/services/static-data.service.ts` was removed (nothing read it any more; the e2e scanner no longer allow-lists its strings). Settings → General (`general-settings` component: business name + phone via `PUT /api/settings/general/business`, read-only currency, main time zone) and Security (links to Users and `/change-password`) are real; Integrations was removed; Payment methods (`payment-settings`, 2026-12-21) and Receipts (`receipt-settings`, 2026-12-21) are real too. Users moved to the real API on 2026-12-18 (`users.api.ts`; RBAC phase 2). `/change-password` (`features/auth/change-password`, outside the shell) replaces a temporary password; `temporaryPasswordGuard` (`canActivateChild` on the shell) keeps such a user there, and the auth interceptor sends a 403 `AUTH.PASSWORD_CHANGE_REQUIRED` there too and signs out on 401 with `?reason=` (`AUTH.USER_DISABLED` / `AUTH.SESSION_CHANGED`, shown on the login page). After sign-in the app starts at `AuthService.landingRoute()`. **Phase 3 (2026-12-18):** `core/auth/screen-permissions.ts` maps each shell route to the permissions that open it; `screenGuard` (`canActivateChild`) redirects to the user's first allowed screen (`START_SCREENS`: dashboard for whoever has `reports.sales`, otherwise the POS), the `''` and `**` routes redirect there too, and the sidebar hides screens and empty groups. Buttons that need a permission are behind `auth.can(...)` (void, return, stock add/adjust/transfer/reorder point, supplier payments, receive, purchase invoice, loyalty adjust, report tabs with costs). The shell reloads `/me` on start, and a 403 `AUTH.FORBIDDEN` reloads it too, so a role change shows without signing in again. **Phase 4 (2026-12-19):** the POS hides the discount buttons without `pos.discount.manual`, holds a typed discount to the limit from `GET /api/pos/settings` (kept in the offline snapshot; `state/discount-limit.ts` mirrors the server), and shows a cashier only their own branch (`AuthService.boundStoreId`). Settings → Discounts is real (`discount-settings`). Sales history tells a cashier they see their own sales, and gives managers a "Needs review" filter, badge and "Mark as reviewed" for flagged offline sales. Pricing moved to the real API on 2026-12-16 (`promotions.api.ts`; the mock promotions were removed; the POS prices sales with `features/pos/state/pricing-engine.ts`, an exact mirror of the server's `PricingEngine`). Customers moved to the real API on 2026-12-16 (`customers.api.ts`; the mock list was removed). `/expenses` (`features/management/expenses`, 2026-11-21) is real from the start. (Dashboard and reports moved to the real API on 2026-11-21 via `core/api/reports.api.ts`; their mock data is gone.) (Purchases and suppliers moved to the real API on 2026-11-07; their mock data is gone.)
- **Time zones (2026-12-20):** `core/time/time-zone.service.ts` (`TimeZoneService`: `main()` from the session, `forStore(id)` from every store list `StoresApi.list` loads, kept in localStorage for offline tills) and `core/time/zoned-date.ts` (pure `yyyy-MM-dd` helpers: `todayIn`, `startOfDayIn`, `dateIn`, `addDays`…, unit-tested in `e2e/time-zones.unit.spec.ts`). Report periods are `yyyy-MM-dd` ranges turned into the zone's midnights only in `toReportRange(days, zone, storeId)`. `LocaleFormatService.date` / the `appDate` pipe show instants in the main zone, or the branch's when given (`appDate:'dateTime':zones.forStore(o.storeId)`), and a plain `yyyy-MM-dd` as that day in every zone. Never use the computer's zone (`new Date().getDate()`, `setHours(0…)`) for a business day. Pickers: `shared/components/time-zone-select`.
- Purchasing routes: `/purchases`, `/purchases/new`, `/purchases/:id`, `/purchases/:id/edit` (all lazy `loadComponent`). Shared styles for the two purchasing screens: `features/purchases/purchasing-shared.scss`.
- See [[Implementation Status]] for the authoritative per-feature breakdown.

## Localization (AR/EN)
Full picture, decisions and the new-feature checklist: [[Localization]].
- **Transloco** (`@jsverse/transloco`), configured in `app.config.ts`; translations in `public/i18n/{en,ar}.json` (served at `/i18n/*.json`)
- `core/i18n/language.service.ts` — active language signal; sets `<html lang dir>`; loaded before first render via `provideAppInitializer`. Language is **per user**: signed in → `user.preferredLanguage` wins; signed out → last choice on device (`localStorage pms_lang`) → browser language. Switching while signed in calls `PUT /api/auth/me/preferences`
- `core/i18n/error-message.service.ts` — `errors.message(e)` turns any API failure into translated text from its code (`errors.<CODE>`), with `fields.<name>` for `VALIDATION.*` messages. `ApiService` normalizes every failure to `ApiRequestError { errors: ApiError[], status }`; components must use `errors.message(e)`, never `e.message`
- `shared/components/language-switcher` — in the topbar and on login/register
- **RTL:** styles use logical properties (`margin-inline-start`, `inset-inline-end`, `text-align: start`…) — **don't write left/right**. Direction-specific icons get `class="flip-rtl"`. Font stack adds IBM Plex Sans Arabic after Inter
- **Data in any script:** user data (names, categories, SKUs, notes) gets `class="data"` — a global rule in `styles.scss` (`unicode-bidi: plaintext`, `text-align` pinned to the page direction) so each string keeps its own reading order and still lines up with its column; inline among translated words it goes in `<bdi>`, and as a translation param through `isolate()` (`shared/utils/bidi.ts`). The old per-component `.data` copies were removed (2026-12-19). Test: `e2e/bidi-alignment.spec.ts`.
- `npm run i18n:check` fails if en/ar keys differ or a backend `ErrorCodes` constant has no translation
- Templates wrap their content in `<ng-container *transloco="let t">` and use `t('key')`; **never name a loop variable `t`** (it shadows the translate function). Client-side messages use `TranslocoService.translate()`. Keys are namespaced by feature (`auth.*`, `nav.*`, `products.*`, `inventory.*`, `stores.*`, `categories.*`) plus shared `common.*`, `fields.*`, `errors.*` — one file per language for now (Transloco scopes not used yet)
- **Translated:** every screen, real-API and mock. Screens separate UI **codes** (statuses, payment methods, promo types, return reasons/conditions, roles, weekday codes — translated via keys) from **data** (names, SKUs, categories — shown as-is); amounts/dates are raw numbers/ISO strings formatted by the pipes. The sidebar footer shows the signed-in user (name, translated role, tenant) and its sign-out button now really signs out. `shared/utils/initials.ts` builds initials in any script; `shared/utils/sku.ts` builds SKUs from a name and attribute values in any script (product form, variant generator, purchase New item dialog).
- **Any-language data:** don't restrict user input to `a-z` — use Unicode classes (`\p{L}\p{M}\p{N}`). The variant generator accepts `,` `،` `，` as separators. Login/register forms use `novalidate` (browser validation bubbles are in the browser's language, not the app's).
- **Formatting:** use `appDate` (`'date'` / `'dateTime'` / `'time'`), `appNumber`, `money`, `appPercent` (`LOCALE_PIPES` bundles them) from `shared/pipes/locale-format.pipes.ts` — **not** Angular's `date`/`number`/`currency` pipes (their locale is fixed at startup). Backed by `core/i18n/locale-format.service.ts` (cached `Intl` formatters): `en-US`, and `ar-EG-u-nu-latn` for Arabic (Arabic month names, **Western digits**). `money` uses the tenant currency from `user.currencyCode` (returned by login/register/`/me`). Printed receipts will stay English-only by decision

## Desktop build (2026-12-22, PR #75)
- `ng build --configuration desktop` (`npm run build:desktop`) swaps in `environment.desktop.ts` (`edition: 'desktop'`); `core/desktop/edition.ts` exports `IS_DESKTOP`, the only edition check.
- Fonts (Inter, IBM Plex Sans Arabic) are bundled with `@fontsource` for both editions; Google Fonts are gone.
- `core/desktop/`: `DesktopStatusService` (`GET /api/desktop/status`), guards `desktopOnlyGuard` / `desktopSetupGuard`, the Electron bridge (`window.pmsDesktop`: printers, silent print, folder dialog) and `PrinterSettingsService` (receipt and label printer, kept on the device).
- Desktop-only routes: `/setup`, `/setup/recovery-key`, `/recover-password`; Settings sections Backups, License, Printers, Support; a license banner in the shell. `ConnectivityService` ignores `navigator.onLine` on desktop (offline = API unreachable). Receipts and labels print through the bridge when a printer is chosen.
- Desktop e2e: `playwright.desktop.config.ts`, `e2e/desktop/` (the normal e2e run ignores that folder).

## Admin app (2027-01-02, PR A1)
- `src/Frontend/projects/admin`: the platform admin's panel, a second Angular project in the same workspace (`angular.json` project `admin`; `npm run start:admin` on :4300, `build:admin` → `dist/admin`). It talks only to `PMS.Admin.Api` (:5004) and shares code with the shop app through the path alias `@pms/*` → `src/app/*` (ApiRequestError and error codes in `core/api/api-errors.ts`, `ErrorMessageService`, the Transloco loader, `styles.scss`).
- Screens: `/sign-in`, `/two-factor/setup` (QR + manual key + code), `/two-factor` (code), then inside `AdminShellComponent` (sidebar): `/home`, `/account` (change password). Guards: `guestGuard`, `stepGuard(purpose)`, `sessionGuard`. The session token lives in `sessionStorage` (`pms_admin_session`), the step token in memory only; the interceptor adds the token only to the admin API and sends a 401 back to sign-in with the reason.
- Its own translations (`projects/admin/public/i18n/{en,ar}.json`, language kept in `localStorage` `pms_admin_lang`, `<html dir>` follows it), its own title strategy (`… · PMS Admin`) and date pipe.
- Screens (PR A2): `/tenants` (list, search and filters in the address), `/tenants/:id` (tabs overview, users, timeline, notes in `?tab=`; suspend / resume dialog), `/users` (find anyone by email). Its own pipes `adminDate`, `adminNumber` and `admin-pager`; it reuses the shop's `SortHeaderComponent` and `DialogDirective` through `@pms/*`.
- Screens (PR A3): a Subscription tab on `/tenants/:id` (change plan/cycle, set end date, new trial), a subscription filter and column on `/tenants`, `/plans`, `/settings`; pipe `adminMoney`.
- Public landing page (web edition, 2027-01-02): `features/landing` on `/` for a signed-out visitor (`canMatch: landingMatch`, `core/subscription/landing.guard.ts`, placed before the shell route; a signed-in user or the desktop edition falls through to the shell's start page). Lazy, no shell or till code; reads `SubscriptionApi.publicPlans()`; its links carry `?cycle=` to `/register`, which shows the choice and sends `billingCycle`.
- Screens (PR A4): `/payments` and a Payments tab on `/tenants/:id`. (PR A5): `/home` is the statistics page (state cards that open the filtered Shops list, the last 30 days' figures, what needs a look, a new-shops chart and the busiest shops, period and page in `?days=&page=`), and a shop's Overview tab shows its sales (`admin-tenant-stats`, 30/90 days). `core/stats-api.service.ts`, `core/stats.models.ts`; `shared/admin-bar-chart.component.ts` (plain elements, no chart library, a label on every bar), pipes `adminDay` (a yyyy-MM-dd day as that day) and `adminPercent` (a change with its sign).
- Shop app (PR A3): `core/subscription/` (API, `subscriptionGuard` on the shell's children, `renewPageGuard`), `/subscription/renew` outside the shell, the shell's warning bar, Settings → Subscription (`shared/components/subscription/`), support details on the login page for a suspended shop; the interceptor sends 403 `SUBSCRIPTION.EXPIRED` to the renewal page.
- PR A4: admin `/payments` (waiting first, status pills, search, sort, figures from `api/payments/summary`; `features/payments/payment-table.component.ts` with the Confirm and Reject dialogs) and a Payments tab on `/tenants/:id` (with Record a payment); shop `shared/components/subscription/subscription-payments.component.ts` (the "I sent the money" form, the waiting payment, the history) under the payment accounts on the renewal page and Settings → Subscription.
- E2E: `playwright.admin.config.ts`, `e2e/admin/` (the normal run ignores that folder); it also starts the shop app (:4200) so a test sees what a suspended shop's owner sees; the global setup makes one admin per spec file with `platform-admin create --password-stdin`, and `e2e/admin/totp.ts` computes the codes an authenticator app would.

## Routing & guards
- `app.routes.ts` defines the route tree; `auth.guard.ts` protects authenticated routes; `auth.interceptor.ts` attaches the JWT to outgoing requests.
- `ShellComponent` wraps authenticated routes with `SidebarComponent` + `TopbarComponent`.

## Performance priorities
- The **POS module must load and be interactive first** — this is a hard architectural constraint, not a nice-to-have, because cashier checkout speed is the product's core value prop. Any lazy-loading or bundle-splitting change should be checked against this.
- **Protected media** (2026-12-16): uploaded images need the bearer token, so templates show them with `@if (url | mediaSrc | async; as src) { <img [src]="src"> }` — `shared/pipes/media-src.pipe.ts` over `core/media/media.service.ts` (HttpClient → `blob:` URL, one fetch per URL per session, cleared on sign-in/out, failures not cached). Never a plain `<img [src]>` for stored media.
- **Offline mode** (`core/offline/`): `ConnectivityService` + `connectivityInterceptor` (online = browser online and API answering), `offline-db.ts` (IndexedDB `pms-offline`), `OfflineSalesService` (queue + sync, started by `ShellComponent`); POS side in `features/pos/offline/` (catalog snapshot, `offlineOrder()`, `OfflineQueueDialogComponent`). No service worker yet — see [[Offline Sync]].

## Design system
All UI follows the dark POS-inspired theme — see [[Dark Theme Design System]] for the full token reference (colors, spacing, component rules).

**Modals** (`.modal-panel` / `.modal-body` / `.modal-footer` in `styles.scss`): the panel is a flex column capped at `max-height: 90vh` with the body scrolling and header/footer pinned. Before this, a tall form grew the panel past the viewport and pushed the footer — including its Save button — off screen with no way to reach it. If you add a modal with a long form, don't reintroduce a fixed height or `overflow: hidden` on the body. A `<form>` that wraps `.modal-body` and `.modal-footer` (the purchase New item dialog) is made a flex column by `.modal-panel > form`, so its body scrolls too (2026-12-18; before that the attribute rows pushed the prices and Save out of reach). The cap is also `90dvh`, so a phone's browser bar can't hide the footer. Widen a specific modal with an inline `max-width` (the products and transfer-history modals do this).

## Regression fixes (2026-12-22)

- **Bulk lists (2026-12-22):** `ApiService.getAll()` fetches at most `PAGE_FETCH_CONCURRENCY` (2) pages at once; `getAllByCursor()` / `cursorPages()` read bulk endpoints one page at a time. `PosOfflineCatalog.keepFresh()` keeps the till's copy up to date in place (whole once a day, else changes only).

## List screens (2026-12-24)

- **Address:** a list screen keeps its search, filters and page in the query string with `injectListUrl()` (`core/url/list-url.ts`): it reads them once in `ngOnInit` and writes them each time it loads, replacing the history entry. Defaults and page 1 are left out; an unknown value falls back to the default; a page past the last one loads the last. The sort is kept there too (`url.sort(columns)`).
- **Sorting:** Products, Inventory, Customers, Sales and Purchases have sortable headers (`th[appSort]`, `shared/components/sort-header`): one way, the other way, then the list's own order. The server sorts every row (`SortKeys<T>`, `ISortedQuery`). Their pager is `<app-report-pager>`, with first and last page.
- **Narrow screens:** list tables with `data-table cards` are cards up to 640 px (each value named by `data-label`, the sortable columns as buttons above) and leave out their `col-wide` columns between 641 and 1280 px.
- **Failed load:** `<app-load-error [message] (retry)>` (`shared/components/load-error`), never a bare message.
- **Figures:** null until they load and again when they fail, shown as "—"; a zero is only ever a real zero.
