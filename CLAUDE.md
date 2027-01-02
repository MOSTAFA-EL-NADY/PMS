# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Working Agreement — propose, get confirmation, then implement (MANDATORY)

**Never start implementing before the user has approved the plan.** This applies to every feature, behaviour change, refactor and bug fix that touches code, schema, configuration or dependencies — including bugs you discover yourself while working on something else.

1. **Explore first (read-only).** Reading code, docs and the vault, running existing tests and builds, and reproducing a bug are fine without asking.
2. **Post a proposal and stop.** Cover, in this order:
   - **Goal & scope** — what will be built, and what is explicitly *not* in scope.
   - **Approach** — the chosen strategy, the alternatives considered, and why you recommend this one.
   - **Code details** — every file to add or change, grouped by layer (Domain / Application use-case folder / Infrastructure / Api / Frontend core / feature / i18n / e2e), with the key types, interfaces, method signatures, endpoint contracts (request, response, error codes) and any entity, table or migration changes. Show short code sketches where the design isn't obvious.
   - **Data flow & edge cases** — how a request moves through the layers, failure paths, concurrency, multi-tenancy and offline implications.
   - **Localization** — new translation keys and error codes, RTL impact.
   - **Tests** — backend unit/integration tests and Playwright e2e scenarios to add.
   - **Docs** — which vault notes and `PMS-Project-Status.xlsx` rows will change.
   - **Risks & open questions** — anything the user must decide.
3. **Wait for an explicit go-ahead** ("go", "approved", "implement it", or similar). A question, a correction or a partial approval is *not* a go-ahead: revise the proposal and ask again. Don't write or edit code while waiting.
4. **Stay inside the approved plan.** If implementation needs a material change — a different approach, a schema change, a new dependency, files well outside the plan, or a newly found bug that needs fixing — stop, explain, and get confirmation before continuing.
5. **Report against the plan when done** — what was built, what deviated and why, test results, and what is left.

**Exempt** (no proposal needed): answering questions and explaining code; investigation that changes nothing; running tests or builds; git or PR actions the user asked for; trivial edits the user dictated exactly (a typo, one value, a wording change). When unsure whether something is trivial, treat it as needing a proposal.

---

## Project Overview

**Product Management System (PMS)** — Multi-tenant SaaS platform for retail POS, inventory, product catalog, reporting, and multi-store operations. Each tenant (client) shares a single deployment with full data isolation via TenantID.

**Stack:** .NET 10 Web API + Angular 20 + PostgreSQL  
**Architecture:** Clean Architecture (backend), Standalone Components with lazy loading (frontend)

---

## Commands

### Frontend

```bash
cd src/Frontend
npm install          # Install dependencies
npm start            # Dev server (ng serve, default http://localhost:4200)
npm run build        # Production build
npm test             # Unit tests (Karma)
npm run watch        # Build in watch mode
npm run i18n:check   # Fails if en/ar keys differ or a backend ErrorCodes value has no translation
npm run e2e          # Playwright: localization audit of every screen (en+ar) + feature tests; needs Postgres
npm run start:admin  # The platform admin's panel (projects/admin) on http://localhost:4300
npm run build:admin  # Its production build (dist/admin)
npm run e2e:admin    # Playwright for the admin panel (playwright.admin.config.ts): shop API + admin API + panel
```

### Backend

**First-time setup (secrets).** Nothing secret is committed. The API reads the DB connection string and the JWT signing key from **user-secrets** in Development (and from environment variables — `ConnectionStrings__Postgres`, `Jwt__Key` — everywhere else); it refuses to start, naming the command, if either is missing:

```bash
dotnet user-secrets set "ConnectionStrings:Postgres" "Host=localhost;Port=5432;Database=pms;Username=postgres;Password=<yours>" --project src/Backend/PMS.Api
dotnet user-secrets set "Jwt:Key" "<random, 32+ bytes — e.g. openssl rand -base64 48>" --project src/Backend/PMS.Api
```

