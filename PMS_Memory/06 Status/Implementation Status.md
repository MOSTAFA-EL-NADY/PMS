---
tags:
  - status
  - living-doc
---

# Implementation Status

**This is the most important note in the vault — keep it current.** Source: `docs/PMS_Unimplemented_Features.md`, cross-checked directly against the code in `src/Backend` and `src/Frontend` (controllers read, migrations listed) as of the last update. Recent commits (`git log`): `f166295 upload unimplemented feature`, `4bbb57f inventory Stock feature`, `e36d42f adding catalog prodcuts`, `82082e0 updating DB schema and some design`, `d042d4f relate attributes to category` — consistent with the phase breakdown below.

**Legend:** 🟢 Done (implemented & verified) · 🟡 Partial (started, with gaps) · 🟠 Mock (UI exists but reads `StaticDataService`) · 🔴 Not started

## Delivered phases
- **Phase 0 — Foundations**: Clean Architecture skeleton, EF Core, DI, `ApiResponse`/`PagedResult`, CORS, centralized exception middleware; validation pipeline + centralized pagination (`IPaginator`) — see [[Backend Architecture]]
- **Phase 1 — Catalog**: Products + Categories/Attributes, full CRUD, seeded — see [[Product Catalog]]
- **Phase 2 — Auth & multi-tenancy**: register, login, `/me`, JWT, route guard, tenant isolation — see [[Multi-Tenancy]]
- **Phase 3 — Inventory**: stock list, KPIs, adjust, audit log, optimistic concurrency — see [[Inventory Management]]
- **Phase 3.5 — Stock transfers**: Adjust / Transfer / Add-Item modals
- **Stores** management (list/create/edit/deactivate)
- **Localization (EN/AR)** — every screen bilingual + RTL, coded API errors, per-user language, locale formatting, any-language data, Playwright e2e — see [[Localization]]
- **Phase 5 — Returns & Refunds** (2026-10-31, branch `feature/returns-refunds`): returns against a sale (partial/full, 30-day window), server-side refunds, restock + `Return` audit, `/returns` screen, return wizard, English return slip — see [[Returns & Refunds]]
- **Phase 5 — Supplier payments** (2026-11-07, branch `feature/po-payments`): partial payments on a PO (amount, date, note; pay the remaining; remove a mistaken one), paid / remaining / payment status on POs, what is owed per supplier — see [[Purchasing & Suppliers]]
- **Reports phase 2b — Supplier reports** (2026-11-21): Suppliers tab — per supplier received / paid / owed now / delivery time / on time, owed by age, cost changes; export — see [[Reports & Analytics]]
- **Reports phase 2a — Expenses + profit & loss** (2026-11-21): expenses module (one-off + recurring), Profit tab with net profit, P&L export — see [[Expenses]]
- **Phase 6 — Reports & Dashboard** (2026-11-21, branch `feature/reports-dashboard`): real dashboard (KPIs vs previous period, daily trend in the user's time zone, low stock, recent sales, payment mix, top products) and `/reports` (sales, products, stock valuation, slow movers); cost-at-time-of-sale snapshot on sale lines (`SalesLineUnitCost` migration, older lines flagged as estimates) — see [[Reports & Analytics]]
- **Phase 5 — Purchasing & Suppliers** (2026-11-07, branch `feature/purchasing-suppliers`): suppliers CRUD + deactivate, purchase orders (draft → ordered → partially received → received, close short, cancel), receiving against a PO (stock + `Receipt` audit + last-received cost), `/suppliers`, `/purchases` list/editor/detail — see [[Purchasing & Suppliers]]

## Per-feature status
| Feature | Backend | Frontend | Note |
|---|---|---|---|
| [[Product Catalog]] | 🟢 | 🟢 | core CRUD + media + variant matrix done; barcode generator still a gap |
| [[Multi-Tenancy]] (auth/register/login) | 🟢 | 🟢 | |
| [[Inventory Management]] | 🟢 | 🟢 | reorder *alerts* and bulk import still missing; transfer history + reorder-point editing done |
| [[POS & Checkout]] | 🟢 | 🟢 | **POS stage done**: scan/search, NgRx cart, checkout (one transaction, server-side pricing + tenant default tax, idempotent, 409 + auto-retry), **split tender in the UI**, **English printed receipt** (POS success + reprint), **sales history** (`/sales`), **void** (24h window, restock + `Void` audit, reason required), Settings → Taxes. Other modules: discounts, hold/park, email/SMS receipts, gateway, offline |
| [[Pricing, Discounts & Promotions]] | 🔴 | 🟠 | |
| [[Returns & Refunds]] | 🟢 | 🟢 | Backend done + tested (unit + 8 integration). Frontend on the real API (`/returns` list/KPIs/detail, return wizard from `/returns` and sales history, English return slip), localized, covered by e2e (all 45 pass, 2026-10-31) and checked in the browser in Arabic. Not built: loyalty reversal, exchanges, offline/no-receipt returns |
| [[CRM & Loyalty]] | 🔴 | 🟠 | |
| [[Purchasing & Suppliers]] | 🟢 | 🟢 | Built 2026-11-07: suppliers (CRUD, deactivate, case-insensitive names), POs (life cycle, PO-12 per tenant, status tiles/search/filters, editor with item picker, detail), receiving against a PO (partial, over-receipt refused, note when a cost differs, idempotent, 409 on a concurrent receipt; stock + Receipt audit + CostPrice). Localized, unit + integration + e2e. **Payments** (branch `feature/po-payments`): partial payments, pay remaining, remove a mistaken payment, payment status/filters on POs, amount owed per supplier. Not built: manual receipt (no PO), printed/emailed PO, vendor catalog sync, supplier metrics, payment methods/statements, permissions |
| [[Reports & Analytics]] | 🟢 | 🟢 | Built 2026-11-21: `ReportController` (summary, trend, categories, stores, products, inventory valuation + totals, slow movers), dashboard + `/reports` on the real API, localized, unit + integration + e2e. Voids out, returns on their own date (tax excluded), cost at time of sale. Export to Excel / PDF built (browser-generated, user's language). Net profit via the Profit tab + [[Expenses]]; Suppliers tab (received / paid / owed, owed by age, delivery time, on-time, cost changes) (2026-11-21). Not built: cashier report (2c), stock aging by receipt date, permission check |
| [[Expenses]] | 🟢 | 🟢 | Built 2026-11-21: one-off + recurring expenses (weekly / monthly / quarterly / yearly; created on read, once per date; pause skips; edits apply forward; delete keeps history), `/expenses`, profit report. Simple by design: text categories, no background job, no input VAT, server UTC "today". No permission check |
| [[Multi-Store & RBAC]] — stores | 🟢 | 🟢 | list/create/edit/deactivate at `/stores` |
| [[Multi-Store & RBAC]] — user mgmt | 🟡 | 🟠 | roles seeded, no CRUD/invite |
| Permissions / granular RBAC | 🔴 | 🔴 | `[Authorize]` only, no permission checks |
| Settings | 🟡 | 🟡 | Taxes section is real (tenant default rate); other sections mock |
| NgRx (cart/session/store context) | — | 🟡 | `@ngrx/signals` `CartStore` holds the POS cart + store context; session is still `AuthService` |
| [[Offline Sync]] | 🟢 | 🟡 | Backend `POST /api/pos/sync` done. Frontend done for an **open** POS: IndexedDB queue, auto sync (reconnect / 15 s / manual), offline catalog snapshot + stock estimate, offline receipt, rejected-sale dialog, network failure mid-checkout falls back to the queue. Covered by e2e and manually verified by the user with the API stopped (2026-10-31). **Not built:** service worker, so the app can't be reloaded/opened offline |
| [[Localization]] (AR/EN) | 🟢 | 🟢 | backend done (coded error contract, `Users.PreferredLanguage`, `PUT /api/auth/me/preferences`). Frontend: **every screen** (real-API and mock) fully translated, RTL, locale-aware date/number/money/percent formatting. User data may be in any language (Unicode attribute keys, tenant slugs, variant SKUs; Arabic comma accepted in the variant generator). Verified by the Playwright suite (`npm run e2e`) |

> **Every 🔴/🟠/🟡 row above must pass the [[Localization]] checklist when it's built** — codes not text from the API, keys in both `en.json` and `ar.json`, locale pipes, RTL-safe CSS, any-language data, and e2e coverage. The mock screens are already translated; keep the existing keys when wiring them to the real API.

## Partial-implementation gaps within "done" modules
- Product variants: done — full size×color matrix with per-variant SKU/barcode/pricing, generator UI, and deactivate-on-omit (see [[Product Catalog]])
- Product media: done — upload/delete/set-primary via `IFileStorageService` (local disk today, blob later); images only attachable after the product is saved
- Product edit: no multi-store initial stock on create (Barcode field is now in the modal, with per-tenant uniqueness validated in the Create/Update handlers)
- Inventory: `Reserved` always 0 (sales decrement stock directly; reserving needs a hold/park feature) — transfer history and ReorderPoint editing are now done
- Stores: done — list/create/edit/deactivate at `/stores`; no hard delete by design (deactivate instead)
- Schema hardening: done — composite tenant FKs are **enforced at the DB level** as of migration `CompositeTenantForeignKeys` (17 FKs, verified by cross-tenant insert rejection; see [[Multi-Tenancy]])
- `InventoryAuditLog`: every type is produced — Adjustment, Transfer, Sale, Void, Return and (since 2026-11-07) Receipt from purchase orders
- Purchasing: any signed-in user can send, receive, close and cancel POs, record and remove supplier payments, and so change cost prices (no permission checks yet); no receipt without a PO
- Void: any signed-in user can void (no permission checks yet); window is 24h, not a business day, because tenants have no time zone

## Cross-cutting / operational gaps
- Payment gateway integration — `PaymentGatewayAdapter` is a placeholder
- Receipt email/SMS (printing is done, English-only)
- Refresh tokens, password reset / forgot-password
- Secrets management — **DB password is currently plaintext in `appsettings.Development.json`** — flag this if touching config, don't commit real secrets alongside it
- File storage is **local disk** (`LocalFileStorageService` → `wwwroot/uploads/`, gitignored) — deliberate offline-first choice; blob storage means a new `IFileStorageService` implementation and nothing else
- Quality gates (2026-12-15, branch `ci/free-quality-gates`): architecture tests, analyzers + `.editorconfig`, coverage report + gate, a `security` CI job (gitleaks, Semgrep CE with PMS rules, NuGet advisories), npm audit and format check (report-only), Dependabot, `/pms-review` with three Claude Code subagents, optional comments-only `@claude` workflow — see CLAUDE.md → Quality gates & review
- CD (deployment) — no pipeline yet. CI exists: `.github/workflows/ci.yml` runs backend build + tests (Testcontainers Postgres), frontend `i18n:check` + production build, and Playwright e2e against a Postgres service; pushes/PRs to `master` and `develop`. All three jobs green on PR #8 (2026-12-15) after fixing lost POS scans, margin double rounding and the Excel export (ExcelJS's `Workbook` arrived under `default` in the dev-server bundle, so every Excel export failed in the browser)
- Frontend unit tests (Karma) — none written yet
- **E2E (Playwright, `src/Frontend/e2e`)**: 87 tests (all passing on CI 2026-12-15: +1 same-frame POS scans test, +1 ExcelJS loading unit test; before that 85, all passing 2026-11-21 with supplier reports: +1 Arabic suppliers-tab step, +1 export unit test, Suppliers tab in the localization audit; before that 83 with expenses: +1 Arabic expenses/profit walkthrough in `features.spec.ts`, +1 heavy profit check, +1 P&L export unit test; expense screens/dialogs and the Profit tab in the localization audit; before that 80, with report export: +4 export tests in the 25-test `@heavy` `reports.spec.ts`, +7 Node-only `report-export.unit.spec.ts`; before that 69 incl. the 21-test `@heavy` `reports.spec.ts` — ~1,200 sales over 90 days seeded via the API and checked against an independent TypeScript oracle, see [[Reports & Analytics]]; before that 48, +1 dashboard/reports test in `features.spec.ts` with Arabic data, and the dashboard (today, month) plus reports sales / bad range / products / stock added to the localization audit; before that 47, all passing 2026-11-07; +1 supplier-payments test in `features.spec.ts` and the payment card/dialogs in the audit; before that 46 — +1 purchasing test in `features.spec.ts`, suppliers/PO editor/detail/receive/close added to the localization audit; 45 on 2026-10-31, +1 returns test in `pos.spec.ts`, +1 in `features.spec.ts`, returns screens/wizard added to the localization audit) — `pos.spec.ts` (27, added 2026-10-31, incl. 5 offline-mode tests): the full POS cycle in English from catalog setup through EAN-13/QR/SKU scans, scanner bursts, stock caps, cash/card/wallet/split tender, receipt + print, a sale losing stock to another till, store switching, history + void and the narrow-screen drawer; plus 16 tests (incl. Settings → Taxes, a real taxed POS sale, a split-tender sale + English receipt + sales history + void, all with Arabic data) — a localization audit that renders every route + dialog in en and ar and fails on untranslated text or raw keys (data allow-listed), a scanner self-test, and an Arabic-data walkthrough of every implemented feature (register, categories/attributes, product variant matrix, stores, inventory add/adjust/transfer/history/reorder, translated server+client errors, per-user language across reload and re-login). Runs against the real API + Postgres; creates throwaway `e2e-*@example.test` tenants in the dev DB
- Backend tests: `dotnet test` runs 210 (91 unit incl. `SupplierAgingTests` + 119 integration incl. `SupplierReportsTests`, 2026-11-21 with supplier reports; before: 197 = 82 unit + 115 integration with expenses; before: 184 = 74 unit incl. `ReportRulesTests` + 110 integration incl. `ReportsTests`, with reports; before: 160 = 58 unit incl. `PurchasePaymentTests` + 102 integration, 2026-11-07 with payments; purchasing alone: 148 = 51 unit incl. `PurchaseOrderTests` + 97 integration incl. `PurchasingTests`; before purchasing: 124 = 40 unit incl. `SalesReturnTests` + 84 integration incl. `ReturnsTests`; before returns: 106 = 30 unit incl. domain rules for `SalesOrder`/`InventoryStock` + 76 integration incl. `OfflineSyncTests`, receipt numbering, fail-closed tenant interceptor, incl. `DatabaseIntegrityTests` (tenant filter on every `ITenantScoped` entity, cross-tenant FK rejected), a concurrent-checkout race, incl. multilingual-data round-trips, POS lookup, checkout, sales history, void, `RequestValidationTests` for paging/validation rules and `ListQueryTests` for the inventory status filter and paged lookups). Integration tests use `CustomWebApplicationFactory` against a Testing env where the seeder does **not** run, so each test creates its own category/products
- **Integration tests run on real PostgreSQL** — FKs, unique/filtered indexes, CHECK constraints, transactions and xmin are enforced as in production. Each test class gets a fresh migrated database (dropped afterwards). Server: `PMS_TEST_POSTGRES` env var (server-level connection string, e.g. local Postgres) if set, otherwise a Testcontainers `postgres:17-alpine` (needs Docker).

## Excel roll-up
`PMS-Project-Status.xlsx` (repo root) is a formatted roll-up of this note for stakeholders: a Dashboard with overall %, per-module progress and a chart; a Feature Status sheet with one row per feature (101 rows, Backend/Frontend dropdowns, formulas that recalculate); Risks & Caveats; and a Legend. **This note stays the authority** — the workbook is generated from it, so if they disagree, fix this note and regenerate.

## How to use this note
Before telling the user or writing code that assumes a feature "already exists," check this table. If you implement or discover a change to any row here, **update this file** — it's the one note in the vault meant to be edited frequently rather than treated as a stable reference.
