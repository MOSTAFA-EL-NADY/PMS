# PMS — Feature Implementation Status

_Product Management System (.NET 10 + Angular 20 + PostgreSQL). Snapshot of implemented and unimplemented work, last checked against the code on 2026-12-21 (`master` = `b902595`, after PR #69). The living, more detailed version is `PMS_Memory/06 Status/Implementation Status.md`; the stakeholder roll-up is `PMS-Project-Status.xlsx`._

## Implemented so far
- **Phase 0 — Foundations**: Clean Architecture, EF Core, DI, `ApiResponse`, CORS, exception middleware, validation pipeline, centralized pagination
- **Logging** (2026-12-21, `docs/logging-plan.md`): Serilog to console + rolling JSON file (30 days) + Seq when configured; correlation id on every line and on error responses (shown to the user as a reference); tenant/user on every line; slow requests, sign-in and permission refusals, offline-sync rejections and browser errors logged; no passwords, tokens or personal data. **Left:** a production host and Seq on it (no CD yet), alerts (the desktop edition's "export logs" button is in PR #75)
- **Documentation** (2026-12-21): root `README.md`; backend module READMEs; old specs moved to `docs/archive/`. The user guide is kept outside the repository; its screenshots come from the on-demand Playwright workflow as a download.
- **Phase 1 — Catalog**: Products + Categories/Attributes (full CRUD, seeded), variant matrix (size × color…) with per-variant SKU/barcode/pricing, product media upload
- **Phase 2 — Auth & multi-tenancy**: register, login, `/me`, JWT, route guard, tenant isolation (composite tenant FKs enforced at DB level)
- **Phase 3 — Inventory**: stock list, KPIs, adjust, audit log, optimistic concurrency, reorder-point editing
- **Phase 3.5 — Stock transfers** + transfer history + Adjust / Transfer / Add-Item modals
- **Stores**: list / create / edit / deactivate
- **Localization (English + Arabic RTL)**:
  - API returns translatable **error codes** (`{ code, devMessage, field?, params? }`), never user-facing text
  - **Per-user language** (`Users.PreferredLanguage`, `PUT /api/auth/me/preferences`), switchable anytime; applied at sign-in on any device
  - **Every screen** translated with Transloco; full RTL layout; Arabic font
  - Locale-aware dates, numbers, money (tenant currency) and percents — Western digits in Arabic
  - **User data in any language** (Unicode attribute keys, tenant slugs, SKUs; Arabic comma in the variant generator)
- **Phase 4 — POS**: scan/search, NgRx cart, checkout in one transaction (server-side pricing, tenant default tax, idempotent, 409 + auto-retry), split tender, English printed receipt, sales history, void (24 h), Settings → Taxes
- **Offline POS**: an open POS keeps selling offline (IndexedDB queue, offline catalog snapshot, offline receipt) and syncs through `POST /api/pos/sync`
- **Phase 5 — Returns & Refunds** (2026-10-31): partial/full returns within 30 days, server-side refunds, restock + `Return` audit, return wizard, English return slip
- **Phase 5 — Purchasing & Suppliers** (2026-11-07): suppliers CRUD, purchase orders (draft → ordered → received / closed / cancelled), receiving against a PO (stock + cost + `Receipt` audit), partial supplier payments, amount owed per supplier
- **Phase 6 — Reports & Dashboard** (2026-11-21): real dashboard, `/reports` (sales, products, stock valuation, slow movers, profit, suppliers), cost-at-time-of-sale snapshot, Excel/PDF export in the user's language
- **Expenses** (2026-11-21): one-off + recurring expenses, net profit (P&L)
- **Discounts & Promotions** (2026-12-16, part 1): promotions (percentage / fixed per unit / buy X get Y on all items, categories or products, for a period, switchable), manual line and sale discounts at the till, one pricing engine on the server mirrored exactly at the POS, tax after discounts, discounts on receipts / history / offline sales, refunds and reports after discounts
- **CRM & Loyalty** (2026-12-16): customer register + customer page (purchase history, points ledger, manual adjustments), customer on a POS sale (offline too), points earned per sale and reversed on void / returns, computed tiers, Settings → Loyalty; paying with points at the till (online, atomic, given back by voids and returns)
- **Purchase invoice** (2026-12-17, PR #30): goods received without a PO in one step (stock, cost, owed), supplier invoice number, scan to add, quick-create of an unknown item
- **Barcodes, new selling prices, shelf labels** (2026-12-18, PR #31): internal `200…` EAN-13 barcodes, a new selling price choice when an invoice changes the cost, labels on a roll or A4 printed in the browser
- **Barcode follow-ups** (2026-12-18, PR #32): attributes for a new category in the New item dialog (values print on labels), label layout fixes
- **UI polish** (2026-12-17): a shared quantity stepper on every whole-number field (PR #28) and one sales trend chart for the dashboard and reports (PR #29)
- **CI + quality gates** (2026-12-15): GitHub Actions on every push/PR to `master` — backend build + tests on PostgreSQL + architecture tests + coverage gate, security job (gitleaks, Semgrep CE, NuGet advisories), i18n check + production build, Playwright e2e; Dependabot
- **Platform admin, parts 1 to 5, and the public landing page** (2027-01-02, PR A1 #96, A2 #97, A3 #98, A4 #99 and A5 #100 merged; the landing page not merged yet): a public page at `/` with what PMS does and the plan's monthly and yearly price, the cycle kept on the sign-up's trial; statistics on the admin's home page (shops per subscription state, new shops, ending soon, waiting payments, revenue and monthly recurring revenue, active users, sales, a new-shops chart, the busiest shops) and per shop, and emails (trial or period ending, ended, payment confirmed or rejected, a payment reported to PMS's admins, each once); payments by InstaPay / Vodafone Cash (the owner reports a transfer, the admin confirms it and the period moves on, or rejects it with a reason; the admin can record one; a reference once across every shop); monthly / yearly subscriptions (a 14-day trial for new shops, 7 grace days, an expired shop sees only the renewal and support page; the admin changes a shop's plan, cycle and dates, the prices and the platform settings); shops and their users (list, detail, suspend / resume, turn users off / on, password link, notes, timeline, find a user by email; a suspended shop sees "contact PMS support"), and before that a separate admin API (`PMS.Admin.Api`, own port and JWT key) and admin app (`src/Frontend/projects/admin`); admins made from the command line only; sign-in with a password and an authenticator code (set up at the first sign-in), change password, audit log, English + Arabic. **Left:** nothing from the plan (`docs/admin-app-plan.md`); later: prerendering the landing page for search engines
- **Testing**: 424 backend tests (242 unit + 182 integration on real PostgreSQL) + 8 architecture tests; 162 Playwright tests (2026-12-18, on `fix/barcode-labels-attributes`) — localization audit of every screen in both languages, an Arabic-data walkthrough of every implemented feature, the full POS cycle incl. offline, a heavy reports suite checked against an independent oracle, and the pricing engine checked against shared vectors in both C# and TypeScript (`npm run e2e`)

**Legend:** `Done` = implemented & verified · `Partial` = started, with gaps · `Mock` = UI exists but uses static data (already localized) · `Not started` = no backend or frontend yet

> **Localization is part of the definition of done for every feature below.** When a module is built it must: return `ErrorCodes` codes (never text) from the API; send statuses/types as codes; accept data in any script; put every UI string in both `en.json` and `ar.json`; format via the locale pipes; use RTL-safe CSS; and be added to the Playwright localization audit + feature tests. Checklist: `PMS_Memory/01 Architecture/Localization.md`.

---

## 1. Core features

| # | Feature / Module | Backend | Frontend | Target Phase | Notes | Localization requirements when built |
|---|---|---|---|---|---|---|
| 1 | POS / Checkout (cart, scan, pay, complete sale) | Done | Done | Phase 4 | **Done:** scan/search, NgRx cart, taxed checkout, split tender, English printed receipt, sales history, void. Discounts and promotions: done (#3). **Left (other modules):** hold/park, email/SMS receipts (#21), payment gateway (#20). Customer on a sale: done with CRM (#5). | On-screen POS in cashier's language; **printed receipts English-only**; payment methods/statuses as codes; checkout failures as `ErrorCodes`; product search works on any-language names |
| 2 | Tax (VAT) | Done | Done | Phase 4 | **One default rate per tenant** (`/api/tax-rate/default`), tax-exclusive prices, per-line tax snapshot + SalesOrders.TaxTotal. Edited in Settings → Taxes. | Tax names are data; rates via `appPercent`, amounts via `money` |
| 3 | Discounts & Promotions | Done | Done | Phase 8 | **Built 2026-12-16 (part 1):** `api/promotions` + Pricing screen; best promotion per line (greedy), a manual line discount replaces it, a sale discount comes last; discounts before tax; the POS mirrors the server's engine exactly (shared test vectors); offline sales keep their discounts; refunds and reports after discounts. No discount makes an item or a sale free (only buy X get Y frees an item). **Left:** coupon codes, price books, discount permissions. | Done: type/scope/status and discount sources as codes, `PROMOTION.*` / `DISCOUNT.*` codes, names and reasons as data, English receipt lines |
| 4 | Returns & Refunds | Done | Done | Phase 5 | **Built 2026-10-31.** Loyalty points reversed on return (2026-12-16). **Left:** exchanges, offline/no-receipt returns, gateway refunds, manager approval. | Reasons/conditions as fixed codes (`returns.reasons.*`, `returns.conditions.*`) + free-text note as data; `RETURN.*` error codes; return slip English-only |
| 5 | Customers / CRM | Done | Done | Phase 7 | **Built 2026-12-16:** customers CRUD + deactivate, search (name / email / phone digits in any script), customer page with purchase history, customer on a POS sale (picker, quick-add, offline from recent customers). **Left:** segmented promotions, marketing messages, import, merging duplicates. | Done: names any language, phones LTR and matched on digits, tier as a code, `CUSTOMER.*` codes |
| 6 | Loyalty (points & tiers) | Done | Done | Phase 7 | **Built 2026-12-16:** `LoyaltyTransactions` ledger (earn, void / return reversal, adjustments), atomic balances, tiers computed from lifetime points against tenant thresholds, Settings → Loyalty (amount per point, e.g. 100 = 1 point; switched off = no points shown at the till). **Paying with points** (2026-12-16): a tender at the tenant's point value, online only, spent atomically, given back by voids and returns. | Done: tiers and ledger types as codes, points via `appNumber`, `LOYALTY.*` codes |
| 7 | Suppliers | Done | Done | Phase 5 | **Built 2026-11-07:** CRUD, deactivate, case-insensitive names, amount owed per supplier. **Left:** statements, payment methods, performance metrics. | Supplier data any language; status as code |
| 8 | Purchase Orders / Receiving | Done | Done | Phase 5 | **Built 2026-11-07:** PO life cycle, receiving against a PO (partial, idempotent, 409 on a concurrent receipt; stock + cost + `Receipt` audit), partial supplier payments. **Purchase invoice** (no PO) built 2026-12-17 (PR #30); new selling prices, barcodes and labels 2026-12-18 (PR #31). Invoice import from Excel/CSV (review screen, supplier item codes) 2026-12-18 (phase 3, branch `feature/purchase-invoice-import`). **Left:** ETA e-invoice and OCR import, printed/emailed PO, supplier returns, landed costs, vendor catalog sync. | PO status as code (`purchases.status.*`); receiving errors as codes |
| 9 | Reports & Dashboard | Done | Done | Phase 6 | **Built 2026-11-21:** `/api/report/*`, dashboard + `/reports`, Excel/PDF export (browser, user's language), Profit tab (net profit with expenses), Suppliers tab. Cashier report (2026-12-19). **Left:** stock aging by receipt date, scheduled reports, shifts (drawer open/close). | **Reports follow the user's language**; APIs return numbers/ISO dates/codes |
| 10 | Expenses | Done | Done | Phase 6 | **Built 2026-11-21:** one-off + recurring, created on read. **Left (by design):** expense categories table, input VAT, attachments. | Category is free text (data) |
| 11 | User management | Done | Done | RBAC phase 2 | **Built 2026-12-18:** `/users` on the real API: add with a temporary password (changed at first sign-in), edit, disable/enable, reset password; a manager manages cashiers only; the last Admin is kept. **Left:** email invites (no email sending yet). | Done: `users.*`, `permissions.*`, `auth.changePassword.*`, `USER.*` / `ROLE.*` / new `AUTH.*` codes; the new user's language is picked on the form |
| 12 | Permissions / RBAC granularity | Done | Done | Next | **Phase 1 built 2026-12-18:** 23 permission keys, `RolePermissions`, every command/query checked on the server (403 `AUTH.FORBIDDEN`, before validation), `/me` returns the list. **Phase 3 (2026-12-18):** screens, the start page and buttons follow the role. **Phase 4 (2026-12-19):** cashier limits: costs hidden on the stock overview, manual discount limit (Settings → Discounts), one branch, own sales, offline sales re-checked and flagged for review. **Left (optional):** manager PIN (phase 5), role editor (phase 6). | Done: `AUTH.FORBIDDEN` / `AUTH.USER_DISABLED` / `AUTH.STORE_NOT_ALLOWED` / `DISCOUNT.ABOVE_LIMIT` translated; review reasons as codes |
| 13 | Settings | Done | Done | Next | Taxes, Discounts, Loyalty and **General** (business name + phone, read-only currency, main time zone; 2026-12-20) are real, Security links to Users and change password, Integrations was removed. **Payment methods** (2026-12-21): card and wallet on or off (cash always on); the API refuses a method that is off (`PAYMENT.METHOD_DISABLED`), offline sales paid that way are flagged for review. **Receipts** (2026-12-21): line under the business name, closing message, branch address / business phone / points on or off, live preview; applies to receipts and return slips, kept on the device for offline. No tax number on the receipt. Every Settings section is real. **Time zones built 2026-12-20:** `Tenants.TimeZone` (Settings → General, `settings.manage`) and `Stores.TimeZone` (branch form, `stores.manage`), existing rows `Africa/Cairo`, a new sign-up takes the browser's zone. The server decides every calendar day with them (report days, "today" for recurring expenses and supplier payments, supplier aging), and the UI builds report periods and shows dates in them, never in the computer's zone. Void stays 24 hours and returns 30 days (decided 2026-12-20). | Done: zone pickers show a localized name, the IANA id and the offset; `COMMON.INVALID_TIMEZONE` translated |
| 14 | NgRx state (cart/session/store context) | — | Partial | Phase 4 | `@ngrx/signals` CartStore holds the POS cart + store context; session still in AuthService. | Keep language in `LanguageService` (or move it into the session slice) |
| 15 | Offline mode (IndexedDB + batch sync) | Done | Partial | Phase 4 | **Done:** `/api/pos/sync`, IndexedDB queue, auto sync, offline catalog + receipt. **Left:** service worker — reloading or opening the app offline fails. | Service worker must cache `i18n/*.json` + fonts; queued-sync failures keep error codes |

---

## 2. Partial Implementations (gaps within delivered modules)

| # | Area | Gap |
|---|---|---|
| 16 | Product edit | No multi-store initial stock on create; images can only be added after the product is first saved. |
| 17 | Barcode generator | Partly built 2026-12-18 (PR #31): internal `200…` EAN-13 barcodes on request (product form and New item dialog) and shelf labels with bars drawn in the browser. QR codes are not generated. Scanning existing EAN-13/QR codes at the POS works. **Merged 2026-12-18 (PR #32):** attributes for a new category in the New item dialog (values print on labels) and label layout fixes (Arabic not cut, digits centred under the bars, price on its own line, long SKUs wrap, print job named `labels-PO-…`). The "PDF won't open" item was dropped. |
| 18 | Inventory | Reorder **alerts** / recommendations, bulk import/export and unit conversion not built; reserved qty always 0 (needs hold/park). |
| 19 | Mock screens | None left: `StaticDataService` was removed on 2026-12-20. Every Settings section is real since 2026-12-21. |

---

## 3. Cross-Cutting / Operational

| # | Item | Category | Status / localization note |
|---|---|---|---|
| 20 | Payment gateway integration (`PaymentGatewayAdapter` not built) | Integrations | Not started. Gateway errors mapped to `ErrorCodes` |
| 21 | Email / SMS receipts (printing is done, English-only) | POS | Not started. Email/SMS need server-side templates |
| 22 | Refresh tokens | Security | Not started. **Forgot password by email is built (2026-12-19):** single-use 30-minute link in the user's language, older sessions end, same answer for unknown emails; SMTP via settings (otherwise files in `App_Data/mail`). Sign-in endpoints are rate-limited (10/min per address). |
| 23 | Secrets management in production (vault / managed secrets) | Security | Dev done (2026-12-16): DB password and JWT key moved to user-secrets / env vars; no secret left in `appsettings*.json`. Old DB password remains in git history — rotate it. A production secret store comes with CD |
| 24 | CD (deployment pipeline) | DevOps | Not started — CI is done (`.github/workflows/ci.yml`) |
| 25 | Frontend unit tests (Karma) | Testing | None written yet |
| 26 | Backend module READMEs (endpoints, tables, rules) | Docs | **Done 2026-12-21:** one README per module in `src/Backend/PMS.Application/Features/<Module>/` (12) |
| 27 | Desktop offline version (one shop, one PC, no network) | Platform | **Built (PR #75, merged 2026-12-22).** Electron + portable PostgreSQL 17, the same code in `Hosting:Mode=Desktop`: setup + recovery key, encrypted backups, 14-day trial + PC-bound license, direct printing, log export, NSIS installer. **Left:** test on a clean Windows PC and a real thermal printer, code signing. Plan: `docs/desktop-implementation-plan.md`. Mobile later |

---

### Summary counts
- Core features: **15** — Done on both layers: **11** (POS, tax, returns, CRM, loyalty, suppliers, POs, reports, expenses, user management, permissions)
- Backend not started: **0**; partial: **1** (settings)
- Frontend mock / not started: **0**
- Partial gaps in done modules: **4**
- Cross-cutting / ops items: **7**