**Email (password reset):** any SMTP service; the password is a secret too. Without `Email:Smtp:Host` the API writes each email as a JSON file to `src/Backend/PMS.Api/App_Data/mail` instead (development, tests, e2e). Outside Development `App:PublicUrl` (the web app's address, for links) is required:

```bash
dotnet user-secrets set "Email:Smtp:Host" "smtp-relay.brevo.com" --project src/Backend/PMS.Api
dotnet user-secrets set "Email:Smtp:Username" "<your SMTP login>" --project src/Backend/PMS.Api
dotnet user-secrets set "Email:Smtp:Password" "<your SMTP key>" --project src/Backend/PMS.Api
dotnet user-secrets set "Email:FromAddress" "<a sender address the service allows>" --project src/Backend/PMS.Api
```

**Logs (optional Seq):** without settings the API logs to the console and to `src/Backend/PMS.Api/App_Data/logs/`. To search them in a browser, run Seq (free for one user) and point the API at it: `docker run -d --name seq -e ACCEPT_EULA=Y -e SEQ_FIRSTRUN_NOAUTHENTICATION=true -p 5341:80 datalust/seq`, then `dotnet user-secrets set "Diagnostics:SeqUrl" "http://localhost:5341" --project src/Backend/PMS.Api` and open http://localhost:5341. Search a user's reference with `CorrelationId = 'ab12cd34ef56'`.

**Platform admin API (`PMS.Admin.Api`, https://localhost:5004):** its own user-secrets, a signing key of its own (never the shop's `Jwt:Key`), and the first admin made from the command line (there is no sign-up; the password is typed twice, hidden, or read from stdin with `--password-stdin`):

```bash
dotnet user-secrets set "ConnectionStrings:Postgres" "Host=localhost;Port=5432;Database=pms;Username=postgres;Password=<yours>" --project src/Backend/PMS.Admin.Api
dotnet user-secrets set "AdminJwt:Key" "<another random key, 32+ bytes>" --project src/Backend/PMS.Admin.Api
dotnet run --project src/Backend/PMS.Admin.Api -- platform-admin create --email <you@example.com> --name "<name>"
dotnet run --project src/Backend/PMS.Admin.Api -- platform-admin reset-2fa --email <email>       # lost phone
dotnet run --project src/Backend/PMS.Admin.Api -- platform-admin reset-password --email <email>
```

Integration tests need neither (Testcontainers or `PMS_TEST_POSTGRES`, and a throwaway key per run); `npm run e2e` starts the API in Development, so it uses your user-secrets. CI's e2e job passes both as env vars (the JWT key generated per run), and `AdminJwt__Key` for the admin API.

```bash
dotnet restore                          # Restore NuGet packages
dotnet build                            # Build entire solution
dotnet test                             # Run all tests
dotnet run --project src/Backend/PMS.Api  # Start API (Kestrel)
```

---

## Architecture

### Backend — Clean Architecture (5 Projects)

```
PMS.Domain          → Entities, ValueObjects (Money), Enums (OrderStatus), ITenantScoped interface
PMS.Application     → CQRS with MediatR, one folder per use case: Features/<Feature>/<UseCase>/ (+ Features/<Feature>/Common/)
PMS.Infrastructure  → ApplicationDbContext (EF Core/Npgsql), Generic Repositories, LocalFileStorageService (writes to App_Data/media, outside the web root; BarcodeGeneratorService and PaymentGatewayAdapter are planned, not built)
PMS.SharedKernel    → Shared DTOs (ProductVariantDTO, SaleTransactionDTO) — no business logic
PMS.Api             → Controllers (Pos, Inventory, Product, Report, User), Program.cs
PMS.Hosting         → What both web hosts share: Serilog setup, correlation ids, exception middleware, auth rate limits, secret reading (HostingSetup)
PMS.Admin.Application → The platform admin's use cases (Features/Auth/…), its own MediatR pipeline and access attributes
PMS.Admin.Api       → The platform admin's host: its own port (5004), JWT key (AdminJwt), 2FA (TOTP), CLI (platform-admin …)
```

**Use-case folders (vertical slices):** every command/query lives in its own folder under its feature, holding **everything that use case needs** — e.g. `Features/ProductManagement/CreateCategory/` contains `CreateCategoryCommand.cs`, `CreateCategoryCommandHandler.cs`, `CreateCategoryCommandValidator.cs`, and any mapping/helper used only by it. Files are named after their class. Namespace = folder (`PMS.Application.Features.ProductManagement.CreateCategory`). Code shared by several use cases of a feature goes in `Features/<Feature>/Common/`; code shared across features in `PMS.Application/Common/`. No `Commands/`, `Queries/` or `Handlers/` folders.

**Dependency flow:** Api → Application → Domain ← Infrastructure → Domain  
Admin.Api → Admin.Application → Application (its `Common` only, never `Features`) · both hosts → Hosting → Infrastructure. No shop project depends on anything `PMS.Admin` (`AdminIsolationTests`).  
Controllers dispatch MediatR commands/queries only — no business logic in controllers.  
Never access `ApplicationDbContext` directly from Application layer (use repository interfaces).

### Frontend — Angular 20 Standalone

```
src/app/
├── core/api/                ApiService (+ ApiRequestError), catalog/inventory/organization APIs
├── core/i18n/               LanguageService, ErrorMessageService, LocaleFormatService, Transloco loader
├── features/                Lazy-loaded route components
│   ├── pos/                 Primary cashier interface (loads first)
│   ├── catalog/products/
│   ├── inventory/
│   ├── dashboard/
│   ├── reports/, customers/, purchases/, suppliers/, pricing/, returns/
│   └── management/          users, settings, categories, stores
├── shared/components/       Shell (layout), Sidebar, Topbar, ParticleCanvas, LanguageSwitcher
└── shared/pipes/            appDate, appNumber, money, appPercent (locale-aware)
public/i18n/{en,ar}.json     Translations · e2e/ Playwright suite · scripts/check-i18n.mjs
```

Routing is in `app.routes.ts`. All authenticated routes are children of `ShellComponent` (sidebar + topbar layout). Routes use `loadComponent()` for lazy loading. Default route → `/dashboard`.

**Current state:** (desktop edition: see *Desktop offline edition* below) Auth, products/categories, inventory (branch picker + server-side overview figures), stores, the **POS** (scan, NgRx cart, checkout, split tender, printed receipt), **Sales history + void**, Settings (General: business name/phone, read-only currency, main time zone; Payment methods: card / wallet on or off; Taxes; Discounts; Loyalty; Categories; Receipts: header line, closing message, what prints, with a live preview; Security links) and **Users** (with temporary passwords and `/change-password`) use the real API; every Settings section is real (plan `docs/settings-completion-plan.md` in the project folder). No screen reads mock data any more (`StaticDataService` was removed 2026-12-20). The **whole UI is localized (English + Arabic RTL)** — see below.

---

## Multi-Tenancy

**Strategy:** Shared database, isolated by `TenantID`.

- All tenant-scoped entities implement `ITenantScoped` (have a **direct `TenantID` FK**) — including child tables (ProductVariants, SalesOrders, SalesOrderLines, Payments, InventoryStock, etc.). No "inherited-only" scope.
- FKs between tenant-scoped tables are **composite, including `TenantID`** — the DB rejects cross-tenant references
- EF Core global query filters auto-apply `WHERE TenantID = currentTenantId` on every query
- `SaveChanges` interceptor auto-sets `TenantID` on insert from the JWT claim
- Registration creates Tenant + admin User + first Store in one ACID transaction
- `Tenants.Slug` is unique-indexed for fast tenant resolution
- Single currency per tenant (`Tenants.CurrencyCode`, ISO 4217)
- Sales/offline tables use **UUID PKs** (offline devices generate IDs without collision)

---

## Localization (English + Arabic RTL) — required for every feature

PMS is bilingual. **No feature is done until it is fully localized.** Full reference and the definition-of-done checklist: `PMS_Memory/01 Architecture/Localization.md`.

**Decisions:** Transloco JSON on the frontend · the API returns **error codes, never user-facing text** (`{ code, devMessage, field?, params? }`; `devMessage` is English for logs only) · **no data translation** — user data is stored/shown as typed, in **any language** · language is **per user** (`Users.PreferredLanguage`), not per tenant · printed receipts English-only (their labels; Settings → Receipts' header line and closing message are data and print as typed, `core/settings/receipt-settings.service.ts`, kept on the device for offline) · reports follow the user's language · Arabic uses Western digits.

**Backend, for every new feature:**
- Every failure path → a constant in `PMS.SharedKernel/Common/ErrorCodes.cs`, thrown as `BusinessRuleException` (400) / `NotFoundException` (404) with params (`("sku", sku)`). Custom FluentValidation rules add `.WithErrorCode(ErrorCodes.X)`. Never `InvalidOperationException` for business rules (→ 500 `COMMON.UNEXPECTED`).
- Statuses/types/reasons go out as **stable codes**; amounts as numbers; dates as ISO/UTC — never display strings.
- User text accepts **any script**: no `a-z` regexes — use `\p{L}\p{M}\p{N}`. Add a multilingual round-trip test (pattern: `MultilingualDataTests`).

**Frontend, for every new screen/dialog:**
- Every label, button, placeholder, `title`, `aria-label`, empty/loading state and client-side message is a key in **both** `public/i18n/en.json` and `ar.json` (namespace = feature). Templates: `<ng-container *transloco="let t">` + `t('key')` — never name a loop variable `t`.
- Each new `ErrorCodes` value gets an `errors.*` translation in both files. Show API errors with `ErrorMessageService.message(e)`, never `e.message`.
- Translate codes from the API (`t('feature.status.' + code)`); show data as-is.
- Format with the locale pipes (`appDate`, `appNumber`, `money`, `appPercent` — `LOCALE_PIPES`), never `toFixed`/`toLocaleString`/`$`/Angular `date`.
- RTL-safe CSS: logical properties only (`*-inline-start/end`), `flip-rtl` on directional icons; check the screen in Arabic. Forms that validate themselves use `novalidate`.
- User data (names, categories, SKUs, notes) gets `class="data"` (global in `styles.scss`: each string takes its own direction, alignment pinned to the page) or, inline next to translated words, `<bdi>`; a name passed into a translation goes through `isolate()` (`shared/utils/bidi.ts`). Checked by `e2e/bidi-alignment.spec.ts`.

**Verify:** `npm run i18n:check`, add new routes/dialogs to `e2e/localization.spec.ts` and the feature's flow (with Arabic data) to `e2e/features.spec.ts`, then `npm run e2e` + `dotnet test`.

---

## Key Architectural Rules

**Backend:**
- All APIs must be `async`
- All queries must support pagination
- Use `Select` projections — never return full entities from queries
- Use `AsNoTracking()` for read-only queries
- Use `AsNoTracking()` for read-only queries; avoid N+1 queries
- Explicit transactions required for Sales, Returns, and Stock Adjustments
- Optimistic concurrency on `InventoryStock` (EF Core concurrency token)
- **Stock changes queue per branch, they don't clash.** Anything that changes a branch's stock takes that branch's lock first, in the same transaction and before it reads a stock row: a sale or an offline sale takes the branch's next receipt number (`IReceiptNumberAllocator`, an `UPDATE` of the `Stores` row) as its first step, and a void, an adjustment, a transfer (both branches, in id order) or a purchase receipt / supplier invoice calls `IBranchStockLock.LockAsync` (`FOR NO KEY UPDATE`, the lock that `UPDATE` takes; never `FOR UPDATE`, which also waits for every new row pointing at the branch and deadlocked two deliveries) before it saves anything. Two tills selling the same item then wait for each other instead of one getting 409 (regression B05). The xmin token on `InventoryStock` stays as the last guard.
- **Two identical saves at the same moment never give a 500** (regression B08, B13). A request that carries its own client id (sale, return, receipt, payment, points adjustment, customer) wraps its save in `UniqueRaces.OrExistingAsync`: the second request gets the row the first one saved. A value that must be unique (SKU, barcode, phone, email, supplier name) saves with `UniqueRaces.SaveCheckingAsync`, which runs the handler's own check again and throws its coded error (`PRODUCT.SKU_TAKEN`…); a new category runs once more and reuses the one just made. Whatever a unique index still refuses becomes 409 `COMMON.DUPLICATE` in the exception middleware, logged at Information. The POS sends a checkout refused with 409 once more, same id, after a random wait (`POS.checkoutRetryDelayMs`).
- **Cost is a weighted average.** Anything that puts units into stock at a cost (purchase receipt / invoice / import, restocked return, void) calls `Common/Inventory/InventoryCostAveraging.ApplyAsync` **before** it changes the stock rows, in the same transaction; it blends against the on-hand total of all stores and copies the primary variant's cost to `Products.BaseCost`. Adjustments and transfers don't move the cost. Sales snapshot `SalesOrderLines.UnitCost`; reports use it, never the current cost.
- **No secrets in source control** — connection strings, keys and passwords come from user-secrets (dev) or environment variables; `appsettings*.json` holds only non-secret settings. Obsidian plugin settings (`PMS_Memory/.obsidian/plugins/*/data.json`) are git-ignored for the same reason (they can hold tokens). `.gitleaks.toml` extends the default gitleaks rules with a `connection-string-password` rule (the defaults miss `Password=` inside connection strings; the dev values `postgres`/`test` are allowed) and allowlists only false positives: the generated `graphify-out/cache/` hashes and minified Obsidian plugin `main.js` bundles.
- **Uploaded media is never public** — it lives outside the web root and is served only by `MediaController` (`GET /uploads/{folder}/{tenantId}/{file}`, `[Authorize]`, owning tenant only, other tenant → 404). Don't add `UseStaticFiles` for it (the desktop edition's `UseDesktopWeb` serves only the Angular build's own folder, never media); the frontend shows media with the `mediaSrc` pipe (token-authenticated blob URLs), never a plain `src`.
- Centralized exception middleware — never expose stack traces; return unified `ApiResponse<T>` whose errors carry **codes** (see Localization)
- FluentValidation for all commands
- **Logging (Serilog, `PMS.Hosting/Logging/`, shared by both hosts, plan `docs/logging-plan.md`).** Console + a rolling compact-JSON file (`Diagnostics:FilePath`, default `App_Data/logs/pms-YYYYMMDD.json`, 30 days, 50 MB) + Seq when `Diagnostics:SeqUrl` is set (key `Diagnostics:SeqApiKey` is a secret). Levels live in `Serilog:MinimumLevel` (appsettings.json). Every request gets a correlation id (`CorrelationIdMiddleware`, `X-Correlation-Id`), which is on every line it writes and on error bodies as `traceId`; `RequestLogContextMiddleware` adds `TenantId`, `UserId`, `Role`; one summary line per request (path only, never the query string; slower than `Diagnostics:SlowRequestMilliseconds` = 2000 → Warning, 5xx → Error). Expected refusals (validation, business rules, not found) are Information with the **code only** — no stack trace, no message or params (they can hold a customer's phone or email); 401/403, wrong passwords and reset links, and 429 are Warning with the client IP; only unexpected failures are Error with the stack. **Never log** a password, token, email, phone, request body, query string or headers — log ids (`LoginCommandHandler` is the pattern; Semgrep `pms-log-secret` warns; `LoggingTests.NoPasswordTokenOrEmail_EverReachesALogLine` checks). Browser errors reach the log through `POST /api/client-logs` (`ReportClientErrorsCommand`, signed-in users only, rate-limited per user; frontend `core/logging/`). Hosts keep their own logger (`preserveStaticLogger: true`) — don't use Serilog's static `Log`.
- **Every command/query declares who may send it (RBAC).** Put exactly one of these on the request type: `[RequiresPermission(Permissions.X.Y)]` (keys in `PMS.SharedKernel/Security/Permissions`; one attribute = any of its keys, several = all), `[AnyAuthenticatedUser]` (lookups every role needs), or `[AllowAnonymousRequest]` (login, registration, forgot/reset password, PMS support's details for a suspended shop's sign-in page, the landing page's plans, and the desktop's setup status, restore at setup and recovery-key password reset only). `Common/Security/AuthorizationBehavior` runs first in the MediatR pipeline, before validation, and answers a missing permission with 403 `AUTH.FORBIDDEN`; an undeclared request is refused even for an Admin. Never check roles or permissions in a controller or handler. A new request also gets its row in `RequestAccessMatrixTests` (which roles may send it); a new permission key also needs its role defaults in `DefaultRolePermissions` and a migration that grants it to existing tenants. The user's permissions are read from the DB on every request, so the token never carries them.
- **Inside an allowed request, the role still shapes the answer (RBAC phase 4).** Cost and margin figures go out only with `catalog.cost.view` (else `null`; a screen that always shows cost must need a permission whose roles also hold it — `DefaultRolePermissionsTests`). A sales list without `sales.view.all` holds the caller's own sales, and a returns list (and its totals and detail) the returns the caller took. A cashier sells, collects and takes returns at their own branch only (`Common/Security/StoreBinding` → 403 `AUTH.STORE_NOT_ALLOWED`). **Payment methods:** card and wallet can be turned off (`PosSettings.CardEnabled` / `WalletEnabled`, `PosSettings.Accepts`; cash is always on, points follow Loyalty); online sales, collected balances and refunds by a method that is off get 400 `PAYMENT.METHOD_DISABLED`, an offline sale paid that way is recorded and flagged `payment-method-disabled`; the till, the collect dialog and the return wizard offer only `acceptedMoneyMethods(...)`. A manual discount needs `pos.discount.manual` and, without `pos.discount.unlimited`, stays within `PosSettings.MaxManualDiscountPercent` (`Domain/Pricing/ManualDiscountLimit`, mirrored by the POS's `state/discount-limit.ts`). An offline sale is never refused for these: it is recorded and flagged (`SalesOrders.NeedsReview`, `SaleReviewReasons`). Read the user's rights with `ICurrentUserPermissions`, never from the token. **Selling below cost** is one rule — `Domain/Pricing/BelowCost` (price < a cost that was entered; mirrored by `shared/utils/below-cost.ts`): it warns, never blocks, and only a user with `catalog.cost.view` sees cost or the warning (the POS sends `PosItemDto.Cost` to them only; the device's offline snapshot never stores cost).
- **Thin handlers (SRP) — validation runs before the handler.** Every command/query that takes input has a FluentValidation validator, executed by the MediatR pipeline (`Common/Behaviors/ValidationBehavior`) before the handler. Anything decidable from the request alone (required, ranges, formats, cross-field checks like cash tendered ≥ amount, duplicates within the request) belongs in the validator with `.WithErrorCode(...)` + `.WithState(...)` params — never an `if … throw` in the handler. Handlers only enforce rules that need state (DB lookups, stock, uniqueness against other rows) via `BusinessRuleException`/`NotFoundException`.
- **Totals come from the server, never from the screen.** Any count, sum, average or percentage shown to the user is computed by the API over all matching rows in the database (an aggregate query or endpoint), not by the frontend over the rows it happens to have loaded — a paged table shows 50 rows, its totals must still cover all of them. Percent changes and shares count too (`ReportMath.PercentChange` / `SharePercent`, sent in the DTO), and so does search: a paged screen searches and filters on the server, never over the page it holds. Tests prove it with more rows than one page (see `InventoryOverviewTests`, `ProductStockStatusTests`, `e2e/inventory-overview.spec.ts`, `e2e/products-stock.spec.ts`).
- **One stock status, judged per branch.** Low / out mean the same on every screen: each item at each branch against **that branch's** reorder point (`StockStatusCodes.For` — out at ≤ 0, low at ≤ the reorder point, default `InventoryStock.DefaultReorderPoint` = 15), and an active item never stocked at an active branch is out there (`InventoryControl/Common/StockPositions`). A list over every branch never judges the total: it reports per-branch counts (`StockStatusCodes.ForStores` — out only when out everywhere, low when any branch is low or out). The frontend shows the status the API sends; only the offline POS re-judges its own estimate with the same rule (`estimateStockStatus`). **A warehouse never sells:** the till doesn't list it and the API refuses it (400 `STORE.WAREHOUSE_CANNOT_SELL`; an offline sale there is recorded and flagged `warehouse-sale`). **The POS grid lists only items with stock on hand (> 0) at the selling store** — filtered in the database before paging (`PosItemProjection.InStockAt`, `SearchPosItemsQuery.InStockOnly`); a scan still finds a sold-out item and the till says it is out of stock; the offline copy asks for every item (`inStockOnly=false`) and hides the ones its estimate puts at zero.
- **Add up over joins, never over navigations inside GroupBy** (regression B04, B10, B11). EF Core turns `g.Sum(l => l.OriginalLine!.UnitCost)` or `g.Count(s => s.Variant!.IsActive)` into a subquery in the SELECT list, which PostgreSQL runs once per group: the year's sales trend summed the returns once per day (5.7 s). Project the rows through explicit `join`s into a flat shape (or group by the row's own columns first) and aggregate that. `QueryShapeTests` reads the SQL of the stock and report screens and fails on an aggregate inside a subquery. Stock figures come from `InventoryControl/Common/StockPositionStats` (stock rows added up, never-stocked positions counted as active items × active branches − active stock rows), never by grouping `StockPositions`; the stock list's count comes from there too, and a page past the middle is read from the end (`IPaginator.PaginateAsync(ordered, reversed, …)`). A short report (one row per category, branch) or one with a costly per-row figure (cost changes) is read once and paged in memory (`IPaginator.Paginate`), so the period isn't added up twice. The exception to joining: **sale lines never join the catalog** (`ProductVariants`, `Products`) in SQL — on a shop PostgreSQL has no statistics for yet it picks a nested loop that never ends. Group by the item, then look its names or category up separately (`GetCategorySales`; checked by `QueryShapeTests`).
- **Calendar days come from the business's time zones, never the computer's.** Each branch has `Stores.TimeZone` and the tenant a main `Tenants.TimeZone` (IANA ids, `Domain/Common/TimeZones`). On the server, anything that decides a day — report grouping, "today" for due dates and payment dates, aging — takes the zone from `Common/Time/IBusinessTimeZones` (`ForStoreAsync`: the branch's, else the main zone), never `DateTime.UtcNow.Date` or a zone the browser sends. On the frontend, periods are `yyyy-MM-dd` days turned into instants with `core/time/zoned-date.ts` in `TimeZoneService.forStore(storeId)` (the main zone for all branches), and instants are shown with `appDate` in the main zone or, for a branch's sale or return, `appDate:'dateTime':zones.forStore(o.storeId)`; a plain `yyyy-MM-dd` is shown as that day. Never `new Date().getDate()`, `setHours(0…)` or `toISOString().slice(0, 10)` for a business day.
- **Pagination is centralized.** A paged query implements `IPagedQuery` (`Common/Pagination`), its validator derives from `PagedQueryValidator<T>` (page 1–`Paging.MaxPage`, so the rows skipped still fit in 32 bits, and pageSize 1–`Paging.MaxPageSize` = 200 → coded 400, never silently clamped; `Paginator` works the offset out in 64 bits), and its handler builds the filtered, **ordered** query and returns `IPaginator.PaginateAsync(...)`. Handlers never call `Count`/`Skip`/`Take` for paging or construct `PagedResult` themselves. **Every** list endpoint is paged — lookups too (stores, categories, stockable variants, product media); frontend pickers that need the whole set read it with `ApiService.getAll()`, which walks the pages, at most `PAGE_FETCH_CONCURRENCY` (2) at a time so a scan or a save never queues behind them. **A set that can hold the whole catalog** (the till's offline copy, shelf labels, the stock exports) is never read that way: it has a bulk (cursor) endpoint instead — the request implements `ICursorQuery` (`Cursor`, `Limit` up to `Paging.MaxBulkPageSize` = 5,000; validator `CursorQueryValidator<T>`, a bad cursor → 400 `COMMON.INVALID_CURSOR`), the handler filters past `CursorKey.Of(cursor)` on a key the database can seek to (the variant id, or `(cost value, variant id)` for the stock lists) and takes the page with `CursorPaging.TakeAsync` (no COUNT, no OFFSET), and the frontend reads it with `ApiService.getAllByCursor()` / `cursorPages()`, one request at a time. The ordinary 200 cap stays for every other list. Routes: `pos/items/snapshot`, `product/bulk`, `report/inventory-valuation/bulk`, `report/slow-movers/bulk` (regression 2026-12-22, B01/B03/B06). The two stock exports are ordered by a total over all the stock, which every page adds up again, so they alone take a `limit` up to `Paging.MaxStockExportSize` (200,000; frontend `PAGE_SIZES.stockExport`) and are read whole in one request.
- **"Not sold since" is NOT EXISTS, never NOT IN.** `!soldIds.Contains(x)` over a subquery becomes `NOT IN (subquery)`, which PostgreSQL can't turn into an anti-join; once the ids outgrow `work_mem` it rescans them per row and times out (Slow Movers, 180 days, B02). Write `!lines.Any(l => l.VariantId == x.VariantId && …)` (`Reporting/Common/StockValueRows.SlowMovers`; `BulkListTests.SlowMovers_AreAnAntiJoin_NeverNotIn` checks the SQL). Value stock per item after adding its units up (`StockValueRows.Valuation`), not as a per-row sum that reads the variant inside the GROUP BY: EF turns that into one correlated subquery per sum.

**Frontend:**
- Standalone components only (no NgModules)
- **Screens and buttons follow the user's permissions (RBAC phase 3).** Every shell route's first segment has an entry in `core/auth/screen-permissions.ts` (`SCREEN_PERMISSIONS` — the permissions its main API call needs); `screenGuard` sends a user elsewhere and the sidebar hides it. A button whose request needs a permission is shown only with `auth.can('…')` (e.g. void → `sales.void`). The start page is `AuthService.landingRoute()`, never a hard-coded `/dashboard`. This only shapes the UI — the API checks every request.
- SKUs built from a name and attribute values go through `shared/utils/sku.ts` (`buildSku`, `skuPrefixFromName`, `uniqueSku`) — product form, variant generator and the purchase New item dialog share it. Every word keeps its place, in any script, with `-` between words and parts (`بنطلون ميلتون` + L + كحلي → `بنطلون-ميلتون-L-كحلي`); Arabic stays Arabic (the scanner reads the barcode, not the SKU). Saved SKUs are never rewritten. Show a SKU in `<bdi>` (direction auto) or `.data`, and its input with `dir="auto"` — never `dir="ltr"`, which puts an Arabic SKU's words in reverse order.
- **List screens keep their place and never show a made-up zero.** A list's search, filters and page live in the address through `injectListUrl()` (`core/url/list-url.ts`), so Back and reload show the same rows. A screen or part that failed to load shows `<app-load-error [message] (retry)>` with "Try again". A figure is `null` until it loads (and when it fails) and shows as "—", never 0.
- **Lists sort on the server.** A sortable column is `<th appSort="code" [sort]="sort()" (sortChange)="setSort($event)">` (`shared/components/sort-header`; `descFirst` for numbers and dates). The query implements `ISortedQuery` (`Sort`: a code, "-" first for descending), its handler holds the list's `SortKeys<T>` (`Common/Pagination/SortKeys.cs`) and adds what decides between equal rows, and its validator calls `this.RuleForSort(...)` (unknown code → 400 `VALIDATION.INVALID_OPTION`). Rows without the value come last both ways. A column that needs a permission needs it for sorting too (cost → 403). Never sort the loaded page in the browser. The table's pager is `<app-report-pager>` (first, previous, next, last).
- **Accessibility basics** (checked by `e2e/accessibility.spec.ts`): a new route has a `title` (a translation key: the browser tab's name) and its screen an `h1`; a dialog with steps passes `[dialogStep]` to `appDialog` so focus follows; red under white text is `--color-error-strong`, red text `--color-error`. Don't show a button for something that isn't built.
- **A list table is cards on a phone.** Its table is `class="data-table cards"`; each `td` has `[attr.data-label]` (its column's translated name), `cell-title` (the first one) or `cell-actions`. `col-wide` on a `th` and its `td` leaves a secondary column out between 641 and 1280 px, so the table fits a small laptop without scrolling sideways (`styles.scss`; checked by `e2e/list-cards.spec.ts`).
- NgRx for cart, session, and store context state
- POS module must load and be interactive first — prioritize its performance
- Offline mode: IndexedDB via Angular service → batch sync to API on reconnect. The till's copy of the catalog (`PosOfflineCatalog`) is downloaded whole once (and again after `OFFLINE_POS.snapshotFullReloadHours` = 24), then kept up to date **in place** with only what changed (`pos/items/snapshot?changedSince=<asOf of the last copy>`: changed items + `removedIds`): when the till opens, every `snapshotRefreshMinutes` (60) while the app is open, and after offline sales sync. One request at a time; a branch change stops the old download.
- Every screen localized (en/ar, RTL) — no hard-coded UI strings, locale pipes for all numbers/dates/money (see Localization)

---

**No hard-coded values (both sides):** a tunable number or repeated literal is defined **once** as a named constant and referenced everywhere — never written inline (`int pageSize = 50`, `MaximumLength(200)`, `debounceTime(250)`, `maxlength="100"`, `!= "All"`). Changing it must mean editing one line. Where they live:
- `PMS.Domain/Common/FieldLengths` — text lengths, used by **both** EF `HasMaxLength` and validators `MaximumLength` (they must never disagree); `DecimalPrecision` — `HasPrecision` + money rounding scale; `AuditReferenceTypes` — audit `ReferenceType` values.
- `PMS.Application/Common/Pagination/Paging` — `FirstPage`, `DefaultPageSize`, per-list defaults, `MaxPageSize`; used as controller and query defaults. `Common/ListFilters` — the `"All"` filter sentinel (`ListFilters.IsSet`). Feature limits next to the feature (`SaleLimits`, `SaleVoiding.WindowHours`, `AccountRules`).
- `PMS.SharedKernel/Settings` — `UploadLimits` (compile-time limits) and the `*Settings` classes (values that belong in configuration).
- Frontend `src/app/core/config/app-constants.ts` — page sizes, input `maxlength`s, timings, POS quick-cash steps, money scale. Values that mirror a backend constant say so in a comment; change both together.
- Exempt: 0/1 used as plain arithmetic or "non-negative" checks, HTTP status codes, CSS, translation text, and test data.

## Quality gates & review

All free; nothing here needs an API key. The repository is **public** (since 2026-12-19), so Actions minutes, rulesets, required checks and secret scanning cost nothing. Until the `master` ruleset requires the CI checks (see *Repository protection* below), a red check doesn't block the merge button — treat any red job as "don't merge".

**CI (`.github/workflows/ci.yml`), on every push/PR to `master`:**
- `backend` — build, all tests (unit, integration, `tests/PMS.ArchitectureTests`), coverage report (ReportGenerator, artifact `coverage-report`) and a line-coverage gate (`COVERAGE_MIN`, `scripts/ci/check-coverage.sh`); `dotnet format --verify-no-changes` is report-only.
- `frontend` — i18n check (shop and admin apps), production, desktop and admin builds; `npm audit --omit=dev --audit-level=high` is report-only.
- `security` — gitleaks secret scan (blocking; config in `.gitleaks.toml`); Semgrep CE with `.semgrep/pms-rules.yml` (ERROR rules block: `IgnoreQueryFilters` outside the login and registration handlers, `Common/Identity/UserEmails`, `Identity/Common/PasswordResetLookups`, `Common/Subscriptions/SubscriptionPaymentReferences` (yes or no only) and the admin's `Common/CrossTenantReads`, non-constant raw SQL; WARNING rules and the `p/csharp` + `p/typescript` community packs only report); `scripts/ci/check-nuget-vulns.sh` fails on High/Critical NuGet advisories, direct or transitive.
- `e2e` — Playwright, after `backend` and `frontend`; then the admin panel's run (`npm run e2e:admin`, even if the shop's failed). Its PostgreSQL is started by `scripts/ci/start-postgres.sh`, which tries three registries, since one alone refuses a pull now and then.
- `e2e-desktop` — the API in desktop mode serving the desktop build (`npm run e2e:desktop`, `playwright.desktop.config.ts`): setup, recovery key, backups, license, CSP, en + ar.
- `desktop-package` (windows-latest) — `scripts/desktop/build-desktop.ps1` builds the installer, then `npm run smoke` in `src/Desktop` starts the packaged `PMS.exe` with Playwright; the installer is uploaded as the `pms-desktop-installer` artifact (7 days). The `backend` job also installs PostgreSQL 17's tools (`scripts/ci/install-postgres-17.sh`, `PMS_TEST_PG_BIN`) so the desktop tests that run `initdb`, `pg_dump` and `pg_restore` run too.

**Architecture tests (`tests/PMS.ArchitectureTests`, NetArchTest):** layer dependencies (Domain → nothing outward; Application → no Infrastructure/Api/Npgsql/ASP.NET Core; controllers → no Infrastructure/EF Core; Infrastructure → no Api) and vertical-slice conventions (no `Commands/Queries/Handlers` namespaces, handlers named `*Handler` under `Features.`, validators named `*Validator`), plus `EditionIsolationTests` (only `PMS.Api/Desktop` and `PMS.Infrastructure/Desktop` know the desktop exists; the rest asks `IEditionInfo`), `RequestAccessConventionTests` (every request declares exactly one access rule, only login, registration, forgot/reset password, PMS support's details, the public plans and the three desktop setup requests are anonymous, only the renewal page's requests run once a subscription has expired, every permission key is known) and `AdminIsolationTests` (shop projects never reference `PMS.Admin`, the admin application stays off the shop's `Features`, every admin request declares one admin access rule, only `AdminLoginCommand` is anonymous). A new rule in this file goes here too.

**Analyzers:** `Directory.Build.props` sets `AnalysisLevel=latest-recommended` and `EnforceCodeStyleInBuild`; `.editorconfig` holds the style. Warnings only — never `TreatWarningsAsErrors` without asking.

**Dependabot (`.github/dependabot.yml`):** weekly, grouped PRs for NuGet, npm and GitHub Actions. Each one still goes through CI and review. It skips semver-major updates of `@angular/*`, `@angular-devkit/*` and `typescript` (a major Angular move is a planned migration; bumping only the build tooling broke the build in #48–#52). A vulnerable package deep in the dev tooling is fixed by pinning a patched version in `src/Frontend/package.json` `overrides` (same major where the parent allows it), checked with `npm audit` and a production build.

**Local review with Claude Code:** `/pms-review [base]` runs three subagents in parallel — `pms-code-reviewer`, `pms-security-reviewer` (both read-only) and `pms-test-writer` (proposes tests; writes them only after a yes) — and merges their findings into one table. Agents live in `.claude/agents/`.

**Translation check hook:** `.claude/settings.json` runs `.claude/hooks/i18n-stop.mjs` when Claude finishes a turn; a failing `i18n:check` goes back to Claude. Skipped on GitHub Actions.

**`@claude` on GitHub (optional, `.github/workflows/claude.yml`):** comments only (no pushes, and no `dotnet build`/`dotnet test`, which would run a fork PR's code next to the secret), only the repo owner can trigger it, and it runs on the owner's Claude subscription through the `CLAUDE_CODE_OAUTH_TOKEN` secret (from `claude setup-token`) plus the Claude GitHub App. Without that secret the workflow just fails when triggered; nothing else depends on it.

**Repository protection (public repo).** Only the owner can push; everyone else can only fork and open a pull request, which only the owner merges. The settings below are clicked in GitHub's UI (the cloud agent's API access can't change repository settings), and `SECURITY.md` describes them for outsiders:
- **Ruleset `master-protection`** (Settings → Rules → Rulesets) on the default branch: pull request required (0 approvals, solo maintainer), no force push, no deletion; bypass: Repository admin, *for pull requests only*. Required status checks — the four CI job names (`Backend build + tests (PostgreSQL)`, `Frontend i18n check + build`, `Security (secrets, SAST, NuGet advisories)`, `E2E (Playwright, en + ar)`, and since PR #75 `E2E desktop edition (Playwright, en + ar)` and `Desktop installer (Windows) + smoke test`) — are added once CI runs green on a PR. Renaming a CI job means updating the ruleset in the same change, or every PR waits for a check that never reports.
- **Actions** (Settings → Actions → General): workflows from fork PRs need approval for *all external contributors*; default `GITHUB_TOKEN` permission is *read*; Actions can't approve pull requests. No workflow uses `pull_request_target`; a new one that does needs the owner's review first. Every workflow keeps a `permissions:` block (`ci.yml` is `contents: read` at the top).
- **Security** (Settings → Advanced Security): Dependabot alerts and security updates, secret scanning with push protection, private vulnerability reporting, CodeQL default setup.
- `.github/CODEOWNERS` names the owner for every file.

---

## Database Indexes (Critical for POS Performance)

- `ProductVariants(TenantID, SKU)` (Unique) — primary POS lookup; SKU is unique **per tenant**, not globally
- `ProductVariants(TenantID, Barcode)` (Unique) — barcode scan lookup, per tenant
- `Tenants.Slug` (Unique)
- `Stores(TenantID, lower(Name))` and `Categories(TenantID, lower(Name))` (Unique, expression indexes in migration `UniqueStoreAndCategoryNames`, like `Suppliers`): names are unique per tenant ignoring case, so two saves at the same moment can't both pass the handler's check (regression B09)
- `Users.Email` (Unique, across every tenant) — sign-in finds the account by email alone; emails are stored normalized (`UserEmails.Normalize`). An email is also refused when a platform admin has it (`UserEmails.IsTakenAnywhereAsync`), and the other way round
- `TenantSubscriptions(TenantID)` (Unique: one per shop) · `Plans.Code` (Unique)
- `SubscriptionPayments`: `(Method, Reference)` Unique where not rejected (a transfer is reported once across every shop), `TenantID` Unique where pending (one waiting payment per shop), `(TenantID, ClientRequestId)` Unique (a second press returns the first), `(TenantID, CreatedAt)`, `(Status, CreatedAt)`
- `PlatformAdmins.Email` (Unique) · `PlatformAuditLog(CreatedAt)` and `(TenantId, CreatedAt)` · `PlatformTenantNotes(TenantId, CreatedAt desc)` · `PlatformNotices(Kind, Key)` (Unique: each email once) — the admin's tables, not tenant-scoped
- `InventoryStock(TenantID, VariantID, StoreID)` (Unique) — composite, one row per variant/store
- `Products.TenantID`, `Stores.TenantID`, `Customers.TenantID`

---

## Design System (Dark Theme)

All UI follows a dark, minimalist POS-inspired design (Square/Clover style):

| Token | Value |
|---|---|
| Background | `#0a0a0f` |
| Primary | `#7c3aed` (purple; hover `#6d28d9`, text accents `#a78bfa`) |
| Success | `#22c55e` (green) |
| Sidebar | `rgba(20,20,30,0.95)`, 260px wide |
| Cards | `rgba(35,35,50,0.8)`, 3px purple left border |
| Font | Inter, 14–32px |

POS screens: large totals (32px bold), auto-focus barcode input, fast tap feedback.

---

## Platform admin (PMS.Admin.Api + projects/admin)

The people who run PMS manage shops from a separate panel (plan `docs/admin-app-plan.md` in the project folder; PRs A1–A5 and the landing page; subscriptions plan `docs/subscriptions-plan.md`). The web edition only; the desktop edition has no admin.

- **Apart from the shops on purpose.** Its own process (`PMS.Admin.Api`, :5004), its own JWT key (`AdminJwt:Key`, issuer/audience `PMS.Admin`) so a shop token never works there and the other way round, its own Angular app (`src/Frontend/projects/admin`, :4300, second project in the same workspace, imports shared code through `@pms/*` → `src/app/*`). In production it is reached only over a VPN (Tailscale) or an IP allowlist, never the public internet.
- **Sign-in:** email + password → a 5-minute step token (`kind=step`, `purpose=totpSetup|totpVerify`) → a code from an authenticator app (TOTP, Otp.NET; QR by QRCoder; both MIT) → an 8-hour session token (`kind=session`). The first sign-in turns two-step sign-in on; it can't be skipped. A code is never taken twice (`PlatformAdmins.LastTotpStep`). 5 wrong passwords or codes lock the account for 15 minutes (`PLATFORM.ACCOUNT_LOCKED`); the lock is told only after the right password. The TOTP secret is encrypted with ASP.NET Data Protection (keys in `AdminSecurity:KeysPath`, default `App_Data/keys`, git-ignored). Changing the password or resetting 2FA bumps `SessionVersion`, which ends every other session.
- **Access rules (admin requests):** exactly one of `[PlatformAdminOnly]` (a session token of an active admin with 2FA on), `[AdminSignInStep(purpose)]` (the step token for that purpose) or `[AllowAnonymousRequest]` (only `AdminLoginCommand`). `AdminAuthorizationBehavior` runs first; an undeclared request → 403 `PLATFORM.FORBIDDEN`.
- **Shops and their users (PR A2):** `api/tenants` (list, detail, suspend/resume with a reason, notes, timeline = the shop's `PlatformAuditLog` rows, its users: turn off/on, email a password link) and `api/users?email=` (find anyone by email); module README `PMS.Admin.Application/README.md`. The admin reads across shops only through `PMS.Admin.Application/Common/CrossTenantReads.AcrossTenants()` (Semgrep's `IgnoreQueryFilters` rule excludes that file alone). A suspended shop (`Tenants.IsActive = false`) can't sign in (403 `AUTH.TENANT_SUSPENDED` after the right password), its signed-in users get 401 `AUTH.TENANT_SUSPENDED` on their next request (`CurrentUserPermissions`) and the shop app signs them out with "contact PMS support"; forgot-password sends nothing. The last active Admin of a shop can't be turned off (`USER.LAST_ADMIN`).
- **Subscriptions (PR A3, web edition only; module README `PMS.Application/Features/Subscriptions/README.md`).** Tables `Plans` and `PlatformSettings` (platform-wide) and `TenantSubscriptions` (tenant-scoped, one per shop); registration starts a free trial (`PlatformSettings.TrialDays`, 14); the migration put every existing shop on the `internal` plan with no end. Where a shop stands is worked out on **every request** from its row, the clock and `GraceDays` (7) — `Domain/Subscriptions/SubscriptionState.Effective`, never a job — read with the user in `CurrentUserPermissions` (no cache, so an admin's change counts at once). Expired → `Common/Subscriptions/SubscriptionBehavior` (after authorization) answers every request 403 `SUBSCRIPTION.EXPIRED` but anonymous ones and `[AllowedWithoutSubscription]` ones (the renewal page's, error reports, offline sync; the list is fixed in `RequestAccessConventionTests` — adding to it opens the shop). The shop app's `subscriptionGuard` and interceptor send an expired shop to `/subscription/renew`; the till rings up no new offline sale past `graceEndsAt`. Shop endpoints `api/subscription`, `api/public/support` are `[WebOnly]` (404 `SUBSCRIPTION.NOT_AVAILABLE` on the desktop). Admin: `PUT api/tenants/{id}/subscription`, `POST …/extend`, `POST …/trial`, `api/plans`, `api/settings`. Prices, payment accounts and support details are typed in the admin panel, never committed.
- **Payments (PR A4, InstaPay / Vodafone Cash, by hand).** Table `SubscriptionPayments` (tenant-scoped). The owner (`settings.manage`) reports a transfer from the renewal page or Settings → Subscription (`POST api/subscription/payments`, `[AllowedWithoutSubscription]`: method, cycle, amount as sent, reference, the number it came from); it waits (`pending`) until a platform admin confirms it (`POST api/payments/{id}/confirm`: the period moves on by the payment's cycle from when it ends, a trial's end too, or from now if it has ended — `Admin…/Payments/Common/PaymentPeriods`) or rejects it with a reason the owner sees (`…/reject`). The admin can also record one, confirmed at once (`POST api/payments`). Rules: one pending payment per shop (`SUBSCRIPTION_PAYMENT.PENDING_EXISTS`), a reference once across every shop until rejected (normalized: no spaces or dashes, upper case; `SUBSCRIPTION_PAYMENT.REFERENCE_USED`, checked past the tenant filter only in `Common/Subscriptions/SubscriptionPaymentReferences`), a cycle the plan has a price for and a method PMS has an account for; two confirmations at once extend the period once (xmin → `SUBSCRIPTION_PAYMENT.ALREADY_DECIDED`). `PayerNumber` and the reference never reach a log. The admin's Payments screen opens on the waiting ones; its figures (`api/payments/summary`: waiting, confirmed in the last 30 days and their total) come from the server.
- **Statistics and emails (PR A5).** The admin's home page (`api/stats/overview`: shops per subscription state, new shops in the last 30 days against the 30 before, trials and periods ending within 7 days, waiting payments, payments confirmed, monthly recurring revenue, active users, the shops' own sales; `api/stats/signups?days=` new shops per day in the platform's zone, Africa/Cairo, every day listed; `api/stats/top-tenants?days=` the busiest shops, paged on the server) and a shop's Overview tab (`api/tenants/{id}/stats?days=30|90`: its sales per day in its own zone, against the days before) — every figure from the server, money never mixed across currencies (`Admin…/Stats/Common/StatsRules`, periods 7–365 days, `VALIDATION.BETWEEN`). Emails (`ISubscriptionEmails`, `Infrastructure/Email/SubscriptionEmails`, the owner's language): the shop's Admins hear when a trial ends within 3 days, a paid period within 7, a subscription ended, and when PMS confirms or rejects their payment; the platform admins hear of a reported payment. The admin API sends them (`Services/SubscriptionNotificationService`, every `Notifications:IntervalMinutes` = 10; `Notifications:Enabled` false turns it off), each once: it first saves a row in `PlatformNotices` (unique `(Kind, Key)`, key = shop + the end it is about, or the payment's id), and a second run or a second server skips it. A failed email never undoes a decision.
- **Public landing page (web edition, after A5).** `/` for a signed-out visitor is `features/landing` (`landingMatch` in `core/subscription/landing.guard.ts`; a signed-in user and every desktop install fall through to the shell and their own screen). It shows what PMS does (copy in `landing.*`), the plan's monthly and yearly price from `GET api/public/plans` (`GetPublicPlansQuery`: anonymous, `[WebOnly]`, its own rate limit `RateLimitSettings.PublicPolicy` = 60 a minute per address; the public active plans paged, the yearly saving worked out on the server, the trial's and grace days, PMS support), InstaPay and Vodafone Cash, questions and support. The cycle picked there goes with the sign-up (`/register?cycle=monthly|yearly` → `RegisterRequest.BillingCycle`, kept on the trial; another value → `VALIDATION.INVALID_OPTION`). No prices are committed: a plan with none shows "prices are being set".
- **No sign-up.** Admins are made and reset only from the command line (`platform-admin create | reset-2fa | reset-password`), on the server.
- **Every admin action is audited** in `PlatformAuditLog` (append-only; `PlatformAuditActions`). Logs hold admin ids, never an email or a code.
- **Database logins:** `scripts/db/roles.sql` (psql, run as the owner) makes `pms_app` (the shops: no access to the admin's tables but the `Email` column, for the uniqueness check) and `pms_admin` (reads everything; writes only its own tables, the audit log and the sent emails (`PlatformNotices`) only by INSERT, and of the shops' tables only `Tenants(IsActive, SuspendedAt, SuspendReasonCode, UpdatedAt)`, `Users(IsActive, UpdatedAt)`, new password-reset rows, and subscriptions, plans, the platform settings and subscription payments; the shops' login reads those and inserts a trial at registration and a reported payment, never updates them). Checked by `DatabaseRolesScriptTests`.
- **Translations:** the admin app has its own `projects/admin/public/i18n/{en,ar}.json`; `PLATFORM.*` codes are translated there, not in the shop app (`npm run i18n:check` checks both apps).

## Module Documentation Convention

Each backend module has a README (`src/Backend/PMS.Application/Features/<Module>/README.md`) covering: endpoints (with the permission each needs), use cases, database tables used, business rules enforced (with their error codes) and calculations. A change to a module's endpoints, tables or rules updates its README in the same change.

## Desktop offline edition (same code, `Hosting:Mode=Desktop`)

One shop on one Windows PC, no internet. Plan `docs/desktop-implementation-plan.md`; module README `Features/DesktopSystem/README.md`. **No fork, no `#if`:** the same binary runs both editions, and only `IEditionInfo` (backend) and `IS_DESKTOP` (`core/desktop/edition.ts`, frontend) say which one is running.

- **Backend:** `ASPNETCORE_ENVIRONMENT=Desktop` loads `appsettings.Desktop.json` (`Hosting:Mode=Desktop`). `PMS.Api/Desktop/` then:
  - makes the data folder (`Desktop:DataRoot`, default `%ProgramData%\PMS`: `pgdata`, `media`, `logs`, `backups`, `config`, `temp`) and the secrets on first run (`config/secrets.dat`, DPAPI LocalMachine on Windows);
  - starts the bundled PostgreSQL (`Desktop:ManagedPostgres`, `Desktop:PostgresBinPath`; 127.0.0.1 only, random password) and runs migrations with a backup first and a rollback on failure;
  - listens on `127.0.0.1:{Desktop:Port}` only (5180), with no HTTPS redirect and no CORS;
  - serves the desktop Angular build (`Desktop:WebRoot`) with a strict CSP (`DesktopWeb.Csp`);
  - takes a 12-hour sign-in, logs to the data folder with Seq off, sends no email, and stops when the Electron process goes away (`Desktop:ParentProcessId`).
- **Rules:** one tenant per PC (a second registration → `DESKTOP.SETUP_ALREADY_DONE`). The recovery key replaces email resets and also unlocks backups. After the 14-day trial or an expired license, every command is refused with 403 `LICENSE.REQUIRED`, but queries and `[AllowedWithoutLicense]` requests still run (`LicenseBehavior`). A new desktop request goes in `Features/DesktopSystem/`, with its row in `RequestAccessMatrixTests`.
- **License:** `tools/PMS.LicenseTool` (`dotnet run --project tools/PMS.LicenseTool -- issue | verify`; `keygen` only with `--new-key-pair yes`) signs a license for a PC's activation code. The public key is compiled in once, `PmsLicenseKey.PublicPem` (SharedKernel), shared by the app and the tool: `issue` refuses a private key that doesn't match it, and `verify` checks against it by default. `keygen` makes a *new* pair that no installed PMS accepts until that constant changes and PMS is rebuilt. A failed activation says `LICENSE.INVALID` (not a license file) or `LICENSE.WRONG_KEY` (another key, or changed). **The private key is never committed**: it stays with the owner, offline.
- **Frontend:** `npm run build:desktop` (configuration `desktop`, output `dist/desktop`). Fonts are bundled for both editions with `@fontsource` (no Google Fonts). On desktop, offline means only that the API can't be reached. The desktop-only screens are `/setup`, `/setup/recovery-key`, `/recover-password` and the Settings sections Backups, License, Printers and Support. Printing goes through `window.pmsDesktop` (`core/desktop/desktop-bridge.ts`) when a printer is chosen, and through the browser's print dialog otherwise.
- **Electron (`src/Desktop`, its own `package.json`):** starts `PMS.Api.exe`, waits for `/health`, and loads `http://127.0.0.1:5180`. Requests to any other host are refused. The preload offers only `listPrinters`, `printHtml` and `chooseFolder`. The NSIS installer is per machine (`electron-builder.yml`, `build/installer.nsh`).
- **Build the installer (Windows):** `pwsh scripts/desktop/build-desktop.ps1`. It fetches PostgreSQL 17 (`scripts/desktop/fetch-postgres.ps1`, version and SHA-256 pinned in `postgres-windows.json`), publishes the API self-contained, builds the desktop Angular and packs `build/desktop/installer/PMS-Setup-<version>.exe`.
- **Tests:** `dotnet test` runs the desktop integration tests (`DesktopEditionTests`). Those that need PostgreSQL's tools (trait `DesktopTools`: backups, the bundled PostgreSQL) use `pg_dump`/`pg_restore`/`initdb` of the test server's major version from `PMS_TEST_PG_BIN` (CI sets it); without those tools run `dotnet test --filter "Category!=DesktopTools"`. The other commands are `npm run e2e:desktop` (frontend) and `npm run smoke` (in `src/Desktop`, after a package build).

## User guide screenshots

The user guide is kept outside this repository; nothing of it is committed. `src/Frontend/e2e/user-guide.spec.ts` (config `playwright.guide.config.ts`, workflow `.github/workflows/user-guide-screens.yml`, on demand or when the spec changes) seeds a demo business and saves one picture per screen state to `docs/user-guide/images/{ar,en}/`, which is git-ignored; the workflow uploads them as the `user-guide-images` artifact. The normal e2e run skips this spec (`GUIDE_SHOTS`). A changed screen gets its shots retaken.

---

## Knowledge Base Sync (PMS_Memory / Obsidian vault)

`PMS_Memory/` is an Obsidian vault holding a linked knowledge base of this project (start at `PMS_Memory/Home.md`). It restates the docs and, critically, tracks **what's actually implemented vs. mocked vs. not started** — a job the static docs in `docs/` don't do.

**After completing a task that changes reality on the ground, update the matching vault note(s) as part of finishing the task — don't wait to be asked separately.** Specifically:

| You just... | Update this note |
|---|---|
| Implemented/started a backend endpoint or handler for a feature | `PMS_Memory/03 Features/<Feature>.md` (flip its status, move it off "not started" in `06 Status/Implementation Status.md`) |
| Wired a frontend feature to the real API (replaced mock data) | Same as above, plus `01 Architecture/Frontend Architecture.md` "Real vs. mock data" section |
| Added/changed an entity, table, or migration | `02 Database/Database Schema.md` |
| Changed multi-tenancy behavior (query filters, interceptor, composite FKs) | `01 Architecture/Multi-Tenancy.md` |
| Added a controller, changed the Clean Architecture layout, added a feature folder | `01 Architecture/Backend Architecture.md` |
| Changed routing, added a real NgRx store, restructured `features/` | `01 Architecture/Frontend Architecture.md` |
| Added error codes, translation namespaces, locale/RTL conventions, or changed language behavior | `01 Architecture/Localization.md` (and the feature's **Localization** section in `03 Features/<Feature>.md`) |
| Any of the above | Always check off / correct the row in `06 Status/Implementation Status.md` — it's the single source of truth for "is this actually done" |
| **Any of the above** | **Also update `PMS-Project-Status.xlsx` — edit `ROWS` in `scripts/build-project-status.py`, then run `python scripts/build-project-status.py`. See the section below; this is not optional.** |

Keep edits small and factual (status flips, new endpoints/tables, corrected gaps) — don't rewrite a note's structure unless it's actually stale. If a change doesn't fit any existing note, it's fine to leave the vault alone rather than force a new file for something minor.

The `/pms-docs-sync` skill (`.claude/skills/pms-docs-sync/`) is the step-by-step procedure for the vault, the module READMEs and the status workbook.

---

## Project Status Workbook — CRITICAL, update on every change

`PMS-Project-Status.xlsx` (repo root) is the **stakeholder-facing source of truth for project progress**. It is the artifact that gets looked at to answer "where are we?", so a stale workbook is worse than no workbook.

**Any task that changes what is implemented MUST update it before the task is considered finished.** This is not optional and does not wait to be asked — it sits alongside the vault update above, in the same definition of done.

### How to update it

**Never edit the .xlsx by hand** — it is generated, and the next run overwrites your edits.

1. Edit the `ROWS` list in `scripts/build-project-status.py`. That list is the source of truth for per-feature status; each row is
   `(Module, Feature, Backend, Frontend, Localized, Priority, Blocked By, Notes)`.
2. Regenerate:

```bash
python scripts/build-project-status.py
```

3. Sanity-check the printed row count, and confirm the feature you just changed moved as expected.

`Backend` and `Frontend` accept only: `Done`, `Partial`, `Mock UI`, `Not started`, `N/A`. Everything else in the workbook — percentages, counts, the module chart, the whole Dashboard — is derived by Excel formulas from those two columns, so they are the only thing to maintain.

### What counts as a change worth recording

- A feature moved from not-started to working, or from mock UI to a real API → flip `Frontend` and/or `Backend`.
- A feature finished its backend but not its UI → flip only the layer that actually changed. Do not mark a row `Done` on both layers because the backend landed.
- A gap was closed, a blocker cleared, or a new gap discovered → update `Notes` and `Blocked By`.
- A new feature or sub-feature appeared in scope → add a row rather than widening an existing one.
- A new risk or caveat surfaced → add it to the `RISKS` list in the same script.

**A feature is not `Done` until it is localized** — same definition of done as everywhere else in this file (coded errors from the API, keys in both `en.json` and `ar.json`, locale pipes, RTL-safe CSS, e2e coverage). If it works but isn't translated, it is `Partial`, not `Done`.

### Relationship to the vault

`PMS_Memory/06 Status/Implementation Status.md` stays the **narrative** authority — the detail, the caveats, the reasoning. The workbook is the **granular roll-up** for reporting. Update both; if they ever disagree, fix the vault note first and regenerate the workbook from it.

Requires `openpyxl` (`pip install openpyxl`).
