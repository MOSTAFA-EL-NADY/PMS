# PMS — Feature Implementation Status

_Product Management System (.NET 10 + Angular 20 + PostgreSQL). Snapshot of implemented and unimplemented work. The living, more detailed version is `PMS_Memory/06 Status/Implementation Status.md`._

## Implemented so far
- **Phase 0 — Foundations**: Clean Architecture, EF Core, DI, `ApiResponse`, CORS, exception middleware
- **Phase 1 — Catalog**: Products + Categories/Attributes (full CRUD, seeded), variant matrix (size × color…) with per-variant SKU/barcode/pricing, product media upload
- **Phase 2 — Auth & multi-tenancy**: register, login, `/me`, JWT, route guard, tenant isolation (composite tenant FKs enforced at DB level)
- **Phase 3 — Inventory**: stock list, KPIs, adjust, audit log, optimistic concurrency, reorder-point editing
- **Phase 3.5 — Stock transfers** + transfer history + Adjust / Transfer / Add-Item modals
- **Stores**: list / create / edit / deactivate
- **Localization (English + Arabic RTL)**:
  - API returns translatable **error codes** (`{ code, devMessage, field?, params? }`), never user-facing text
  - **Per-user language** (`Users.PreferredLanguage`, `PUT /api/auth/me/preferences`), switchable anytime; applied at sign-in on any device
  - **Every screen** (real-API and mock) translated with Transloco; full RTL layout; Arabic font
  - Locale-aware dates, numbers, money (tenant currency) and percents — Western digits in Arabic
  - **User data in any language** (Unicode attribute keys, tenant slugs, SKUs; Arabic comma in the variant generator)
- **Testing**: 52 backend tests (incl. error-contract and multilingual-data tests); Playwright e2e suite — localization audit of every screen in both languages + an Arabic-data walkthrough of every implemented feature (`npm run e2e`)

**Legend:** `Done` = implemented & verified · `Partial` = started, with gaps · `Mock` = UI exists but uses static data (already localized) · `Not started` = no backend or frontend yet

> **Localization is part of the definition of done for every feature below.** When a module is built it must: return `ErrorCodes` codes (never text) from the API; send statuses/types as codes; accept data in any script; put every UI string in both `en.json` and `ar.json`; format via the locale pipes; use RTL-safe CSS; and be added to the Playwright localization audit + feature tests. Checklist: `PMS_Memory/01 Architecture/Localization.md`.

---

## 1. Not-Implemented Features (core)

