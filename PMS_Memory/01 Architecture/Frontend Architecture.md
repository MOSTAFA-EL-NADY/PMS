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
  services/     static-data.service.ts   ← mock data source, still used by most features
features/
  auth/         login/, register/
  dashboard/    dashboard.component.ts          (real: report summary/trend/products + sales history + low stock)
  pos/          pos.component.ts               (real API: scan, grid, checkout, split tender) + state/cart.store.ts (NgRx SignalStore) + state/sale-math.ts + receipt/receipt.component.ts (English-only printed receipt) + customer/ (sale customer bar, customer picker, recent customers kept for offline)
  sales/        sales.component.ts             (real API: sales history, sale detail, reprint, void) — route `/sales`
  catalog/
    products/   products.component.ts          (real API via catalog.api.ts)
  inventory/    inventory.component.ts          (real API via inventory.api.ts)
  reports/      reports.component.ts            (real: sales / products / stock tabs, paged tables)
  customers/    customers.component.ts          (real API via customers.api.ts) + customer-form/ (add/edit dialog, reused by the POS) + customer-detail/ (`/customers/:id`)
  purchases/    purchases.component.ts          (real API — list; po-editor/, po-detail/ with receive/close dialogs)
  suppliers/    suppliers.component.ts          (real API)
  pricing/      pricing.component.ts + promotion-form/   (real API — promotions.api.ts)
  returns/      returns.component.ts            (real API via returns.api.ts) + return-wizard/, return-slip/
  management/
    users/      users.component.ts              (mock)
    settings/   settings.component.ts           (mock, except Taxes → real default tax rate, Loyalty → loyalty-settings/)
    categories/ categories.component.ts         (real API)
    stores/     stores.component.ts             (real API via organization.api.ts)
shared/
  components/   shell/, sidebar/, topbar/, particle-canvas/, language-switcher/
  pipes/        locale-format.pipes.ts          (appDate, appNumber, money, appPercent)
  utils/        initials.ts
