---
tags: [architecture, backend]
---

# Backend Architecture

Clean Architecture, 5 projects under `src/Backend/`. Dependency flow: **Api → Application → Domain ← Infrastructure → Domain**. Controllers dispatch MediatR commands/queries only — no business logic in controllers, and the Application layer never touches `ApplicationDbContext` directly (goes through repository interfaces).

## Projects (verified against actual code)

### PMS.Api — presentation layer
Controllers, currently:
- `AuthController` — register (tenant + admin + store), login, `/me`, `PUT me/preferences`, `PUT me/password` (change own password; also how a temporary one is replaced; returns a fresh token)
- `ProductController` — full CRUD (`GetProducts`, `GetById`, `Create`, `Update`, `Delete`)
- `CategoryController` — categories + category-scoped attributes (add/remove attribute)
- `InventoryController` — `GET /` (paged list), `GET /overview` (2026-12-18: page figures aggregated in the DB over all stock, one store or all — see [[Inventory Management]]), `GET /stockable`, `POST /adjust`, `POST /transfer`
- `StoreController` — store listing
- `UsersController` (`api/users`, 2026-12-18, RBAC phase 2) — list (search, role, status, paged), create (temporary password), edit, `PUT {id}/active`, `POST {id}/reset-password`; `RolesController` (`api/roles`) — the fixed roles with their permissions. All need `users.manage`; a manager manages cashiers only (handlers, `Identity/Common/UserAccounts`) — see [[Multi-Store & RBAC]]
- `ExpensesController` (`api/expenses`) — one-off + recurring expenses (list/totals/categories, CRUD, pause/resume) — see [[Expenses]]
- `ReportController` (`api/report`) — read-only reports: `summary`, `profit`, `sales-trend`, `categories`, `stores`, `products`, `inventory-valuation` (+ `/totals`), `slow-movers` — see [[Reports & Analytics]]
- `PosController` — `GET /api/pos/items/scan`, `GET /api/pos/items`, `POST /api/pos/checkout`, `GET /api/pos/orders` (paged sales history), `GET /api/pos/orders/{id}`, `POST /api/pos/orders/{id}/void` — see [[POS & Checkout]]
- `TaxRateController` — `GET`/`PUT /api/tax-rate/default` (the tenant's single default rate)
- `SettingsController` (`api/settings`, 2026-12-20) — `GET general` (currency + main time zone, every role), `PUT general/time-zone` (`settings.manage`); feature folder `Features/Organization/` (`GetGeneralSettings`, `SetTenantTimeZone`). Calendar days anywhere on the server come from `Common/Time/IBusinessTimeZones` (the branch's zone, else the tenant's) and `Domain/Common/TimeZones` (`IsKnown` = IANA ids only, `Today`, `LocalDay`) — never `DateTime.UtcNow.Date`.
- `AuthController` also has `POST /api/auth/forgot-password` (always 200) and `POST /api/auth/reset-password` (400 `AUTH.RESET_TOKEN_INVALID`), both anonymous. Login, register and these two use the `auth` rate-limit policy (`AuthRateLimiting`, fixed window per client address, 429 `COMMON.TOO_MANY_REQUESTS`).
- **Email** (`PMS.Infrastructure/Email`): `IAccountEmails` (Application) → `AccountEmails` (en/ar templates) → `IEmailSender`: `SmtpEmailSender` (MailKit) when `Email:Smtp:Host` is set, else `PickupDirectoryEmailSender` (one JSON file per email in `Email:PickupDirectory`, default `App_Data/mail`). SMTP password from user-secrets / `Email__Smtp__Password`; `App:PublicUrl` (required outside Development) builds links.
- `PromotionsController` (`api/promotions`) — paged list (search, status), `/totals`, `/pos` (what the till applies), get, create, update, `PUT /{id}/active`; feature folder `Features/Pricing/` (+ `Common/Pricing/` shared with checkout and sync: codes, manual-discount rules, `RunningAtAsync`); the engine itself is domain code, `PMS.Domain/Pricing/PricingEngine` — see [[Pricing, Discounts & Promotions]]
- `CustomersController` (`api/customers`) — paged list, `/totals`, get, create, update, `PUT /{id}/active`, `GET /{id}/loyalty` (ledger), `POST /{id}/loyalty/adjustments`; `LoyaltySettingsController` (`api/loyalty/settings`) — `GET`/`PUT` — see [[CRM & Loyalty]]
- `ReturnsController` — `POST /api/returns`, `GET /api/returns` (paged), `GET /api/returns/totals`, `GET /api/returns/{id}` — see [[Returns & Refunds]]
- `SuppliersController` (`api/suppliers`) — paged list, get, create, update, `PUT /{id}/active` — see [[Purchasing & Suppliers]]
- `PurchaseOrdersController` (`api/purchase-orders`) — paged list, `/totals`, `/variants` (item picker), get, create/update draft, `/{id}/submit`, `/{id}/cancel`, `/{id}/close`, `/{id}/receipts`
- `MediaController` (`uploads`) — `GET /uploads/{folder}/{tenantId}/{fileName}`: uploaded media, `[Authorize]`, owning tenant only (other tenant → 404) — see [[Product Catalog]]
- `StartupSetup` (Api) — reads `Jwt` (fails fast if `Jwt:Key` is missing / < 32 bytes) and `FileStorage` (resolves `App_Data/media`, moves a legacy `wwwroot/uploads` once). No `UseStaticFiles`. Secrets come from user-secrets (dev) / env vars — never `appsettings*.json`
- `Extensions/ClaimsPrincipalExtensions.GetUserId()` — signed-in user id from the JWT (used by Auth, Pos, Returns and PurchaseOrders controllers)
- **Explicit transactions:** `IUnitOfWork.ExecuteInTransactionAsync(work)` — real transaction on PostgreSQL (via the execution strategy). Use it for Sales, Returns and Stock Adjustments

Also: `Services/HttpTenantContext.cs` (resolves tenant from the HTTP/JWT context). Since PR A1 (2027-01-02) what both web hosts share lives in **`PMS.Hosting`**: `Middleware/ExceptionHandlingMiddleware.cs` (centralized exception handling → unified `ApiResponse<T>`, with the request's correlation id as `traceId`), `Middleware/ValidationErrorMapper.cs`, `Logging/*`, `AuthRateLimiting.cs`, `Extensions/ClaimsPrincipalExtensions.cs` and `HostingSetup` (reads `Jwt`/`AdminJwt`, email and link settings, CORS). `ProgramDiExtensions.cs` is gone. `PMS.Infrastructure.DependencyInjection` is split: `AddPersistence` (DbContext, repositories, unit of work, password hasher) is used by both hosts; `AddInfrastructure` adds the shop's services on top.

### Platform admin (PMS.Admin.Api + PMS.Admin.Application, PR A1, 2027-01-02)

A second host for the people who run PMS (plan `docs/admin-app-plan.md`). Its own port (`https://localhost:5004`), its own JWT key (`AdminJwt:Key`, issuer/audience `PMS.Admin`), the same database. `PMS.Admin.Application` holds its use cases (`Features/Auth/`: `Login`, `StartTotpSetup`, `ConfirmTotpSetup`, `VerifyTotp`, `GetCurrentAdmin`, `ChangeAdminPassword`), its own MediatR pipeline (`AdminAuthorizationBehavior` → `ValidationBehavior`) and access attributes (`[PlatformAdminOnly]`, `[AdminSignInStep(purpose)]`, `[AllowAnonymousRequest]` for login only). It uses `PMS.Application`'s `Common` (repositories, exceptions, validation, `UserEmails`) but never its `Features`; no shop project references anything `PMS.Admin` (`AdminIsolationTests`). `AuthController` (`api/auth`): `login`, `totp/setup`, `totp/setup/confirm`, `totp`, `me`, `change-password`. The command line (`platform-admin create | reset-2fa | reset-password`, `Cli/AdminCli.cs`) is the only way to make or reset an admin. PR A2 added `Features/Tenants/` (`GetTenants`, `GetTenant`, `SuspendTenant`, `ResumeTenant`, `GetTenantEvents`, `GetTenantNotes`, `AddTenantNote`) and `Features/Users/` (`GetTenantUsers`, `SetTenantUserActive`, `SendTenantUserPasswordLink`, `SearchUsers`), controllers `TenantsController` (`api/tenants`) and `UsersController` (`api/users`); cross-shop reads go through `Common/CrossTenantReads`, and `PasswordResetRules` moved to `PMS.Application/Common/Identity` so both hosts share it. PR A3 added `Features/Subscriptions/` (`ChangeTenantSubscription`, `ExtendSubscription`, `StartTrial`), `Features/Plans/` (`GetPlans`, `UpdatePlan`), `Features/Settings/` (`GetPlatformSettings`, `UpdatePlatformSettings`), controllers `PlansController`, `SettingsController` and three routes on `TenantsController`. On the shop side: `Features/Subscriptions/` (`GetMySubscription`, `GetSupportInfo`), `Common/Subscriptions/` (`SubscriptionBehavior` after `AuthorizationBehavior`, `[AllowedWithoutSubscription]`, `SubscriptionStatusBuilder`, `ICurrentSubscriptionStatus`), `SubscriptionController` with `[WebOnly]` (`PMS.Api/Filters`). PR A4 added `Features/Payments/` (`GetPayments`, `GetPaymentsSummary`, `ConfirmPayment`, `RejectPayment`, `RecordPayment`; `Common/PaymentPeriods`, `PaymentDecisions`, `PaymentRows`) and `PaymentsController` (`api/payments`); on the shop side `GetMySubscriptionPayments`, `ReportSubscriptionPayment` and `Common/Subscriptions/SubscriptionPaymentReferences` (the reference check past the tenant filter, allowed by the Semgrep rule) and `SubscriptionPaymentFields` (validation shared with the admin's record). See `src/Backend/PMS.Admin.Application/README.md` and `Features/Subscriptions/README.md`.

**Logging** (2026-12-21, `docs/logging-plan.md`; in `PMS.Hosting` since 2027-01-02): `Logging/LoggingSetup` (Serilog: console + rolling compact-JSON file `App_Data/logs/pms-YYYYMMDD.json`, 30 days + Seq when `Diagnostics:SeqUrl` is set; levels in `Serilog:MinimumLevel`; each host keeps its own logger), `Logging/CorrelationIdMiddleware` (first in the pipeline; `X-Correlation-Id` in and out, `HttpContext.TraceIdentifier`), the request summary line (`UseRequestLogging`: path without query, status, ms; > 2 s Warning, 5xx Error), `Logging/RequestLogContextMiddleware` (after authentication: `TenantId`, `UserId`, `Role` on every line). The exception middleware logs expected refusals as Information with the code only, security refusals (401/403, wrong password, bad reset link) as Warning with the client IP, unexpected failures as Error with the stack. The rate limiter logs each 429. `ClientLogsController` (`POST /api/client-logs`, `[Authorize]`, rate limit `client-logs` per user) → `Features/Diagnostics/ReportClientErrors` (browser errors, one Warning each). Identity handlers log sign-in, registration and password events by **id only**; `SyncOfflineSales` logs a summary per batch, each rejected sale (Warning) and each flagged one.

### PMS.Application — CQRS via MediatR
Feature folders: `Identity`, `InventoryControl`, `Organization`, `ProductManagement`, `SalesAndPos`, `Returns`, **`Purchasing`** (2026-11-07), **`Expenses`** (2026-11-21), **`Reporting`** (2026-11-21; sales totals shared by summary and profit in `Reporting/Common/PeriodTotals`; read-only queries sharing `Reporting/Common/SalesFacts`, plus the `ReportDbFunctions.LocalDate` DbFunction translated to PostgreSQL `timezone()` in `ApplicationDbContext`). **One folder per use case** (vertical slices, since 2026-10-30): `Features/<Feature>/<UseCase>/` holds that use case's command/query, handler, validator and any helper only it uses; namespace = folder. Shared code: `Features/<Feature>/Common/`. (Replaced the old `Commands/`/`Queries/` folders and `ProductManagement/{Products,Categories}` split.)
- `Identity/` — `Login`, `RegisterTenant` (+ `AccountRules`), `UpdateMyPreferences`, `GetCurrentUser`
- `Organization/` — `CreateStore`, `UpdateStore`, `GetStores`
- `ProductManagement/` — `CreateCategory`, `DeleteCategory`, `AddAttribute`, `RemoveAttribute`, `GetCategories`, `CreateProduct`, `UpdateProduct`, `DeleteProduct`, `GetProducts`, `GetProductById`, `UploadProductMedia`, `DeleteProductMedia`, `SetPrimaryProductMedia`, `GetProductMedia`; `Common/` (`AttributeKey`, `ProductVariantSynchronizer`, `SaveProductRequestValidator`)
- `InventoryControl/` — `AdjustStock`, `CreateStockTransfer`, `SetReorderPoint`, `GetInventory`, `GetInventoryOverview`, `GetStockTransfers`, `GetStockableVariants`; `Common/StockStatusCodes`, `Common/InventoryOverviewRules`
- `SalesAndPos/` — `Checkout`, `VoidSale`, `SetDefaultTaxRate`, `GetDefaultTaxRate`, `GetSalesOrder`, `GetSalesOrders`, `ScanPosItem`, `SearchPosItems`; `Common/` (projections, `SaleMath`, `SaleVoiding`, `SaleLimits`, `PaymentMethodCodes`, `PosStores`)

Cross-cutting: `Common/Security/` (`AuthorizationBehavior` — first in the MediatR pipeline; the request attributes `[RequiresPermission]` / `[AnyAuthenticatedUser]` / `[AllowAnonymousRequest]`; `CurrentUserPermissions`, which reads the user row every request and caches each role's keys 5 min; `DefaultRolePermissions`), `Common/Behaviors/ValidationBehavior.cs` (FluentValidation pipeline behavior for MediatR, runs after authorization), `Common/Pagination/` (`IPagedQuery`, `PagedQueryValidator<T>`, `IPaginator`/`Paginator`, `Paging.MaxPageSize = 200`), `Common/Interfaces/` (`ITenantContext`, `IGenericRepository`), `Interfaces/IUnitOfWork.cs`.

**Thin handlers (rule since 2026-10-30, also in CLAUDE.md):**
- *Every request declares who may send it* — a permission (`[RequiresPermission(Permissions.X.Y)]`, keys in `PMS.SharedKernel/Security/Permissions`), `[AnyAuthenticatedUser]` or, for login, registration and forgot/reset password only, `[AllowAnonymousRequest]`. `AuthorizationBehavior` refuses a missing permission with 403 `AUTH.FORBIDDEN` before validation, and refuses an undeclared request outright. `RequestAccessConventionTests` enforces one declaration per request; `RequestAccessMatrixTests` is the role table to update with each new request. Controllers keep `[Authorize]` (authentication); permissions are never checked in controllers. See [[Multi-Store & RBAC]].
- *Validation before the handler* — every request with input has a validator; `ValidationBehavior` runs it before the handler. Checks decidable from the request alone live there (incl. cross-field ones: cash tendered ≥ amount, duplicate SKU/barcode within one product request, attribute key that normalizes to nothing). Handlers only throw for state-dependent rules (not found, SKU taken by another product, insufficient stock, void window…).
- *Centralized pagination* — paged queries implement `IPagedQuery`; their validators derive from `PagedQueryValidator<T>` (bad page/pageSize → 400 `VALIDATION.GREATER_THAN_OR_EQUAL`/`VALIDATION.BETWEEN`, no more silent clamping); handlers return `IPaginator.PaginateAsync(orderedQuery, request[, load], ct)`. The `load` overload covers custom projections/in-memory mapping (e.g. `ToPosItemsAsync`). Used by **every list query**: `GetProducts`, `GetInventory`, `GetStockTransfers`, `SearchPosItems`, `GetSalesOrders`, `GetStores`, `GetCategories`, `GetStockableVariants`, `GetProductMedia` (the last four returned plain lists until 2026-10-30; `GET /api/store`, `/api/category`, `/api/inventory/stockable`, `/api/product/{id}/media` now take `page`/`pageSize`, default 50, and return `PagedResult`).
- *Sorted lists* (2026-12-24) — `ISortedQuery` + `SortKeys<T>` (`Common/Pagination/SortKeys.cs`): each list names its sort codes once, the database sorts before the page is taken, an unknown code → 400 `VALIDATION.INVALID_OPTION`, sorting products by cost without `catalog.cost.view` → 403. Tests: `ListSortingTests`.
- *No hard-coded values* (rule since 2026-10-30, also in CLAUDE.md) — `Domain/Common/FieldLengths` (shared by EF `HasMaxLength` and validators, so DB and validation can't disagree; also closed gaps: attribute key/label, adjust reason, transfer notes, register full name/store name/email now validated), `Domain/Common/DecimalPrecision` (`HasPrecision` + `MoneyMath` rounding), `Domain/Common/AuditReferenceTypes`, `Application/Common/Pagination/Paging` (controller + query defaults), `Application/Common/ListFilters` (`"All"` sentinel), `SaleLimits`, `AccountRules`, `SharedKernel/Settings/UploadLimits`, `JwtSettings.ClockSkewMinutes`. Swapping the literals changed no column (an empty throwaway migration confirmed it). Leftover: `Domain/Entities/User.PreferredLanguage` still defaults to `"en"` because Domain can't reference `SupportedLanguages` (SharedKernel).
- Known leftover: `ProductController.UploadMedia` still returns `MEDIA.FILE_MISSING` itself when the multipart has no file part (a binding concern — there is no command to validate without a file).

Feature folders described in the docs but **not yet present in code**: none — `Customers` (CRM & loyalty, 2026-12-16) joined the others. Shared loyalty logic: `Application/Common/Loyalty/` (`SaleLoyalty` used by checkout, sync, void and returns) behind `ILoyaltyLedger` (Infrastructure `LoyaltyLedger`: atomic balance update + ledger row).

### PMS.Domain — entities, enums, value objects
Key entities (all inherit `AuditableEntity` + implement `ITenantScoped`, all use **Guid PKs** — see note below): `Tenant`, `Store`, `User`, `Role`, `Category`, `ProductAttribute`, `ProductAttributeValue`, `Product`, `ProductVariant`, `VariantAttributeMap`, `ProductMedia`, `InventoryStock`, `InventoryAuditLog`.

- `ITenantScoped` — interface marking `TenantID` property, used by the global query filter and the save-changes interceptor
- `AuditableEntity` (`Domain/Common/`) — base class: `Id` (UUIDv7), `CreatedAt`/`UpdatedAt`
- **Domain behavior (since 2026-10-30)** — the sale and stock invariants live on the entities, not in handlers:
  - `SalesOrder.AddLine/AddPayment/EnsureFullyPaid/Void/VoidableUntil` (+ `VoidWindowHours`) — totals always follow the lines, tenders must match the total, void only Completed sales inside the window
  - `InventoryStock.Add/Remove/RemoveAllowingShortfall/Adjust` (+ `Open`, `DefaultReorderPoint`) — each takes a `StockMovement` (type, reference, user, time, reason) and **returns the `InventoryAuditLog` row** with the balance after, so no movement goes unaudited
  - `MoneyMath` (`Domain/Common`, was `SaleMath`) — currency rounding + tax
  - Violations throw `DomainException(code, devMessage, params)` with an `ErrorCodes` value → the exception middleware returns **400** like `BusinessRuleException`. Domain therefore references **SharedKernel** (codes only).
  - Handlers still do what needs the database (lookups, the receipt counter, which-item-is-short messages). Entities keep public setters (EF, seeder and tests use initializers) — the methods are the supported path, not yet enforced by private setters. Unit-tested in `tests/PMS.Application.UnitTests/Domain`.
- Enums: `OrderStatus`, `ProductStatus`, `InventoryTransactionType`
- ValueObjects: `Money` (present); `DiscountRule` described in docs but not yet in code

**Implementation deviates from the schema doc's PK convention**: the schema doc (`docs/archive/product_management_schema.md`) specifies `bigint` identity PKs for master data and UUID PKs only for sync-affected tables (Sales, Payments, Returns, InventoryAuditLog). The actual code uses **`Guid` PKs everywhere** (`Product.CategoryId`, `InventoryStock.VariantId`/`StoreId`, etc.) — treat the code as ground truth over the schema doc on this point.

### PMS.Infrastructure — persistence & services
- `Persistence/ApplicationDbContext` + `Persistence/ApplicationDbContextFactory` (design-time factory for migrations)
- `Persistence/Configurations/` — `CatalogConfigurations.cs`, `IdentityConfigurations.cs` (EF Fluent API mappings)
- `Persistence/Interceptors/TenantSaveChangesInterceptor.cs` — auto-sets `TenantID` on insert (implements the "Auto TenantID on Insert" rule from [[Multi-Tenancy]])
- `Persistence/Migrations/` — `InitialCatalog`, `AddIdentity`, `AddInventory` (chronological; POS/Sales/CRM/Purchasing migrations don't exist yet)
- `Repositories/GenericRepository.cs`, `Repositories/UnitOfWork.cs`
- `Services/PasswordHasher.cs`, `Services/JwtTokenGenerator.cs`, `Services/DevTenantContext.cs` (dev-only tenant context, presumably bypassing JWT resolution for local dev)
- `BarcodeGeneratorService`, `PaymentGatewayAdapter` — **not built** (checked 2026-12-16: no class, interface or registration anywhere; only a line in `PMS.Infrastructure/Services/_placeholder.txt`)

### PMS.SharedKernel — DTOs, no business logic
- `Common/ApiResponse.cs` — the unified API response wrapper used by all controllers. Failures carry `errors: ApiError[]`, never user-facing text (see **Error contract** below)
- `Common/ApiError.cs`, `Common/ErrorCodes.cs` (catalogue of every code), `Common/SupportedLanguages.cs` (`en`, `ar`)
- `Common/PagedResult.cs` — pagination envelope (all list queries must return this, per [[Coding Rules & Conventions]])
- `Common/Settings/JwtSettings.cs`
- `Dtos/` — `ProductDtos`, `ProductVariantDto`, `CategoryDto`, `AuthDtos`, `SaleTransactionDto` (DTO exists even though POS/sales isn't implemented yet — likely scaffolded ahead of the feature)

## Desktop edition (2026-12-22, PR #75)
The same binary runs as the desktop edition when `Hosting:Mode=Desktop` (`appsettings.Desktop.json`). `Application/Common/Interfaces/IEditionInfo` is the one place code asks which edition it is in. The desktop parts live in `PMS.Api/Desktop/`: bootstrap, Kestrel on 127.0.0.1, `UseDesktopWeb` (the SPA with a strict CSP), the watchdog and the daily backup. They also live in `PMS.Infrastructure/Desktop/`: bundled PostgreSQL, backups, secrets, license, log export. `EditionIsolationTests` keeps everything else out of them. The use cases are in `Features/DesktopSystem/` (`DesktopController`, `api/desktop`), and `LicenseBehavior` runs after `AuthorizationBehavior`. The web edition gets stubs that answer 404 `DESKTOP.NOT_AVAILABLE`. Both editions now map `GET /health`. A new tool, `tools/PMS.LicenseTool`, signs licenses. See [[Desktop Offline]].

## Module READMEs
Each feature folder has a `README.md` (`PMS.Application/Features/<Module>/README.md`, written 2026-12-21): endpoints with their permission, use cases, tables, business rules with error codes, and calculations. Keep it in step with the module's code.

## Error contract (localization)
Part of the bilingual design — see [[Localization]] for the full picture and the new-feature checklist.
The API never returns translated text. Each failure is `{ code, devMessage, field?, params? }`:
- `code` — an `ErrorCodes` constant such as `PRODUCT.SKU_TAKEN`, which the Angular app translates (Transloco JSON). `params` are camelCase interpolation values; `field` is the camelCase request path (`variants[0].sku`)
- `devMessage` — English, for logs/Swagger only; never shown to users
- Handlers throw `BusinessRuleException` (400) / `NotFoundException` (404) from `PMS.Application/Common/Exceptions`, with a code and optional `(key, value)` params. **Do not throw `InvalidOperationException` for business rules** — the middleware now treats it as 500 `COMMON.UNEXPECTED`
- FluentValidation: custom rules use `.WithErrorCode(ErrorCodes.X)` (+ `.WithState(_ => new Dictionary<string, object?>{...})` for extra params); built-in validators are mapped to `VALIDATION.*` by `Api/Middleware/ValidationErrorMapper.cs`. FV messages are pinned to English
- `DbUpdateConcurrencyException` → 409 `COMMON.CONCURRENCY_CONFLICT`; malformed JSON → 400 `COMMON.MALFORMED_REQUEST`
- **User data is any-language:** attribute keys (`AttributeKey.Normalize`) and tenant slugs keep Unicode letters/marks/digits (`\p{L}\p{M}\p{N}`), never `a-z0-9` only — covered by `AttributeKeyTests` and `MultilingualDataTests`
- Status/enum fields in DTOs are already code-like strings (`active`, `in-stock`, `Completed`) — the UI translates them too

## Key rules (see [[Coding Rules & Conventions]] for the full list)
- All APIs async
- All list queries paginated, returned as `ApiResponse<PagedResult<T>>`
- Use `Select` projections, never return full entities
- `AsNoTracking()` for reads
- Explicit transactions for Sales, Returns, Stock Adjustments
- Optimistic concurrency on `InventoryStock`

## Regression fixes (2026-12-22)

- **Bulk (cursor) lists (2026-12-22):** `Common/Pagination/ICursorQuery`, `CursorQueryValidator<T>`, `CursorKey`, `CursorPaging.TakeAsync`; `Paging.MaxBulkPageSize` = 5,000; `SharedKernel CursorPage<T>`; `COMMON.INVALID_CURSOR`. Used by `pos/items/snapshot`, `product/bulk`, `report/inventory-valuation/bulk`, `report/slow-movers/bulk`.
- **Stock exports (2026-12-24):** the two stock bulk lists alone take a `limit` up to `Paging.MaxStockExportSize` = 200,000 (one request), because each page adds up all the stock again.
- **Concurrent saves (2026-12-22):** `Common/UniqueRaces` (`OrExistingAsync` for requests with a client id, `SaveCheckingAsync` for unique values); `Common/Interfaces/IBranchStockLock` → `Infrastructure/Services/BranchStockLock`; the exception middleware maps a unique violation (SQLSTATE 23505, read from `DbException.SqlState`) to 409 `COMMON.DUPLICATE`. `Paging.MaxPage` (= int.MaxValue / 200) bounds every paged list (B16), and `Paginator` works the offset out in 64 bits.
- **Big-shop queries (2026-12-23):** `InventoryControl/Common/StockPositionStats`; `IPaginator.PaginateAsync(ordered, reversed, paging, count, load)` (count supplied, second half read from the end) and `PaginateAsync(list, paging, load)` (in-memory page with a loader). No aggregate over a navigation inside GroupBy (`QueryShapeTests`).