| # | Feature / Module | Backend | Frontend | Target Phase | Notes | Localization requirements when built |
|---|---|---|---|---|---|---|
| 1 | POS / Checkout (cart, scan, pay, complete sale) | Partial | Partial | Phase 4 | **Done end to end:** item scan/search, NgRx cart, checkout in one transaction (server-side pricing, tenant default tax, idempotent, 409 + auto-retry), success screen. **Left:** receipt print view (English-only), void, discounts, offline. | On-screen POS in cashier's language; **printed receipts English-only**; payment methods/statuses as codes; checkout failures as `ErrorCodes`; product search works on any-language names |
| 2 | Tax (VAT) | Done | Done | Phase 4 | **One default rate per tenant** (`/api/tax-rate/default`), tax-exclusive prices, per-line tax snapshot + SalesOrders.TaxTotal. Edited in Settings → Taxes. | Tax names are data; rates via `appPercent`, amounts via `money` |
| 3 | Discounts & Promotions | Not started | Mock | Phase 5 | Discounts, Promotions tables; `pricing` screen is mock. | Promo type/status as codes (`pricing.type.*`, `pricing.status.*`); offer text composed from keys, never concatenated English; coupon errors as codes |
| 4 | Returns & Refunds | Done | Done | Phase 5 | **Built 2026-10-31:** `Returns` + `ReturnLines`, `POST/GET /api/returns` (+ totals, detail), partial returns within 30 days, server-side refunds (tax incl., no rounding drift), per-line restock + `Return` audit, return numbers per store, `/returns` screen + wizard (also from sales history), English return slip. **Left:** loyalty reversal, exchanges, offline/no-receipt returns. | Reasons/conditions as fixed codes (`returns.reasons.*`, `returns.conditions.*`) + free-text note as data; `RETURN.*` error codes; return slip English-only |
| 5 | Customers / CRM | Not started | Mock | Phase 5 | Customers table + CRUD; `customers` screen is mock. | Names in any language, search on Arabic names; phones LTR; tier as a code |
| 6 | Loyalty (points & tiers) | Not started | Not started | Phase 5 | LoyaltyTiers + LoyaltyTransactions ledger. | Tier names as codes or tenant data (decide); points via `appNumber` |
| 7 | Suppliers | Not started | Mock | Phase 5 | Suppliers table + CRUD; `suppliers` screen is mock. | Supplier data any language; status as code |
| 8 | Purchase Orders / Receiving | Not started | Mock | Phase 5 | PurchaseOrders, PurchaseOrderLines (+QuantityReceived). PO receipt updates stock + cost. `purchases` screen is mock. | PO status as code (`purchases.status.*`); receiving errors as codes |
| 9 | Reports & Dashboard | Done | Done | Phase 6 | **Built 2026-11-21:** `/api/report/*` (summary vs previous period, daily trend in the user's time zone, categories, stores, product performance, inventory valuation, slow movers); voids excluded, returns netted on their own date, cost snapshot per sale line. Dashboard + `/reports` on the real API. **Left:** PDF/Excel export, net profit, stock aging. | **Reports follow the user's language**; APIs return numbers/ISO dates/codes; decide how server-side PDF/Excel exports get translated |
| 10 | User management | Partial | Mock | Phase 5 | Roles seeded; no user CRUD/invite. `users` screen is mock. | Roles as codes (`roles.*`); set the new user's initial `PreferredLanguage` on invite/edit |
| 11 | Permissions / RBAC granularity | Not started | Not started | Phase 5 | Permissions, RolePermissions tables; endpoints only check `[Authorize]`, not role/permission. | Permission names/descriptions as keys; 403 responses as an `ErrorCodes` code |
| 12 | Settings | Not started | Mock | Phase 5 | Tenant/store settings, currency, etc.; `settings` screen is mock. | Currency names from `Intl` (already); time-zone ids shown as-is |
| 13 | NgRx state (cart/session/store context) | — | Partial | Phase 4 | `@ngrx/signals` CartStore holds the POS cart + store context; session still in AuthService. | Keep language in `LanguageService` (or move it into the session slice) |
| 14 | Offline mode (IndexedDB + batch sync) | Not started | Not started | Phase 4 | Offline POS queue + `/pos/sync` reconciliation. | Service worker caches `i18n/*.json` + fonts; queued-sync failures keep error codes |

---

## 2. Partial Implementations (gaps within delivered modules)

| # | Area | Gap |
|---|---|---|
| 15 | Product edit | No multi-store initial stock on create; images can only be added after the product is first saved. |
| 16 | Barcode generator | Not built (barcodes are typed in today). |
| 17 | Inventory | Reorder **alerts** and bulk import/export not built; reserved qty always 0 (set by future sales). |
| 18 | Audit log | `InventoryAuditLog` has Sale/Return/Receipt types defined, but only Adjustment/Transfer entries are produced so far. |
| 19 | Mock screens | Dashboard, POS, reports, customers, purchases, suppliers, pricing, returns, users, settings read `StaticDataService` (they are fully localized; their translation keys should be kept when wiring the real API). |

---

## 3. Cross-Cutting / Operational (not started)

| # | Item | Category | Localization note |
|---|---|---|---|
| 20 | Payment gateway integration (PaymentGatewayAdapter is a placeholder) | Integrations | Gateway errors mapped to `ErrorCodes` |
| 21 | Receipt generation (print / email / SMS) | POS | Printed receipts English-only; email/SMS need server-side templates (no UI to translate codes) |
| 22 | Refresh tokens / password reset / forgot-password | Security | Reset emails in the user's `PreferredLanguage` |
| 23 | Secrets management (DB password is plaintext in appsettings.Development.json) | Security | — |
| 24 | CI/CD workflows (.github/workflows referenced in docs, not present) | DevOps | Run `npm run i18n:check`, `dotnet test` and `npm run e2e` in the pipeline |
| 25 | Frontend unit tests (Karma) — none written yet | Testing | — |

---

### Summary counts
- Not-implemented features (core): **14**
- Backend not started: **11** (POS backend partial)
- Frontend mock / not started: **14** (all mock screens already localized)
- Partial gaps in done modules: **5**
- Cross-cutting / ops items: **6**