```
Also: `public/i18n/{en,ar}.json` (translations), `scripts/check-i18n.mjs`, `e2e/` + `playwright.config.ts` (Playwright suite).

This is flatter than the docs describe (`docs/product_management_structure.md` envisions `pos/components/{CheckoutView,PaymentComponent,ScannerInput}`, `inventory/{stock-adjustment,stock-transfer}`, `catalog/{product-editor,variant-matrix}`, `shared/ui-components/{BigButtons,TouchKeypad,ScannerFeedback}`) — those subcomponent breakdowns haven't been built out yet; each feature is currently a single top-level component.

## State management
- Docs specify **NgRx** for cart, session, and store-context state.
- **`@ngrx/signals` is installed** and used for the POS: `features/pos/state/cart.store.ts` (`CartStore`, root-provided SignalStore — cart lines, store context, tax rate, client order id). Session is still `AuthService` (signals); other features use plain services + signals. New cross-screen state should follow the `CartStore` pattern.

## Real vs. mock data
- `core/api/` + `core/models/` = real HTTP integration for **catalog** (`catalog.api.ts`), **inventory** (`inventory.api.ts`), **stores** (`organization.api.ts`), **POS, sales history/void + tax rate** (`pos.api.ts`), **returns** (`returns.api.ts`), **suppliers + purchase orders** (`purchasing.api.ts`) and auth/preferences (`auth.service.ts`).
- **Tunable numbers live in `core/config/app-constants.ts`** (page sizes, input maxlengths, timings, POS quick-cash steps, money scale) — never inline. Values that mirror a backend constant say which.
- Every API list is paged. Pickers that need the whole set (stores, categories, stockable variants, product media) use `ApiService.getAll()`, which reads page 1 at the max page size (200) and fetches any remaining pages in parallel — so the client methods still return plain arrays.
- `core/services/static-data.service.ts` = mock/static data, still the source for **users, settings (except Taxes and Loyalty)**. Pricing moved to the real API on 2026-12-16 (`promotions.api.ts`; the mock promotions were removed; the POS prices sales with `features/pos/state/pricing-engine.ts`, an exact mirror of the server's `PricingEngine`). Customers moved to the real API on 2026-12-16 (`customers.api.ts`; the mock list was removed). `/expenses` (`features/management/expenses`, 2026-11-21) is real from the start. (Dashboard and reports moved to the real API on 2026-11-21 via `core/api/reports.api.ts`; their mock data is gone.) (Purchases and suppliers moved to the real API on 2026-11-07; their mock data is gone.)
- Purchasing routes: `/purchases`, `/purchases/new`, `/purchases/:id`, `/purchases/:id/edit` (all lazy `loadComponent`). Shared styles for the two purchasing screens: `features/purchases/purchasing-shared.scss`.
- See [[Implementation Status]] for the authoritative per-feature breakdown.

## Localization (AR/EN)
Full picture, decisions and the new-feature checklist: [[Localization]].
- **Transloco** (`@jsverse/transloco`), configured in `app.config.ts`; translations in `public/i18n/{en,ar}.json` (served at `/i18n/*.json`)
- `core/i18n/language.service.ts` — active language signal; sets `<html lang dir>`; loaded before first render via `provideAppInitializer`. Language is **per user**: signed in → `user.preferredLanguage` wins; signed out → last choice on device (`localStorage pms_lang`) → browser language. Switching while signed in calls `PUT /api/auth/me/preferences`
- `core/i18n/error-message.service.ts` — `errors.message(e)` turns any API failure into translated text from its code (`errors.<CODE>`), with `fields.<name>` for `VALIDATION.*` messages. `ApiService` normalizes every failure to `ApiRequestError { errors: ApiError[], status }`; components must use `errors.message(e)`, never `e.message`
- `shared/components/language-switcher` — in the topbar and on login/register
- **RTL:** styles use logical properties (`margin-inline-start`, `inset-inline-end`, `text-align: start`…) — **don't write left/right**. Direction-specific icons get `class="flip-rtl"`. Font stack adds IBM Plex Sans Arabic after Inter
- `npm run i18n:check` fails if en/ar keys differ or a backend `ErrorCodes` constant has no translation
- Templates wrap their content in `<ng-container *transloco="let t">` and use `t('key')`; **never name a loop variable `t`** (it shadows the translate function). Client-side messages use `TranslocoService.translate()`. Keys are namespaced by feature (`auth.*`, `nav.*`, `products.*`, `inventory.*`, `stores.*`, `categories.*`) plus shared `common.*`, `fields.*`, `errors.*` — one file per language for now (Transloco scopes not used yet)
- **Translated:** every screen, real-API and mock. Mock data in `StaticDataService` separates UI **codes** (statuses, payment methods, promo types, return reasons/conditions, roles, weekday codes — translated via keys) from **data** (names, SKUs, categories — shown as-is); amounts/dates are raw numbers/ISO strings formatted by the pipes. The sidebar footer shows the signed-in user (name, translated role, tenant) and its sign-out button now really signs out. `shared/utils/initials.ts` builds initials in any script.
- **Any-language data:** don't restrict user input to `a-z` — use Unicode classes (`\p{L}\p{M}\p{N}`). The variant generator accepts `,` `،` `，` as separators. Login/register forms use `novalidate` (browser validation bubbles are in the browser's language, not the app's).
- **Formatting:** use `appDate` (`'date'` / `'dateTime'` / `'time'`), `appNumber`, `money`, `appPercent` (`LOCALE_PIPES` bundles them) from `shared/pipes/locale-format.pipes.ts` — **not** Angular's `date`/`number`/`currency` pipes (their locale is fixed at startup). Backed by `core/i18n/locale-format.service.ts` (cached `Intl` formatters): `en-US`, and `ar-EG-u-nu-latn` for Arabic (Arabic month names, **Western digits**). `money` uses the tenant currency from `user.currencyCode` (returned by login/register/`/me`). Printed receipts will stay English-only by decision

## Routing & guards
- `app.routes.ts` defines the route tree; `auth.guard.ts` protects authenticated routes; `auth.interceptor.ts` attaches the JWT to outgoing requests.
- `ShellComponent` wraps authenticated routes with `SidebarComponent` + `TopbarComponent`.

## Performance priorities
- The **POS module must load and be interactive first** — this is a hard architectural constraint, not a nice-to-have, because cashier checkout speed is the product's core value prop. Any lazy-loading or bundle-splitting change should be checked against this.
- **Protected media** (2026-12-16): uploaded images need the bearer token, so templates show them with `@if (url | mediaSrc | async; as src) { <img [src]="src"> }` — `shared/pipes/media-src.pipe.ts` over `core/media/media.service.ts` (HttpClient → `blob:` URL, one fetch per URL per session, cleared on sign-in/out, failures not cached). Never a plain `<img [src]>` for stored media.
- **Offline mode** (`core/offline/`): `ConnectivityService` + `connectivityInterceptor` (online = browser online and API answering), `offline-db.ts` (IndexedDB `pms-offline`), `OfflineSalesService` (queue + sync, started by `ShellComponent`); POS side in `features/pos/offline/` (catalog snapshot, `offlineOrder()`, `OfflineQueueDialogComponent`). No service worker yet — see [[Offline Sync]].

## Design system
All UI follows the dark POS-inspired theme — see [[Dark Theme Design System]] for the full token reference (colors, spacing, component rules).

**Shared UI patterns** (2026-12-16 polish): every list screen is page header → `.toolbar` → `.stat-strip` → `.card` table, all defined once in `styles.scss` (`.segmented`, `.stat-strip`, `.data-table` cell helpers, `.empty-state`, `.pager`). Feature `.scss` files keep only screen-specific rules — the old per-screen copies (`period-pills`, `status-tabs`, `summary-card`, `ret-kpi`, `promo-kpi`, `exp-kpi`, `summary-tile`, …) were removed. The shell no longer renders `ParticleCanvasComponent` (nor do login/register); the component file remains unused. See [[Dark Theme Design System]].

**Modals** (`.modal-panel` / `.modal-body` / `.modal-footer` in `styles.scss`): the panel is a flex column capped at `max-height: 90vh` with the body scrolling and header/footer pinned. Before this, a tall form grew the panel past the viewport and pushed the footer — including its Save button — off screen with no way to reach it. If you add a modal with a long form, don't reintroduce a fixed height or `overflow: hidden` on the body. Widen a specific modal with `.modal-sm/.modal-md/.modal-lg` or an inline `max-width` (the products and transfer-history modals do this).
