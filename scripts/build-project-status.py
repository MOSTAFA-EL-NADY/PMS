"""
Generates PMS-Project-Status.xlsx - the stakeholder-facing roll-up of project progress.

    python scripts/build-project-status.py

THE ROWS LIST BELOW IS THE SOURCE OF TRUTH for feature-level status. To record progress:
edit the relevant tuple, then re-run this script. Editing the .xlsx by hand is pointless -
the next run overwrites it.

Each row is:
    (Module, Feature, Backend, Frontend, Localized, Priority, Blocked By, Notes)

Backend/Frontend must be one of: Done, Partial, Mock UI, Not started, N/A.
Everything else in the workbook - percentages, counts, the chart, the dashboard - is
derived by Excel formulas from those two columns, so they are the only thing to maintain.

Keep this in step with PMS_Memory/06 Status/Implementation Status.md, which stays the
narrative authority. This file just holds the granular per-feature breakdown.
"""
from openpyxl import Workbook
from openpyxl.styles import Font, PatternFill, Alignment, Border, Side
from openpyxl.utils import get_column_letter
from openpyxl.worksheet.datavalidation import DataValidation
from openpyxl.formatting.rule import CellIsRule, DataBarRule
from openpyxl.chart import BarChart, Reference

PURPLE      = "8B5CF6"
PURPLE_DARK = "6D28D9"
INK         = "0A0A0F"
WHITE       = "FFFFFF"
GREY_TXT    = "6B7280"
BORDER      = "E5E7EB"

FILL = {
    "Done":        ("D1FAE5", "065F46"),
    "Partial":     ("FEF3C7", "92400E"),
    "Mock UI":     ("DBEAFE", "1E40AF"),
    "Mostly done": ("FEF3C7", "92400E"),
    "In progress": ("DBEAFE", "1E40AF"),
    "Not started": ("FEE2E2", "991B1B"),
    "N/A":         ("F3F4F6", GREY_TXT),
}

thin = Side(style="thin", color=BORDER)
BOX  = Border(left=thin, right=thin, top=thin, bottom=thin)


def header_cell(ws, row, col, text, fill=PURPLE, size=10):
    c = ws.cell(row=row, column=col, value=text)
    c.font = Font(bold=True, color=WHITE, size=size, name="Calibri")
    c.fill = PatternFill("solid", fgColor=fill)
    c.alignment = Alignment(horizontal="left", vertical="center", wrap_text=True)
    c.border = BOX
    return c


def title_block(ws, text, subtitle, width_cols):
    ws.merge_cells(start_row=1, start_column=1, end_row=1, end_column=width_cols)
    t = ws.cell(row=1, column=1, value=text)
    t.font = Font(bold=True, size=16, color=WHITE, name="Calibri")
    t.fill = PatternFill("solid", fgColor=INK)
    t.alignment = Alignment(horizontal="left", vertical="center", indent=1)
    ws.row_dimensions[1].height = 34

    ws.merge_cells(start_row=2, start_column=1, end_row=2, end_column=width_cols)
    s = ws.cell(row=2, column=1, value=subtitle)
    s.font = Font(size=9, color=GREY_TXT, italic=True)
    s.alignment = Alignment(horizontal="left", vertical="center", indent=1)
    ws.row_dimensions[2].height = 18


D, P, M, N, NA = "Done", "Partial", "Mock UI", "Not started", "N/A"

ROWS = [
 ("Foundation", "Clean Architecture skeleton (Domain/Application/Infrastructure/SharedKernel/Api)", D, NA, NA, "P0", "", "Phase 0. Dependency flow enforced; controllers dispatch MediatR only."),
 ("Foundation", "EF Core + PostgreSQL + migrations", D, NA, NA, "P0", "", "Npgsql, generic repositories, UnitOfWork."),
 ("Foundation", "ApiResponse / PagedResult envelope", D, D, NA, "P0", "", "ApiService unwraps the envelope on the client."),
 ("Foundation", "Centralized exception middleware (coded errors)", D, D, "Yes", "P0", "", "Errors carry codes, never user-facing text; ErrorMessageService translates."),
 ("Foundation", "Logging (Serilog: file + Seq, correlation ids, browser errors)", D, D, "Yes", "P1", "", "2026-12-21: console + rolling JSON file (30 days) + Seq when Diagnostics:SeqUrl is set; correlation id on every line and error body (shown as a reference); tenant/user context; slow requests, auth refusals, offline-sync rejections, browser errors (POST /api/client-logs); nothing secret or personal logged (tested). Left: Seq on a production host, alerts."),
 ("Foundation", "Validation pipeline (FluentValidation before every handler)", D, NA, NA, "P0", "", "ValidationBehavior runs each request's validator first; handlers keep only state-dependent rules."),
 ("Foundation", "Shared constants (no hard-coded values)", D, D, NA, "P1", "", "Field lengths shared by EF + validators, decimal precision, paging defaults, limits, UI timings and page sizes each defined once (Domain/Application/SharedKernel + frontend app-constants.ts)."),
 ("Foundation", "Search & ordering indexes + UUIDv7 keys", D, D, NA, "P1", "", "Migration SearchAndOrderingIndexes: pg_trgm/btree_gin trigram GIN indexes for product name/SKU/barcode search (via VariantSearch UNION shape), (TenantID, Name) and newest-first sales history indexes. Ids are time-ordered UUIDv7 on server and POS."),
 ("Foundation", "Domain behavior for sales and stock", D, NA, NA, "P1", "", "SalesOrder (lines/totals, payments, void rules) and InventoryStock (add/remove/adjust, each returning its audit row) own their invariants; DomainException carries an ErrorCodes value (400). Unit-tested. Public setters remain."),
 ("Foundation", "Centralized pagination (IPaginator + PagedQueryValidator)", D, D, NA, "P1", "", "Every list endpoint (9, incl. stores/categories/stockable/media lookups); bad page/pageSize is a coded 400 (max 200). Frontend pickers read all pages via ApiService.getAll()."),
 ("Foundation", "Angular standalone shell, routing, lazy loading", NA, D, "Yes", "P0", "", "All authenticated routes are children of ShellComponent."),

 ("Auth & Multi-Tenancy", "Tenant registration (Tenant + admin User + Store, one transaction)", D, D, "Yes", "P0", "", "RegisterTenantCommand; ACID. Currency picker at registration (default EGP); fixed afterwards."),
 ("Auth & Multi-Tenancy", "Login + JWT", D, D, "Yes", "P0", "", ""),
 ("Auth & Multi-Tenancy", "/me endpoint + route guard", D, D, "Yes", "P0", "", ""),
 ("Auth & Multi-Tenancy", "EF global query filters + TenantID interceptor", D, NA, NA, "P0", "", "Filters applied by looping over every ITenantScoped entity (none can be forgotten). Interceptor stamps TenantID and fails closed: no tenant-less insert, no cross-tenant insert, no tenant change."),
 ("Auth & Multi-Tenancy", "Composite tenant FKs (DB-level isolation)", D, NA, NA, "P0", "", "17 composite FKs. Verified by cross-tenant insert rejection (23503)."),
 ("Platform Admin", "Admin API + admin app, sign-in with two-step codes (PR A1)", D, D, "Yes", "P1", "", "2027-01-02, merged (#96): PMS.Admin.Api (own port and JWT key) + projects/admin; admins from the CLI only; password + TOTP (set up at the first sign-in, lockout, no code reuse), change password, audit log, en + ar, DB logins script."),
 ("Platform Admin", "Shops and their users: activate / suspend (PR A2)", D, D, "Yes", "P1", "", "2027-01-02, merged (#97): shops list (search by name or any user's email, state, server-side sort/paging and figures), detail (overview, users, timeline from the audit log, notes), suspend/resume with a reason, turn users off/on (last Admin kept), email a password link, find a user by email; a suspended shop can't sign in and its users are signed out with 'contact PMS support'. Table PlatformTenantNotes, Tenants.SuspendedAt/SuspendReasonCode. en + ar; Playwright runs on CI. Support phone/WhatsApp on that message comes with A3."),
 ("Platform Admin", "Plans and subscriptions: monthly / yearly (PR A3)", D, D, "Yes", "P1", "", "2027-01-02, merged (#98): Plans / TenantSubscriptions / PlatformSettings; new shops start a 14-day trial, existing shops on the internal plan with no end; state worked out per request (trial, active, 7 grace days, expired); expired = 403 SUBSCRIPTION.EXPIRED on everything but the renewal page; warning bar, renewal and support page, Settings > Subscription, support details on the suspended sign-in; no new offline sales past grace. Admin: subscription tab (change plan/cycle, set end date, new trial), subscription filter and column, Plans and Settings screens. en + ar; Playwright on CI. No usage limits. Web edition only; paying came with A4."),
 ("Platform Admin", "Payments by InstaPay / Vodafone Cash, recorded by hand (PR A4)", D, D, "Yes", "P1", "", "2027-01-02, merged (#99): table SubscriptionPayments; the owner reports a transfer (method, cycle, amount, reference, number sent from) from the renewal page or Settings > Subscription; one waiting per shop, a reference once across every shop until rejected, a second press saves nothing new; admin Payments screen (waiting first, figures from the server) and a shop Payments tab: confirm (the period moves on by the cycle, from the old end or now), reject with a reason the owner sees, record a payment confirmed at once; every decision in the timeline. en + ar; Playwright on CI."),
 ("Platform Admin", "Shop statistics and emails (PR A5)", D, D, "Yes", "P2", "", "2027-01-02, merged (#100): admin home = statistics (shops per subscription state opening the filtered list, new shops vs the 30 days before, ending within 7 days, waiting payments, confirmed payments and monthly recurring revenue per currency, active users, the shops' own sales), new shops per day (30/90/365, Cairo days), busiest shops paged on the server; a shop's Overview: its sales per day in its zone vs the days before. Emails in the owner's language: trial ending (3 days), period ending (7 days), ended, payment confirmed / rejected; admins told of a reported payment; each once (table PlatformNotices), sent by the admin API every 10 minutes. en + ar; Playwright on CI."),
 ("Platform Admin", "Public landing page: plans and features (en + ar)", D, D, "Yes", "P2", "", "2027-01-02, merged (#101): / for a signed-out visitor (web): what PMS does in four groups, the plan's monthly / yearly price from GET api/public/plans (anonymous, own rate limit, saving from the server), trial days, InstaPay / Vodafone Cash, questions, support; the cycle goes with the sign-up (/register?cycle=) and is kept on the trial. Signed-in users and the desktop still open their own screen. en + ar, phone; Playwright on CI. superdesign couldn't sign in from the cloud; built with frontend-design."),
 ("Auth & Multi-Tenancy", "Refresh tokens", N, N, "", "P1", "", "Cross-cutting gap."),
 ("Auth & Multi-Tenancy", "Password reset / forgot password", D, D, "Yes", "P1", "", "2026-12-19: 'Forgot password?' on the login page emails a link (user's language, en/ar) that works once for 30 minutes; only a SHA-256 of the token is stored, a newer link replaces older ones, at most 3 emails an hour per user, same answer whether or not the account exists. Resetting ends every older session. Email goes through any SMTP service (MailKit; Brevo suggested) set in user-secrets / env vars; without SMTP it is written to App_Data/mail. Needs the owner's SMTP account to send real mail."),
 ("Auth & Multi-Tenancy", "Sign-in rate limiting", D, "N/A", "Yes", "P1", "", "2026-12-19: login, registration, forgot and reset password allow 10 requests a minute per client address (RateLimiting settings); past it 429 COMMON.TOO_MANY_REQUESTS with Retry-After. Behind a reverse proxy, forwarded headers must be on or every client shares one window."),

 ("Product Catalog", "Products CRUD", D, D, "Yes", "P0", "", "Paged list, search/category/status filters, FluentValidation. Two products with one SKU or barcode at once: the second gets PRODUCT.SKU_TAKEN / BARCODE_TAKEN, not 500 (B13); every paged list refuses a page past Paging.MaxPage with a coded 400 (B16, 2026-12-22). Above 12 categories the Products page filters with a list, not a button each (B12, 2026-12-23)."),
 ("Product Catalog", "Categories CRUD", D, D, "Yes", "P0", "", " One category added twice at once: made once, both get it (B13, 2026-12-22). Names unique ignoring case in the database too (B09, 2026-12-23)."),
 ("Product Catalog", "Category-scoped attributes", D, D, "Yes", "P0", "", "Each category defines its own attribute types - the module's key design idea."),
 ("Product Catalog", "Create a category with its attributes in one step", D, D, "Yes", "P2", "", "PR #32 (merged 2026-12-18): POST /api/category takes attributes [{ label, key? }] (max 10, keys any script, CATEGORY.DUPLICATE_ATTRIBUTE); an existing name gets only the missing ones. Used by the purchase New item dialog, where a new category takes attributes and their values print on labels."),
 ("Product Catalog", "Variant matrix (per-variant SKU/barcode/pricing + generator)", D, D, "Yes", "P1", "", "ProductVariantSynchronizer owns all matrix rules. Deactivate-on-omit."),
 ("Product Catalog", "Product media upload (local disk)", D, D, "Yes", "P1", "", "Behind IFileStorageService; blob storage = new impl, no caller changes. Served only to the owning tenant (authenticated /uploads endpoint, token-fetched blob URLs) since 2026-12-16."),
 ("Product Catalog", "Barcode field + per-tenant uniqueness", D, D, "Yes", "P1", "", ""),
 ("Product Catalog", "Products list shows one row per variant", D, D, "Yes", "P1", "", "Replaced an aggregated view that misreported price and attributes."),
 ("Product Catalog", "Products list paged by the server, stock status per branch", D, D, "Yes", "P1", "", "2026-12-18 numbers audit: the page loaded only the first 200 variants and searched / filtered them in the browser; now 50 a page from the API with search, category and status over every row. Stock status uses the inventory page's rule (each branch against its reorder point, never-stocked = out there) instead of 'total under 10'; branch picker with ?store=; 'low or out in N of M branches' note."),
 ("Product Catalog", "Cost + margin on the products page, below-cost warnings", D, D, "Yes", "P1", "", "PR #44 (merged 2026-12-19): cost, margin % and a below-cost badge, filter and server count on Products (cost viewers only; the list no longer sends cost without catalog.cost.view); warnings in the product form, at the POS for owner/manager (never the cashier, warn only), on PO lines and the New item dialog."),
 ("Product Catalog", "Multi-store initial stock on product create", N, N, "", "P2", "", "Known gap."),
 ("Product Catalog", "Attach images during create (before first save)", N, N, "", "P3", "", "Needs a product id first; today images attach after save."),
 ("Product Catalog", "Internal barcode generator (EAN-13, prefix 200)", D, D, "Yes", "P2", "", "Built 2026-12-18 (purchase plan phase 2): POST /api/product/barcodes/internal issues the tenant's next free 200… EAN-13 from Tenants.LastInternalBarcodeNumber (atomic UPDATE … RETURNING), skipping codes already used. Generate barcode button on the product form and the New item dialog; typing or scanning a barcode still works. QR codes not generated."),
 ("Product Catalog", "Print shelf labels from the Products screen + price-changed-since filter", D, D, "Yes", "P2", "", "2026-12-24: at most 1,000 items per print, counted on the server first; more shows an error. Built 2026-12-21: ProductVariants.PriceChangedAt + PreviousSellingPrice stamped on save whenever the selling price changes (product edit, supplier invoice); GET /api/product?priceChangedSince= on the server. Print labels button always on Products: every item the filters match (all pages), one label per unit on hand at the branch picked, old price shown; shared label dialog (also PO detail). Price changes before 2026-12-21 aren't recorded. Tests: PriceChangeTests, e2e product-labels.spec.ts (ar + en). Regression B06 (2026-12-22): reads the items through GET /api/product/bulk (cursor pages, one at a time) and asks before preparing more than 2,000 items."),
 ("Product Catalog", "Seasonal / trend tagging", N, N, "", "P3", "", ""),

 ("Inventory", "Stock list, KPIs and filters", D, D, "Yes", "P0", "", "Status filter (in-stock/low/out) now applied server-side; it was accepted but ignored before. Optional storeId filter (unknown or other tenant's store → 404). Reserved/Available columns hidden in the UI until reservations exist."),
 ("Inventory", "Inventory overview: branch picker + figures from the DB", D, D, "Yes", "P0", "", "2026-12-24: the table loads before the figures; long category lists scroll in their card; values in the billions show whole; cards on a phone; columns sort on the server, first/last page; search, filters, sort and page kept in the address, Try again on a failed load. 2026-12-18: GET /api/inventory/overview aggregates all stock in the DB (items, units, low/out, value at cost/retail, no sales in 30 days, by category/branch; the running-out-in-7-days list was removed 2026-12-18 on request); table paged on the server (50/page) instead of 200 rows filtered on the client. Cost fields return null when RBAC hides costs (switch in one place). Items never stocked at a branch count there as out of stock (0) in the list, figures and dashboard alerts; they used to be missing. Regression B04 (2026-12-23): figures and the list count come from stock rows plus a count of never-stocked positions, no item x branch pairs; second-half pages read from the end. 120,000 items x 6 branches: overview 3.4 s -> 1 s, first/last page 0.8 -> 0.2 s; middle pages ~1.5 s."),
 ("Inventory", "Stock adjust + immutable audit log", D, D, "Yes", "P0", "", "Add item: server search of the items not stocked at the branch (one page of 20) instead of a list of every item (regression B14, 2026-12-22)."),
 ("Inventory", "Stock transfers between stores", D, D, "Yes", "P1", "", "Atomic: source decrement + dest increment + audit in one SaveChanges."),
 ("Inventory", "Transfer history view", D, D, "Yes", "P1", "", "Paged, store filter, expandable line items."),
 ("Inventory", "Reorder point editing", D, D, "Yes", "P1", "", "Drives the Low Stock badge."),
 ("Inventory", "Optimistic concurrency on InventoryStock (xmin)", D, NA, NA, "P1", "", ""),
 ("Inventory", "Low-stock alerts / reorder recommendations", N, N, "", "P2", "", "Threshold exists; nothing notifies or auto-suggests."),
 ("Inventory", "Bulk import / export (CSV, Excel)", N, N, "", "P2", "", ""),
 ("Inventory", "Unit conversion (cases/packs to pieces)", N, N, "", "P3", "", ""),
 ("Inventory", "Reserved quantity (stock committed to a sale)", N, NA, "", "P2", "", "Sales now decrement stock directly at checkout; Reserved (held/parked carts) is still always 0; the column is hidden in the inventory UI."),

 ("POS & Checkout", "Barcode / SKU scan to cart", D, D, "Yes", "P0", "", "GET /api/pos/items/scan (exact barcode, case-insensitive SKU) + paged item grid with per-store stock; any-language search. The grid lists only items in stock at the selling store (server-side, before paging; 2026-12-19); a sold-out scan says it is out of stock; the offline copy keeps every item. QR = hardware scanner in wedge mode (no camera scan). Scan bar clears on Enter so back-to-back scans never merge."),
 ("POS & Checkout", "Cart management (quantities, line edits)", NA, D, "Yes", "P0", "", "NgRx SignalStore (CartStore); quantity capped at store stock. Sale column always visible; drawer + sticky sale bar below 1100px."),
 ("POS & Checkout", "Payment capture (cash / card / wallet)", D, D, "Yes", "P0", "", "Fixed method codes (no PaymentMethods table, by decision); cash change."),
 ("POS & Checkout", "Split tender (e.g. part cash, part card)", NA, NA, "", "P3", "", "Removed 2026-12-19 on request: one money tender per sale (points still go first); an amount below the total is a partial payment."),
 ("POS & Checkout", "Partial payment for a registered customer (balance due)", D, D, "Yes", "P1", "", "PayLater at checkout and offline sync; customer required; Sales filters partially paid and collects the rest (sales.collect: owner, manager, cashier at own branch); returns come off the debt first; report shows what customers owe."),
 ("POS & Checkout", "Sale completion + Sale ID + stock decrement", D, D, "Yes", "P0", "", "One explicit transaction: order + payments + stock + Sale audit rows. Idempotent client order id; 409 on concurrent last-unit sales, UI retries once. Verified on PostgreSQL. Tills selling the same item now queue at the branch (receipt number first, regression B05); the same sale sent twice at once sells once (B08); the retry waits 150-600 ms (2026-12-22)."),
 ("POS & Checkout", "Sequential per-store receipt numbers", D, D, "Yes", "P0", "", "SalesOrders.ReceiptNumber from Stores.LastReceiptNumber via atomic UPDATE ... RETURNING in the sale transaction; unique per store; existing sales backfilled. History search: #42 = receipt only."),
 ("POS & Checkout", "Default tax rate (one per tenant, tax-exclusive)", D, D, "Yes", "P0", "", "GET/PUT /api/tax-rate/default; Settings > Taxes. Lines snapshot the rate."),
 ("POS & Checkout", "Sales history (search, filters, sale detail)", D, D, "Yes", "P1", "", "GET /api/pos/orders (paged; store/status/date filters; number, product or SKU search in any language). /sales screen."),
 ("POS & Checkout", "Void a completed sale", D, D, "Yes", "P1", "", "One transaction: restock + Void audit rows, order kept as Voided with who/when/reason. Completed only, within 24h (kept on purpose when branch time zones came, 2026-12-20). Needs sales.void (Admin, Manager) since 2026-12-18."),
 ("POS & Checkout", "Printed receipt (English-only)", D, D, "Yes", "P1", "", "Print from the POS success screen or reprint from sales history; 80 mm iframe print, independent of theme/RTL. English by product decision."),
 ("POS & Checkout", "Email / SMS receipts", N, N, "", "P2", "", "Needs server-side message templates and a provider."),
 ("POS & Checkout", "Hold / park a sale", N, N, "", "P2", "", "Would set InventoryStock.Reserved."),
 ("POS & Checkout", "Payment gateway integration", N, N, "", "P1", "POS & Checkout", "PaymentGatewayAdapter is a placeholder."),

 ("Pricing & Promotions", "Custom promotions (seasonal, bundles)", D, D, "Yes", "P2", "", "/api/promotions + /pricing screen: percentage, fixed and buy-X-get-Y, scoped to all / products / categories, date window, on/off switch, usage and discount totals. Applied at the POS online and offline."),
 ("Pricing & Promotions", "Automatic discount rules", D, D, "Yes", "P2", "", "One shared pricing engine (C# + TypeScript mirror, 16 shared test vectors): best promotion per line, discounts before tax, order discount allocated by largest remainder. Server re-prices every online checkout."),
 ("Pricing & Promotions", "Manual line / sale discounts at the POS", D, D, "Yes", "P1", "", "Percent or amount, optional reason; a manual line discount replaces promotions. Shown on receipt, sales history, returns (proportional refund) and reports (Discounts figure). No permission check until RBAC."),
 ("Pricing & Promotions", "Coupon codes & membership discounts", N, N, "", "P2", "", "Deferred by decision (2026-12-16). The mock UI was removed with the pricing screen rewrite."),
 ("Pricing & Promotions", "Price book management", N, N, "", "P3", "", ""),

 ("Returns & Refunds", "Return against an original sale", D, D, "Yes", "P1", "", "POST /api/returns (one transaction, idempotent client id, xmin on the sale). Wizard from /returns (store + receipt number) or a sale in /sales. 30-day window; voided/fully returned sales refused. A cashier's New return starts at their own branch (regression B07, 2026-12-22)."),
 ("Returns & Refunds", "Partial returns (several returns per sale)", D, D, "Yes", "P1", "", "Up to the quantity sold per line; sale goes PartiallyReturned -> Returned; a sale with a return can't be voided."),
 ("Returns & Refunds", "Server-side refund calculation", D, D, "Yes", "P1", "", "Units refund what was paid (tax incl.); the last units take the rest of the line, so refunds never drift. One refund method per return (cash/card/wallet), recorded only - no gateway reversal."),
 ("Returns & Refunds", "Restock on return + audit entry", D, NA, NA, "P1", "", "Per-line restock flag (damaged/poor default to no). Restocks into the store the items come back to (opens a stock row if needed). Return audit rows, ReferenceType SalesReturn. No manager approval by design."),
 ("Returns & Refunds", "Returns list, KPIs, search and detail", D, D, "Yes", "P1", "", "GET /api/returns (paged; store/date filters; R-12 / #42 / product / SKU search in any language) + /api/returns/totals. Replaces the mock screen."),
 ("Returns & Refunds", "Printed return slip (English-only)", NA, D, "Yes", "P2", "", "Shares the 80 mm iframe print helper with the sale receipt."),
 ("Returns & Refunds", "Loyalty points reversal on return", D, D, "Yes", "P3", "", "Built 2026-12-16 with CRM: each return takes back its share of the sale's points in the same transaction (cumulative, proportional to what is left); void takes back all. Shown on the return detail and slip."),
 ("Returns & Refunds", "Exchanges / no-receipt / offline returns", N, N, "", "P3", "", "Out of scope for the first returns release."),

 ("CRM & Loyalty", "Customer profiles & purchase history", D, D, "Yes", "P2", "", "Built 2026-12-16: /customers (search by name / email / phone digits in any script, tier + status filters, KPIs, add/edit, deactivate) and /customers/:id (stats, contact, purchase history, points ledger). One Name field; phone or email required, both unique per tenant. Same customer twice at once saved once; one phone or email at once: CUSTOMER.PHONE_TAKEN / EMAIL_TAKEN, not 500 (B08, B13, 2026-12-22)."),
 ("CRM & Loyalty", "Customer on a POS sale (search / quick-add, offline)", D, D, "Yes", "P2", "", "Cart customer bar + picker; quick-add with a client id. Offline: recent customers kept on the till, quick-add off; an unknown customer is dropped at sync, the sale is kept (customerWarning). Receipt prints customer, points earned and balance."),
 ("CRM & Loyalty", "Loyalty points (earn, void / return reversal, manual adjustments)", D, D, "Yes", "P3", "", "Ledger is the source of truth; balances updated atomically (8 concurrent sales tested). Earned on the total paid incl. tax, 1 per AmountPerPoint, rounded down. Balance may go negative. Adjustments need a reason and don't count toward tiers."),
 ("CRM & Loyalty", "Tiers + Settings > Loyalty", D, D, "Yes", "P3", "", "Bronze / Silver / Gold / Platinum computed from lifetime points against tenant thresholds (not stored). Settings > Loyalty: on/off (off by default), amount per point (e.g. 100 = 1 point), thresholds. Switched off: the customer still goes on a sale, but the POS picker, customer bar, success screen and receipt show no points or tier (online and offline); balances and the ledger are kept."),
 ("CRM & Loyalty", "Redeem points as payment", D, D, "Yes", "P3", "", "Built 2026-12-16 (branch feature/points-redemption): a Points tender at the tenant's point value (Settings > Loyalty), online only, for the sale's customer; spent atomically; earns only on money; given back by voids and proportionally by returns."),
 ("CRM & Loyalty", "Segmented / targeted promotions", N, N, "", "P3", "Pricing & Promotions", ""),

 ("Purchasing & Suppliers", "Purchase order creation & tracking", D, D, "Yes", "P2", "", "Draft -> Ordered -> PartiallyReceived -> Received, plus Closed (short, reason required) and Cancelled. PO-12 numbers per tenant. List with status tiles, search, supplier/store filters; editor with item picker (cost pre-filled); detail page."),
 ("Purchasing & Suppliers", "Supplier management", D, D, "Yes", "P2", "", "CRUD + activate/deactivate (no hard delete); names unique per tenant ignoring case; order count + received value computed in SQL. Mock rating/category columns dropped. Two suppliers with one name at once: the second gets SUPPLIER.NAME_TAKEN, not 500 (B13, 2026-12-22)."),
 ("Purchasing & Suppliers", "Receive goods against a PO", D, D, "Yes", "P2", "", "One transaction: receipt, PO quantities/status, stock at the PO's store, Receipt audit rows, CostPrice = weighted average of stock on hand (all stores) and units received (since 2026-12-18; last received cost before). Partial receipts; over-receipt refused; note required when a cost differs; idempotent; concurrent receipts -> 409. The same receipt sent twice at once is saved once; the branch is locked before stock (B05, B08, 2026-12-22)."),
 ("Purchasing & Suppliers", "Partial payments on a purchase order", D, D, "Yes", "P2", "", "Amount + date + note; pay the remaining in one click; remove a mistaken payment (kept in history). Owed = order total while receiving, received value once Received/Closed. Never more than what's left; 409 on a concurrent payment; idempotent."),
 ("Purchasing & Suppliers", "Amount owed per supplier", D, D, "Yes", "P2", "", "Owed column + 'Owed only' filter on suppliers, linking to that supplier's unpaid POs; payment status column + filter on the PO list. Overpaid (cheaper goods / closed short after paying) shows as credit."),
 ("Purchasing & Suppliers", "Supplier statement, payment methods, payments on account", N, N, "", "P3", "", "Left out on purpose: payments track numbers only."),
 ("Purchasing & Suppliers", "Purchase invoice: goods received without a PO", D, D, "Yes", "P2", "", "Built 2026-12-17 (branch feature/purchase-invoice): /purchases/invoice records the supplier's invoice and receives it in one step (stock, Receipt audit, weighted-average cost, owed to the supplier). Supplier invoice number is optional and unique per supplier; idempotent. Whole quantities, no purchase tax."),
 ("Purchasing & Suppliers", "Scan to add items on a purchase + create an unknown item from the scan", D, D, "Yes", "P2", "", "Built 2026-12-17: barcode or SKU + Enter on the invoice and PO editor (one more unit on a repeat scan). An unknown code opens New item (name, category or a new one, price, cost, code as barcode/SKU), which is created and goes onto the purchase."),
 ("Purchasing & Suppliers", "New selling price when an invoice changes the cost", D, D, "Yes", "P2", "", "Built 2026-12-18 (phase 2): a line whose cost differs offers keep / suggested (price × new cost ÷ old cost, to the cent) / another price; RecordPurchaseInvoiceRequest.PriceUpdates applies them with the invoice in one transaction, coded 400s for a price not on the invoice, twice or ≤ 0."),
 ("Purchasing & Suppliers", "Shelf labels after receiving (roll 50×25 mm or A4 3×8)", NA, D, "Yes", "P2", "", "Built 2026-12-18 (phase 2): Print labels on a received order, a label per unit by default; name, options, selling price, barcode drawn in the browser (EAN-13/UPC-A, else Code 128 of the SKU) with no library or network; window.print() via an iframe; size kept per device. Follow-ups on branch fix/barcode-labels-attributes (not merged): Arabic not cut, digits centred under the bars, price on its own line, long SKUs wrap, ASCII print-job name labels-PO-…; checked by e2e label-layout.spec.ts."),
 ("Purchasing & Suppliers", "Import a supplier invoice from Excel/CSV (review screen, supplier item codes)", D, D, "Yes", "P2", "", "Built 2026-12-18 (phase 3, PR #33, merged): 'Import from file' on /purchases/invoice; .xlsx/.csv read in the browser (fflate + DOMParser; CSV UTF-8 or Windows-1256), 2 MB / 1,000 rows. Columns guessed from en/ar headers, review every row (matched by supplier code > barcode > SKU; find, new item or skip; an item at two costs -> pick a cost or the weighted average), lines merged into the editor (500-line cap kept). Supplier item codes learned on save. Excel template download. No screen to manage codes yet."),
 ("Purchasing & Suppliers", "Weighted-average cost on receiving (returns & voids at sold cost)", D, D, "Yes", "P1", "", "Built 2026-12-18 (branch claude/project-thread-0e16ie): a delivery moves CostPrice to the weighted average of stock on hand in all stores and the units received; the primary variant's cost becomes the product's default cost (BaseCost). Restocked returns and voids come back at their sold cost; adjustments/transfers don't move it. Each sale keeps its own UnitCost, so past profit never changes. Shared InventoryCostAveraging; unit + integration + e2e (ar/en)."),
 ("Purchasing & Suppliers", "New item dialog: scrolls with attribute rows; SKU built from name + attribute values", NA, D, "Yes", "P2", "", "2026-12-24: with nothing scanned and no attributes the SKU comes from the name. Fixed 2026-12-18: the dialog body scrolls (desktop and phone) so prices and Save stay reachable; SKU = name words + attribute values in order, a hyphen between every word in any script (2026-12-19: Arabic words no longer glued together), else the scanned code; a typed SKU is kept. Same SKU rule on the product form (shared/utils/sku.ts). e2e new-item-sku-cost.spec.ts."),
 ("Purchasing & Suppliers", "Manage supplier item codes (list, edit, delete)", N, N, "", "P3", "", "Codes are learned from imports only; a screen to manage them was left out on purpose (2026-12-18)."),
 ("Purchasing & Suppliers", "Import an ETA e-invoice (JSON)", N, N, "", "P3", "", "Phase 4 of the purchase-invoice plan."),
 ("Purchasing & Suppliers", "Read a paper invoice with OCR", N, N, "", "P3", "", "Phase 5, deferred. A paid OCR service needs the owner's approval first."),
 ("Purchasing & Suppliers", "Printed / emailed purchase order", N, N, "", "P3", "", ""),
 ("Purchasing & Suppliers", "Vendor catalog sync", N, N, "", "P3", "", ""),
 ("Purchasing & Suppliers", "Supplier performance metrics", N, N, "", "P3", "", ""),

 ("Reports & Analytics", "Real-time sales dashboard", D, D, "Yes", "P2", "", "Built 2026-11-21: net sales, sales, average sale and refunds vs the previous period; daily trend (the branch's time zone, or the main zone for all branches, since 2026-12-20); low stock; recent sales; payment mix; top products. Today / 7 / 30 days, one store or all. Low stock follows the store picker (2026-12-16). Since 2026-12-18 the % changes, payment shares and the trend total come from the API, not the browser. Regression B11 (2026-12-23): the low/out lists 0.6 s -> 0.16 s on 120,000 items."),
 ("Reports & Analytics", "Sales report (net sales, tax, payment methods, categories, stores)", D, D, "Yes", "P2", "", "Voids excluded; returns come off on their own date and store, tax excluded; payment methods show received / refunded / net (tax included). Periods: today, 7 / 30 days, this month, custom (max 367 days). Regression B10 (2026-12-23): a year's trend 7.8 s -> 0.4 s (returns were summed once per day), categories 3.2 s -> 0.8 s, branches paged in memory. 2026-12-25: categories no longer hang on a shop just loaded with sales (over 45 s -> 2.4 s; the category is looked up outside the sales query)."),
 ("Reports & Analytics", "Product performance tracking", D, D, "Yes", "P2", "", "Units, net sales, cost, gross profit and margin per item, returns netted; sort by net sales / units / profit / margin; paged."),
 ("Reports & Analytics", "Inventory reports (valuation, slow movers)", D, D, "Yes", "P2", "", "Stock on hand at cost and selling price (one store or all); slow movers = in stock, not sold in 30/60/90/180 days. Aging by receipt date not built. Regression B02 (2026-12-22): slow movers use NOT EXISTS (180 days timed out with NOT IN); stock valued per item after adding units (no per-row subqueries). Amounts in the billions fit their cards (B15, 2026-12-23)."),
 ("Reports & Analytics", "Cost of goods snapshot on each sale line", D, "N/A", "", "P2", "", "SalesOrderLines.UnitCost copied at checkout / offline sync; lines sold before 2026-11-21 back-filled from the then cost price and flagged as estimates (shown in the UI)."),
 ("Reports & Analytics", "P&L / net profit (Profit tab)", D, D, "Yes", "P2", "", "Built 2026-11-21: net sales - cost of goods = gross profit - expenses (by category) = net profit, vs previous period; store view counts only that store's expenses; Excel/PDF export."),
 ("Reports & Analytics", "Supplier reports (received / paid / owed, owed by age, delivery time, cost changes)", D, D, "Yes", "P2", "", "Built 2026-11-21: Suppliers tab + export. Owed is as of today (same rule as purchasing); age from first delivery, undelivered apart; cost change vs the previous delivery of the item (any supplier). Regression B10 (2026-12-23): cost changes read each delivery's previous cost once (EF repeated it six times per line)."),
 ("Reports & Analytics", "Cashier / staff report", D, D, "Yes", "P2", "", "2026-12-19: Cashiers tab + GET report/cashiers (+ /totals). Per user: sales, discounts (manual too), returns taken, net sales, money by tender, balances collected, cash refunded, expected cash, still owed, voids, offline sales to review; server totals over every cashier. New Payments.ReceivedByUserId (old rows = the sale's cashier). A cashier sees only their own figures. Excel/PDF export. Shifts (drawer open/close) not built."),
 ("Expenses", "One-off expenses (record, edit, delete, filter)", D, D, "Yes", "P2", "", "Built 2026-11-21: date, amount, text category (any language, suggestions), store or business-wide, note; period / store / search filters with totals."),
 ("Expenses", "Recurring expenses (weekly / monthly / quarterly / yearly)", D, D, "Yes", "P2", "", "Built 2026-11-21: each due date becomes an expense once, created when expenses or profit are read (no background job); pause skips; edits apply forward; delete keeps history."),
 ("Expenses", "Input VAT on expenses, expense categories table, attachments", N, N, "", "P3", "", "Left out to keep the module simple."),
 ("Reports & Analytics", "Export reports (PDF / Excel)", "N/A", D, "Yes", "P3", "", "2026-12-24: the stock export reads each list in one request (120,000 items: seconds, not minutes). Built 2026-11-21 in the browser, in the user's language: Excel via write-excel-file (replaced ExcelJS 2026-12-16; lazy chunk, RTL sheets for Arabic, real number/date cells) and PDF via the browser print dialog. Every row of the visible tab with its filters. Regression B03 (2026-12-22): the Stock tab reads valuation and slow movers through bulk cursor endpoints (no COUNT/OFFSET per page); other exports fetch at most 2 pages at once."),

 ("Multi-Store & RBAC", "Store management (list / create / edit / deactivate)", D, D, "Yes", "P1", "", "No hard delete by design - deactivate instead. 2026-12-21: summary cards counted by the server (GET /api/store/totals); a warehouse never sells at the till (STORE.WAREHOUSE_CANNOT_SELL, offline flag warehouse-sale). Names unique ignoring case in the database too; a branch that shared an older one's name gets \" (2)\" (B09, 2026-12-23)."),
 ("Multi-Store & RBAC", "Roles seeded at registration", P, M, "Yes", "P1", "", "2026-12-18 (RBAC phase 1): three fixed system roles (Admin / Manager / Cashier) with a stable Code, created with their default permissions at registration; the migration backfills tenants that already existed. No role screen (roles are fixed by decision)."),
 ("Multi-Store & RBAC", "User management CRUD / invite", D, D, "Yes", "P1", "", "2026-12-18 (RBAC phase 2): /users on the real API - add with a temporary password, edit, disable/enable, reset password; a manager manages cashiers only; the last active Admin is kept; emails unique across organizations. The dialog shows what the chosen role may do. No email invites (no email sending yet). 2026-12-21: email unique across every business in the database (UniqueUserEmail migration), races give USER/AUTH.EMAIL_TAKEN."),
 ("Multi-Store & RBAC", "Temporary passwords and changing your own password", D, D, "Yes", "P1", "", "2026-12-18: a new or reset user must choose their own password before anything else (403 AUTH.PASSWORD_CHANGE_REQUIRED everywhere but /me, preferences and the change); /change-password page, also in the sidebar. A password change or reset ends the user's other sessions (SessionVersion in the token, 401 AUTH.SESSION_CHANGED). A disabled user is told so at sign-in and their open session ends with the reason on the login page."),
 ("Multi-Store & RBAC", "Granular permissions (Permissions / RolePermissions)", D, D, "Yes", "P1", "", "2026-12-18 (RBAC phase 1): 23 permission keys, RolePermissions table, every command/query declares who may send it and the MediatR pipeline refuses the rest with 403 AUTH.FORBIDDEN before validation (architecture test fails a request with no declaration). Permissions are read on every request, so disabling a user or changing their role works at once. /me and login return the list. User management followed in phase 2; in phase 3 the sidebar, start page, route guard and buttons follow the role (a cashier starts at the POS and sees no void, stock changes or cost reports). Phase 4 (2026-12-19): no cost figures without catalog.cost.view, manual discount limit (Settings -> Discounts, default 10%, 400 DISCOUNT.ABOVE_LIMIT), a cashier sells at their own branch only (403 AUTH.STORE_NOT_ALLOWED) and sees their own sales, offline sales re-checked on sync and flagged for a manager's review. Optional later: manager PIN (phase 5), role editor (phase 6)."),
 ("Multi-Store & RBAC", "Settings (tenant / store configuration)", D, D, "Yes", "P2", "", "Taxes, Discounts, Loyalty and General (business name + phone, read-only currency, main time zone; 2026-12-20) are real; Security links to Users and change password; Integrations removed. Payment methods (2026-12-21): card / wallet switches enforced by the API (PAYMENT.METHOD_DISABLED), offline sales flagged. Receipts (2026-12-21): header line, closing message, address / phone / points switches with a live preview, on receipts and return slips (kept offline). Every section is real."),
 ("Multi-Store & RBAC", "Time zones (business main zone + each branch)", D, D, "Yes", "P2", "", "Built 2026-12-20: Tenants.TimeZone (Settings > General, settings.manage; a sign-up takes the browser's zone) and Stores.TimeZone (branch form, starts in the main zone); existing rows Africa/Cairo. The server decides calendar days with them: report days, supplier aging, today for recurring expenses and supplier payment dates. The UI builds report periods and shows dates in them (receipts and sales in the branch's), never in the computer's zone. Void stays 24h, returns 30 days."),

 ("Localization (EN/AR)", "Coded API error contract (ErrorCodes)", D, NA, "Yes", "P0", "", "API returns codes + params, never user-facing text."),
 ("Localization (EN/AR)", "Transloco EN/AR translations, every screen", NA, D, "Yes", "P0", "", "Mock screens are translated too - keep keys when wiring to the real API."),
 ("Localization (EN/AR)", "RTL layout (logical CSS properties)", NA, D, "Yes", "P0", "", ""),
 ("Localization (EN/AR)", "Mixed-script data alignment (English names on Arabic pages and back)", NA, D, "Yes", "P1", "", "2026-12-19: global .data rule in styles.scss (own direction per string, aligned with the page), <bdi> inline, isolate() in translations; e2e bidi-alignment.spec.ts."),
 ("Localization (EN/AR)", "Per-user language (PreferredLanguage + preferences endpoint)", D, D, "Yes", "P0", "", "Language is per user, not per tenant."),
 ("Localization (EN/AR)", "Locale-aware date / number / money / percent", NA, D, "Yes", "P0", "", "LOCALE_PIPES; Arabic uses Western digits."),
 ("Localization (EN/AR)", "Any-language user data (Unicode-safe)", D, D, "Yes", "P0", "", "No a-z regexes; multilingual round-trip tests."),
 ("Localization (EN/AR)", "i18n key-parity check (npm run i18n:check)", NA, D, NA, "P1", "", "Fails if en/ar keys differ or an ErrorCode has no translation."),

 ("Offline Sync", "IndexedDB local sale queue + auto sync", NA, D, "Yes", "P2", "", "core/offline: sales saved to IndexedDB, synced oldest first in batches of 100 on reconnect / every 15 s / on demand; network failure mid-checkout falls back to the queue under the same id (server answers duplicate if it had it). Rejected sales kept with the translated reason + resend. 5 e2e tests; manually verified with the API stopped (2026-10-31)."),
 ("Offline Sync", "Offline catalog snapshot + stock estimate", NA, D, "Yes", "P2", "", "Items with stock per store, stores, categories and tax rate cached while online; offline search/scan run locally; stock = snapshot minus queued sales, its low/out status re-judged against the store's reorder point (2026-12-18). Shortfalls reported after sync. Regression B01 (2026-12-22): downloaded in bulk cursor pages of 5,000 (GET /api/pos/items/snapshot), one request at a time so scans never wait; whole once a day, otherwise updated in place with only what changed (changedSince) when the till opens, every hour and after a sync."),
 ("Offline Sync", "App loads with no connection (service worker)", N, N, "", "P2", "", "Not built: the open POS keeps working offline, but reloading or opening the app offline fails until the app shell and i18n files are cached by a service worker."),
 ("Offline Sync", "Batch reconciliation endpoint (/pos/sync)", D, NA, "Yes", "P2", "", "Records sales as charged (device price/tax/time), one transaction per sale oldest first, stock may go negative (reported as shortfall), idempotent by device id, per-sale coded rejections. 6 integration tests."),
 ("Offline Sync", "Offline receipt (provisional number until sync)", NA, D, "Yes", "P2", "", "Success screen + printed receipt show 'Offline ref' (last 8 hex of the device id) and *** OFFLINE SALE ***; the queue dialog shows the real #n once synced."),
 ("Desktop Offline", 'Desktop mode in the API (Hosting:Mode=Desktop, 127.0.0.1, serves Angular with a strict CSP, migrate on start, DPAPI secrets, 12-hour token)', D, NA, 'Yes', "P3", 'Test on a real Windows PC', '2026-12-22, PR #75 (merged): PMS.Api/Desktop + PMS.Infrastructure/Desktop; IEditionInfo is the only branch point; web edition unchanged (architecture test).'),
 ("Desktop Offline", 'Desktop frontend build (local fonts, offline = API unreachable)', NA, D, 'Yes', "P3", 'Test on a real Windows PC', 'PR #75: angular.json desktop configuration, IS_DESKTOP; Inter + IBM Plex Sans Arabic bundled for both editions (no Google Fonts).'),
 ("Desktop Offline", 'First-run setup from /register (one shop per PC) + recovery key', D, D, 'Yes', "P3", 'Test on a real Windows PC', 'PR #75: /setup, /setup/recovery-key (printable), /recover-password; second registration -> DESKTOP.SETUP_ALREADY_DONE; forgot-password by email refused on desktop.'),
 ("Desktop Offline", 'Portable PostgreSQL 17 (started and stopped by the API)', D, NA, '', "P3", 'Test on a real Windows PC', 'PR #75: initdb with a random password, 127.0.0.1 only, stale lock recovery; tested on Linux; the Windows package is fetched by scripts/desktop/fetch-postgres.ps1 (SHA-256 pinned).'),
 ("Desktop Offline", 'Electron shell + direct printing (receipt and label printers)', NA, P, 'Yes', "P3", 'Test on a real Windows PC', 'PR #75: src/Desktop (Electron 45, locked to 127.0.0.1, silent print bridge), Settings -> Printers; not yet tried on a real thermal printer.'),
 ("Desktop Offline", 'Backup / restore (encrypted .pmsbak, daily automatic, copy folder, restore on a new PC)', D, D, 'Yes', "P3", 'Test on a real Windows PC', 'PR #75: AES-256-GCM with a key from the recovery key, keep 14, restore into a side database then swap, backup before restore and before an update.'),
 ("Desktop Offline", 'License: 14-day trial + permanent machine-bound license', D, D, 'Yes', "P3", 'Test on a real Windows PC', 'PR #75: activation code (3 hardware parts, 2 must match), ECDSA-signed license from tools/PMS.LicenseTool (refuses any key but the PMS key); activation tells INVALID from WRONG_KEY and ignores a BOM, line breaks or UTF-16; after the trial sales stop (LICENSE.REQUIRED), reports and backups still work. Private key kept off the repo.'),
 ("Desktop Offline", 'NSIS installer', NA, P, '', "P3", 'Test on a real Windows PC', 'PR #75: electron-builder NSIS per machine, asks before deleting data on uninstall; built + smoke-tested in CI (Windows job); not yet tried on a clean Windows PC; no code signing (SmartScreen warning).'),
 ("Desktop Offline", 'Desktop tests', D, D, 'Yes', "P3", 'Test on a real Windows PC', 'PR #75: integration (setup, license, backup round trip, bundled PostgreSQL), unit (licensing), architecture (edition isolation); Playwright desktop specs (en + ar) and the Electron smoke test on the packaged app, both green in CI.'),
 ("Desktop Offline", 'Updates from a USB stick (new installer over the old one)', D, NA, '', "P3", 'Test on a real Windows PC', 'PR #75: backup before migrating, rollback on a failed migration, data from a newer version refused.'),
 ("Desktop Offline", 'Support: export logs as a zip', D, D, 'Yes', "P3", 'Test on a real Windows PC', "PR #75: Settings -> Support; no sending to a server (owner's choice)."),

 ("Platform & Ops", "NgRx state (cart / session / store context)", NA, P, NA, "P2", "", "@ngrx/signals: POS cart + store context done (CartStore). Session is still AuthService."),
 ("Platform & Ops", "Backend test suite (424: 242 unit + 182 integration, real PostgreSQL) + 8 architecture tests", D, NA, NA, "P1", "", "Runs on PostgreSQL (Testcontainers or PMS_TEST_POSTGRES), fresh DB per test class. Includes domain-rule unit tests (sales, stock, returns, purchase orders), purchasing (suppliers, PO life cycle, receiving, concurrent receipts, supplier payments), returns (refunds, restock, partial, concurrency), offline sync, receipt numbering, DB-integrity tests (tenant filters, fail-closed interceptor, cross-tenant FK), a concurrent-checkout race, multilingual round-trips, POS lookup, checkout, sales history, void, request-validation/paging rules, the inventory status filter, reports, expenses and supplier reports. tests/PMS.ArchitectureTests (NetArchTest) guards layer dependencies and vertical-slice naming."),
 ("Platform & Ops", "Playwright e2e (222 tests, EN+AR audit, full POS cycle + offline + returns + purchasing + invoices + barcodes & labels + reports + customers & loyalty)", NA, D, "Yes", "P1", "", "Every route/dialog in both languages + Arabic-data walkthrough; pos.spec.ts runs the whole POS cycle in English (catalog setup, EAN-13/QR/SKU scans, scanner bursts, all tenders incl. a partial payment, receipt/print, stock race with another till, store switch, history + void, mobile drawer, a return at another store); @heavy reports.spec.ts checks ~1,200 seeded sales against an independent oracle, plus report-export unit tests."),
 ("Platform & Ops", "Frontend unit tests (Karma)", NA, N, NA, "P2", "", "None written yet."),
 ("Platform & Ops", "UI/UX review pass (all screens, en + ar, desktop/tablet/phone)", NA, D, "Yes", "P2", "", "2026-12-16: phone navigation drawer, appDialog (Escape/focus/trap) on every modal, contrast (primary #7c3aed, success button), 44px touch targets, table scroll, RTL bdi fixes, dead controls disabled as coming soon, Enter to pay, typed quantity and N*code scan, undo clear sale, confirms for PO order and deactivate, unsaved-changes guard (incl. PO receive dialog). Login returns the tenant's own currency (no USD fallback). 2026-12-17: shared quantity stepper (− / + around every whole-number field, no browser spinners; e2e/stepper.spec.ts). One shared sales trend chart (axis, gridlines, labels that never overlap, tooltip, keyboard; e2e/charts.spec.ts). One shared table header style (band, cells aligned with their columns, one-line labels) and tables no longer push the page wider than a phone screen (e2e/tables.spec.ts). UI screenshots workflow (.github/workflows/ui-screens.yml) commits before/after shots to docs/ui-review/. 2026-12-24: accessibility pass (contrast, skip link, tab titles, reduced motion, focus in dialog steps, 44px buttons on touch; e2e/accessibility.spec.ts); buttons of unbuilt features hidden."),
("Platform & Ops", "CI workflow (build, tests, i18n, e2e)", D, D, NA, "P1", "", ".github/workflows/ci.yml: backend build + tests (Testcontainers Postgres), frontend i18n:check + build, Playwright e2e on a Postgres service, on every push/PR to master. All jobs green on GitHub since PR #8 (2026-12-15)."),
 ("Platform & Ops", "Quality gates (security scan, analyzers, coverage, Dependabot)", D, D, NA, "P1", "", "PR #9 (2026-12-15): gitleaks + Semgrep CE (PMS rules) + NuGet advisory check in a security job, analyzers + .editorconfig, line-coverage gate (COVERAGE_MIN 88, measured 90.2%), npm audit + format check (report-only), weekly grouped Dependabot PRs, /pms-review with three Claude Code subagents."),
 ("Platform & Ops", "CD (deployment pipeline)", N, N, NA, "P2", "", "No deploy target defined yet."),
 ("Platform & Ops", "Secrets management", P, NA, NA, "P0", "CD / hosting target", "Dev done 2026-12-16: DB password and JWT key out of appsettings - user-secrets locally, env vars in CI, fail-fast if missing. Production secret store comes with CD; rotate the old DB password (still in git history)."),
 ("Platform & Ops", "Backend module READMEs (endpoints, tables, rules)", D, NA, NA, "P3", "", "2026-12-21: one README per module in src/Backend/PMS.Application/Features/<Module>/ (12): endpoints with their permission, use cases, tables, business rules with error codes, calculations."),
 ("Platform & Ops", "User guide (every screen + 12 workflows, Arabic + English)", NA, D, "Yes", "P2", "", "2026-12-21: kept outside the repository by the owner's choice (Arabic and English, every screen with every field and button and how each figure is calculated, 12 workflows). Screenshots: e2e/user-guide.spec.ts, workflow User guide screenshots, uploaded as a download only."),
 ("Platform & Ops", "Blob / cloud file storage", N, NA, NA, "P2", "", "Local disk is a deliberate offline-first choice."),
]

RISKS = [
 ("Desktop version size and environment", "Medium", "Open",
  "The desktop build (PR #75) ships PostgreSQL, the .NET runtime and Electron: a large installer, possible antivirus flags on a local database service, printer drivers for direct printing, and updates with no internet.",
  "Plan in docs/desktop-implementation-plan.md; test the installer on a clean Windows machine with no network and a real thermal printer before any shop uses it."),
 ("The till cannot start offline", "Medium", "Open",
  "There is no service worker: a POS that is already open keeps selling offline, but reloading the tab or opening the app without a connection fails.",
  "Queued sales are safe in IndexedDB and sync once the app is open online again. Add @angular/service-worker to cache the app shell and i18n files."),
 ("Unsynced sales live in one browser", "Medium", "Open",
  "Offline sales are stored in that browser's IndexedDB until synced; clearing site data or switching browser before reconnecting loses them.",
  "Sync happens automatically within seconds of reconnecting. Train cashiers not to clear browser data; consider a persistent-storage request (navigator.storage.persist)."),
 ("Offline sales can leave stock negative", "Low", "Accepted",
  "A sale made offline is recorded even if the server thinks the stock is gone; the store's on-hand goes below zero.",
  "By design (sales are never lost). The sync result lists the short SKUs; a stock count corrects them. Surface negative stock in Inventory."),
 ("Receipt numbering serializes sales per store", "Low", "Accepted",
  "Each sale locks its store's counter row until its transaction commits, so two tills at the same store commit one after the other.",
  "Fine at till speeds (the lock is held for milliseconds). Revisit only if one store has many concurrent tills."),
 ("Secrets in source control", "Medium", "Open",
  "The DB password and JWT signing key were removed from appsettings (2026-12-16) and now come from user-secrets / env vars, but the old values remain in git history.",
  "Rotate the local PostgreSQL password (the JWT key was regenerated). Use a managed secret store when CD lands."),
 ("Integration tests prove less than they appear to", "High", "Cleared",
  "Integration tests now run on real PostgreSQL (Testcontainers or PMS_TEST_POSTGRES), so FKs, unique indexes, transactions and xmin are enforced as in production.",
  "Keep new DB-dependent behaviour covered there; never reintroduce the InMemory provider."),
 ("Uploaded images are public", "Medium", "Cleared",
  "Media now lives outside the web root and is served only by an authenticated endpoint to the owning tenant (another tenant gets 404); the app fetches it with the token as blob URLs.",
  "Offline POS shows only images already cached; cache image blobs in IndexedDB if that matters."),
 ("No CD pipeline", "Low", "Open",
  "CI runs backend tests on Postgres, a security scan, i18n:check, the production build and Playwright e2e on every push/PR to master, and has been green on GitHub since PR #8 (2026-12-15). There is no deployment pipeline yet.",
  "Add CD once a hosting target is chosen."),
 ("InventoryAuditLog has no foreign keys", "Low", "Accepted",
  "Deliberately excluded from composite tenant FKs - it is append-only history meant to outlive what it references. Its VariantId/StoreId are therefore not DB-guarded.",
  "Revisit when an audit-log query is built."),
 ("No refresh tokens", "Medium", "Open",
  "Sessions end hard at JWT expiry. Self-service password reset by email was added on 2026-12-19; it sends real mail only once SMTP settings are set (Brevo suggested).",
  "Add refresh tokens."),
 ("Password-reset email needs an SMTP account", "Low", "Open",
  "Without Email:Smtp settings the API writes reset emails to App_Data/mail instead of sending them, and logs a warning outside Development. App:PublicUrl must be set outside Development (startup fails without it).",
  "The owner creates a free SMTP account (e.g. Brevo) and sets Email__Smtp__* and App__PublicUrl on the server."),
 ("POS blocks six other modules", "Medium", "Cleared",
  "The POS stage is complete: checkout, split tender, printed receipts, sales history and void all run on the real API.",
  "Returns, purchasing, reports and expenses have since been built on top of it. CRM & loyalty followed on 2026-12-16. Discounts & promotions followed the same day. Still open: user management + RBAC and offline app start (service worker)."),
 ("Anyone signed in can void a sale", "Medium", "Cleared",
  "Void moves no money: refunds are handed back manually because there is no payment gateway. Since 2026-12-18 it needs the sales.void permission (Admin, Manager).",
  "Reverse card payments through the gateway once integrated."),
 ("Anyone signed in can receive stock, change costs and record supplier payments", "Medium", "Cleared",
  "Receiving a purchase order raises stock and moves each item's cost price (weighted average of stock on hand and units received), and anyone can record or remove supplier payments; there is no permission check yet (no RBAC). A wrong cost flows straight into margins; a wrong payment into what the supplier is shown as owed.",
  "Since 2026-12-18 purchase orders need purchasing.manage, receiving needs purchasing.receive (Admin, Manager) and supplier payments need purchasing.pay (Admin only). Receipt lines keep every received cost, so a bad cost can be traced and the cost price corrected."),
 ("Margins of older sales are estimates", "Low", "Accepted",
  "Sale lines only carry their cost since 2026-11-21; earlier lines were filled from the cost price at migration time and are flagged as estimates.",
  "The reports say so wherever an estimate is included. The flag disappears from a period once it holds only newer sales."),
 ("Reports run live queries on sales tables", "Low", "Accepted",
  "Every report aggregates SalesOrders / lines / returns directly (indexed by tenant and date; max range 367 days).",
  "Fine at current volumes. If a tenant's reports get slow, add daily summary tables or materialized views behind the same endpoints."),
 ("Dev API stalls while logging SQL to a piped console", "Low", "Cleared",
  "Development logs every EF Core SQL statement at Information to the console. When stdout is a slowly-drained pipe (e.g. the desktop preview pane) the writes block and report requests stall for ~5 s; the SQL itself runs in ~16 ms for a 5,000-sale tenant.",
  "Fixed 2026-11-21: Microsoft.EntityFrameworkCore.Database.Command raised to Warning in appsettings.Development.json. Production logging (Seq) is unaffected."),
 ("Product / category reports pick a bad plan on freshly loaded data", "Medium", "Cleared",
  "Until PostgreSQL re-analyzes a tenant's new rows, the product and category report SQL cross-joins Products x SalesOrders (~4.5M rows): ~1.2 s per query instead of ~5 ms. Triggered by bulk loads (history import, a big offline sync); the heavy e2e speed test catches it.",
  "Fixed 2026-11-21: line facts carry no catalog data; products groups per variant, categories looks each variant's category up with a scalar subquery after aggregating. Fresh-tenant timings 13-39 ms; the heavy e2e speed test guards it."),
 ("Offline sales are recorded at the prices the till charged", "Low", "Accepted",
  "/pos/sync keeps each offline sale as charged (the device's price, tax and discounts), so a till with an out-of-date or tampered snapshot can record a different price than the catalog. Found again in the 2026-12-18 numbers audit.",
  "Intended (the customer already paid that amount). Since RBAC phase 4 (2026-12-19) a sale its cashier wasn't allowed to make (discount above the limit, another branch, no right to sell) is flagged for a manager's review in sales history."),
 ("Anyone signed in can see reports, costs and margins", "Medium", "Cleared",
  "Since 2026-12-18 the sales reports need reports.sales and profit, valuation and supplier reports need reports.profit (Admin only). Since 2026-12-19 the stock overview sends no cost figures without catalog.cost.view; products and purchases need permissions that only roles with catalog.cost.view hold.",
  "Closed by RBAC phase 4. A unit test fails if a role ever opens a cost screen without catalog.cost.view (matters for a future role editor)."),
 ("Permission list is mirrored in two places", "Low", "Accepted",
  "The default grants of each role live in code (DefaultRolePermissions) and, for tenants that existed before RBAC, as a literal snapshot in the AddRolePermissions migration. A new permission key reaches existing tenants only through a new migration.",
  "Every new permission comes with a migration that grants it to the right roles; a unit test checks each request against a hand-written role table."),
 ("Recurring expenses are created on read", "Low", "Accepted",
  "A due date turns over at midnight in the expense's branch's zone (the main zone without a branch, since 2026-12-20); occurrences are created when someone opens expenses or the profit report, not by a scheduler.",
  "Fine for reporting (the data is complete whenever it is looked at). If notifications are ever needed, add a daily job."),
 ("Void window is 24 hours, not a business day", "Low", "Accepted",
  "Branches have a time zone since 2026-12-20, and the owner chose to keep 24 hours.",
  "If wanted later, switch SaleVoiding to 'until the end of the branch's day' with TimeZones.LocalDay."),
 ("A branch in another zone than the main one, in all-branches reports", "Low", "Accepted",
  "All-branches reports count days in the main zone, so a sale late at night in a branch ahead or behind can fall on the main zone's next or previous day.",
  "Fine while branches share one zone. If not, group each sale by its own branch's day (LocalDate with the store's zone)."),
 ("Concurrent sales of the last units", "Low", "Accepted",
  "Two tills selling the same last units: the loser gets 409 (xmin), even if stock would still allow it after the winner commits.",
  "The POS retries once with the same order id (checkout is idempotent). Verified: 8 concurrent sales of 3 units -> 3 sold, no oversell."),
 ("No frontend unit tests", "Low", "Open",
  "There is not a single Karma spec under src/Frontend/src; front-end logic (cart, offline queue, export builders) is only covered through Playwright e2e and Node-only export tests.",
  "Add unit specs for the NgRx CartStore and the offline queue first; they hold the most logic."),
 ("Pricing logic exists twice (C# and TypeScript)", "Low", "Accepted",
  "The POS prices the cart in the browser (also offline) with a TypeScript mirror of the server pricing engine; a drift would show a total the server then rejects or changes.",
  "Both run the same shared test vectors (tests/shared/pricing-vectors.json) in dotnet test and npm run e2e; change both and add a vector together."),
 ("No discount gives an item away", "Low", "Accepted",
  "By decision (2026-12-16) a discount never reaches 100%: only buy X get Y makes an item free, and a sale can't be discounted to zero, so there are no zero-total sales.",
  "Enforced by the server, the till and offline sync (DISCOUNT.FREE_ITEM / FREE_SALE). A real giveaway would need its own reason-coded flow."),
 ("Major dependency bumps can outrun the Angular version", "Low", "Open",
  "Dependabot opens PRs for packages one major ahead of the app (e.g. @ngrx/signals 22 and @angular/animations 22 while the app is on Angular 20), which cannot be merged on their own.",
  "Close or ignore lone Angular-family majors; upgrade Angular and its ecosystem together with ng update in a dedicated branch."),
]

PHASES = [
 ("Phase 0", "Foundations - Clean Architecture, EF Core, DI, ApiResponse, CORS, exception middleware", "Delivered"),
 ("Phase 1", "Catalog - products, categories, attributes, full CRUD", "Delivered"),
 ("Phase 2", "Auth & multi-tenancy - register, login, /me, JWT, guards, tenant isolation", "Delivered"),
 ("Phase 3", "Inventory - stock list, KPIs, adjust, audit log, optimistic concurrency", "Delivered"),
 ("Phase 3.5", "Stock transfers - adjust / transfer / add-item", "Delivered"),
 ("Phase 4", "Stores management - list / create / edit / deactivate", "Delivered"),
 ("Phase 5", "Localization EN/AR - every screen bilingual, RTL, coded errors, e2e", "Delivered"),
 ("Phase 6", "Catalog depth - variant matrix, media upload, variant-row listing", "Delivered"),
 ("Phase 7", "Schema hardening - composite tenant FKs enforced at DB level", "Delivered"),
 ("Phase 8", "POS backend - sales schema, item scan/search, checkout transaction, default tax rate", "Delivered"),
 ("Phase 9", "POS screen on the real API - NgRx cart, scan, taxed checkout, Settings > Taxes", "Delivered"),
 ("Phase 10", "POS completion - split tender, English printed receipt, sales history, void", "Delivered"),
 ("Phase 11", "Offline POS - IndexedDB queue, offline catalog, /pos/sync", "Delivered"),
 ("Phase 12", "Returns & refunds against a sale", "Delivered"),
 ("Phase 13", "Purchasing & suppliers - suppliers, POs, receiving, supplier payments", "Delivered"),
 ("Phase 14", "Reports & dashboard - real KPIs, reports, export, expenses + profit & loss, supplier reports", "Delivered"),
 ("Phase 15", "CI + free quality gates - security scan, analyzers, coverage gate, Dependabot", "Delivered"),
 ("Phase 16", "CRM & loyalty - customers, POS customer (offline too), points ledger, tiers, loyalty settings", "Delivered"),
 ("Phase 20", "RBAC phase 1 - permission keys, RolePermissions, a server-side check on every command/query, /me returns permissions", "Delivered"),
 ("Phase 21", "RBAC phase 2 - user management: /users on the real API, temporary passwords, change your own password, sessions end on a reset", "Delivered"),
 ("Phase 22", "RBAC phase 3 - the UI follows the role: sidebar, start page, route guard, buttons", "Delivered"),
 ("Phase 23", "RBAC phase 4 - cashier limits: no cost figures, manual discount limit, one branch, own sales, offline re-check and review", "Delivered"),
 ("Phase 24", "Forgot password by email (link valid 30 minutes, once) + sign-in rate limiting", "Delivered"),
 ("Phase 25", "Cashier report - per-cashier sales, money by tender, collections, expected cash; a cashier sees their own", "Delivered"),
 ("Next", "RBAC phases 5-6 (optional) - manager PIN on the till, role editor", "Not started"),
 ("Phase 17", "Pricing - promotions, automatic + manual discounts at the POS (online and offline), shared pricing engine", "Delivered"),
 ("Phase 18", "Redeem loyalty points as payment - points tender, atomic spend, void/return give-back", "Delivered"),
 ("Next", "Offline app start (service worker)", "Not started"),
 ("Phase 19", "Purchase invoice (PR #30) + barcodes, new selling prices, shelf labels (PR #31); quantity stepper (PR #28), sales chart (PR #29)", "Delivered"),
 ("Phase 19.1", "Barcode follow-ups - attributes for a new category in the New item dialog, label layout fixes (PR #32)", "Delivered"),
 ("Phase 26", "Desktop offline edition - Electron + portable PostgreSQL, same code (Hosting:Mode=Desktop), backups, license (PR #75)", "Delivered"),
]

wb = Workbook()

# ---------------- Feature Status ----------------
fs = wb.active
fs.title = "Feature Status"
COLS = ["#", "Module", "Feature", "Backend", "Frontend", "Progress",
        "Overall", "Localized", "Priority", "Blocked By", "Notes / Evidence"]
WIDTHS = [5, 22, 54, 13, 13, 10, 13, 11, 9, 20, 72]

title_block(fs, "PMS - Feature Status",
            "One row per feature. Edit the Backend/Frontend cells; Progress, Overall and the Dashboard recalculate automatically.",
            len(COLS))
HDR = 4
for i, h in enumerate(COLS, start=1):
    header_cell(fs, HDR, i, h)
fs.row_dimensions[HDR].height = 26

for i, w in enumerate(WIDTHS, start=1):
    fs.column_dimensions[get_column_letter(i)].width = w

r = HDR + 1
for idx, (mod, feat, be, fe, loc, prio, blocked, notes) in enumerate(ROWS, start=1):
    fs.cell(row=r, column=1, value=idx).alignment = Alignment(horizontal="center")
    fs.cell(row=r, column=2, value=mod)
    fs.cell(row=r, column=3, value=feat)
    fs.cell(row=r, column=4, value=be).alignment = Alignment(horizontal="center")
    fs.cell(row=r, column=5, value=fe).alignment = Alignment(horizontal="center")
    f = fs.cell(row=r, column=6)
    f.value = ('=IF(AND(D{r}="N/A",E{r}="N/A"),"",'
               '(IF(D{r}="N/A",0,VLOOKUP(D{r},Legend!$B$5:$C$9,2,FALSE))'
               '+IF(E{r}="N/A",0,VLOOKUP(E{r},Legend!$B$5:$C$9,2,FALSE)))'
               '/(IF(D{r}="N/A",0,1)+IF(E{r}="N/A",0,1)))').format(r=r)
    f.number_format = "0%"
    f.alignment = Alignment(horizontal="center")
    g = fs.cell(row=r, column=7)
    g.value = ('=IF(F{r}="","N/A",IF(F{r}=1,"Done",IF(F{r}>=0.5,"Mostly done",'
               'IF(F{r}>0,"In progress","Not started"))))').format(r=r)
    g.alignment = Alignment(horizontal="center")
    fs.cell(row=r, column=8, value=loc or "-").alignment = Alignment(horizontal="center")
    fs.cell(row=r, column=9, value=prio).alignment = Alignment(horizontal="center")
    fs.cell(row=r, column=10, value=blocked)
    fs.cell(row=r, column=11, value=notes)
    for c in range(1, len(COLS) + 1):
        cell = fs.cell(row=r, column=c)
        cell.border = BOX
        cell.font = Font(size=10)
        if c in (3, 10, 11):
            cell.alignment = Alignment(vertical="top", wrap_text=True)
    r += 1

LAST = r - 1
fs.freeze_panes = "C{0}".format(HDR + 1)
fs.auto_filter.ref = "A{0}:K{1}".format(HDR, LAST)

for col in ("D", "E", "G"):
    rng = "{c}{a}:{c}{b}".format(c=col, a=HDR + 1, b=LAST)
    for status, (bg, fg) in FILL.items():
        fs.conditional_formatting.add(rng, CellIsRule(
            operator="equal", formula=['"{0}"'.format(status)],
            fill=PatternFill("solid", fgColor=bg), font=Font(color=fg, bold=True, size=10)))

fs.conditional_formatting.add("F{0}:F{1}".format(HDR + 1, LAST),
                              DataBarRule(start_type="num", start_value=0,
                                          end_type="num", end_value=1, color=PURPLE))

dv = DataValidation(type="list", formula1='"Done,Partial,Mock UI,Not started,N/A"', allow_blank=True)
dv.error = "Pick one of: Done, Partial, Mock UI, Not started, N/A"
dv.errorTitle = "Invalid status"
fs.add_data_validation(dv)
dv.add("D{0}:E{1}".format(HDR + 1, LAST))

dvp = DataValidation(type="list", formula1='"P0,P1,P2,P3"', allow_blank=True)
fs.add_data_validation(dvp)
dvp.add("I{0}:I{1}".format(HDR + 1, LAST))

MODULES = []
for row in ROWS:
    if row[0] not in MODULES:
        MODULES.append(row[0])

# ---------------- Dashboard ----------------
dash = wb.create_sheet("Dashboard", 0)
title_block(dash, "PMS - Project Progress",
            "Live view. Every figure is a formula over 'Feature Status' - change a status there and this updates.", 8)
for col, w in zip("ABCDEFGH", [26, 14, 14, 14, 14, 14, 4, 4]):
    dash.column_dimensions[col].width = w

FR = "'Feature Status'!$F${0}:$F${1}".format(HDR + 1, LAST)
GR = "'Feature Status'!$G${0}:$G${1}".format(HDR + 1, LAST)
BR = "'Feature Status'!$B${0}:$B${1}".format(HDR + 1, LAST)
DR = "'Feature Status'!$D${0}:$D${1}".format(HDR + 1, LAST)
ER = "'Feature Status'!$E${0}:$E${1}".format(HDR + 1, LAST)

dash.merge_cells("A4:C4")
h = dash["A4"]
h.value = "Overall completion"
h.font = Font(bold=True, size=11, color=WHITE)
h.fill = PatternFill("solid", fgColor=PURPLE_DARK)
h.alignment = Alignment(horizontal="left", vertical="center", indent=1)
dash.row_dimensions[4].height = 22

dash.merge_cells("A5:C7")
v = dash["A5"]
v.value = "=AVERAGE({0})".format(FR)
v.font = Font(bold=True, size=40, color=PURPLE_DARK)
v.number_format = "0%"
v.alignment = Alignment(horizontal="center", vertical="center")
dash.row_dimensions[5].height = 26

dash.merge_cells("A8:C8")
cap = dash["A8"]
cap.value = '=TEXT(COUNTIF({g},"Done"),"0")&" of "&TEXT(COUNTA({g}),"0")&" features complete"'.format(g=GR)
cap.font = Font(size=9, italic=True, color=GREY_TXT)
cap.alignment = Alignment(horizontal="center")

header_cell(dash, 4, 5, "Status")
header_cell(dash, 4, 6, "Features")
for i, s in enumerate(["Done", "Mostly done", "In progress", "Not started", "N/A"]):
    rr = 5 + i
    c1 = dash.cell(row=rr, column=5, value=s)
    c2 = dash.cell(row=rr, column=6, value='=COUNTIF({0},"{1}")'.format(GR, s))
    bg, fg = FILL[s]
    c1.fill = PatternFill("solid", fgColor=bg)
    c1.font = Font(color=fg, bold=True, size=10)
    c1.border = BOX
    c2.border = BOX
    c2.alignment = Alignment(horizontal="center")
    c2.font = Font(size=10)

header_cell(dash, 11, 5, "Layer")
header_cell(dash, 11, 6, "Done")
for i, (lbl, rng) in enumerate([("Backend", DR), ("Frontend", ER)]):
    rr = 12 + i
    dash.cell(row=rr, column=5, value=lbl).border = BOX
    dash.cell(row=rr, column=5).font = Font(size=10)
    c = dash.cell(row=rr, column=6, value='=COUNTIF({0},"Done")'.format(rng))
    c.alignment = Alignment(horizontal="center")
    c.border = BOX
    c.font = Font(size=10)

MR = 11
header_cell(dash, MR, 1, "Module")
header_cell(dash, MR, 2, "Progress")
header_cell(dash, MR, 3, "Features")
dash.row_dimensions[MR].height = 22

for i, mod in enumerate(MODULES):
    rr = MR + 1 + i
    a = dash.cell(row=rr, column=1, value=mod)
    a.border = BOX
    a.font = Font(size=10)
    c = dash.cell(row=rr, column=2, value='=IFERROR(AVERAGEIF({b},A{r},{f}),"")'.format(b=BR, r=rr, f=FR))
    c.number_format = "0%"
    c.alignment = Alignment(horizontal="center")
    c.border = BOX
    c.font = Font(size=10)
    n = dash.cell(row=rr, column=3, value='=COUNTIF({0},A{1})'.format(BR, rr))
    n.alignment = Alignment(horizontal="center")
    n.border = BOX
    n.font = Font(size=10)

MOD_LAST = MR + len(MODULES)
dash.conditional_formatting.add("B{0}:B{1}".format(MR + 1, MOD_LAST),
                                DataBarRule(start_type="num", start_value=0,
                                            end_type="num", end_value=1, color=PURPLE))

chart = BarChart()
chart.type = "bar"
chart.title = "Progress by module"
chart.height = 12
chart.width = 18
data = Reference(dash, min_col=2, min_row=MR, max_row=MOD_LAST)
cats = Reference(dash, min_col=1, min_row=MR + 1, max_row=MOD_LAST)
chart.add_data(data, titles_from_data=True)
chart.set_categories(cats)
chart.legend = None
dash.add_chart(chart, "H4")

PR = MOD_LAST + 3
ph_title = dash.cell(row=PR - 1, column=1, value="Delivery phases")
ph_title.font = Font(bold=True, size=12, color=PURPLE_DARK)
header_cell(dash, PR, 1, "Phase")
header_cell(dash, PR, 2, "Scope")
header_cell(dash, PR, 6, "State")
dash.merge_cells(start_row=PR, start_column=2, end_row=PR, end_column=5)
for i, (ph, scope, state) in enumerate(PHASES):
    rr = PR + 1 + i
    a = dash.cell(row=rr, column=1, value=ph)
    a.font = Font(bold=True, size=10)
    a.border = BOX
    dash.merge_cells(start_row=rr, start_column=2, end_row=rr, end_column=5)
    sc = dash.cell(row=rr, column=2, value=scope)
    sc.font = Font(size=10)
    sc.alignment = Alignment(vertical="center", wrap_text=True)
    st = dash.cell(row=rr, column=6, value=state)
    bg, fg = FILL["Done"] if state == "Delivered" else FILL["Not started"]
    st.fill = PatternFill("solid", fgColor=bg)
    st.font = Font(color=fg, bold=True, size=10)
    st.alignment = Alignment(horizontal="center")
    st.border = BOX
    for c in (2, 3, 4, 5):
        dash.cell(row=rr, column=c).border = BOX

# ---------------- Risks ----------------
rk = wb.create_sheet("Risks & Caveats")
RCOLS = ["Risk / Caveat", "Severity", "State", "What it means", "Recommended action"]
title_block(rk, "Risks & Caveats",
            "Things that are true about the codebase today and would bite someone who assumed otherwise.", len(RCOLS))
for i, hname in enumerate(RCOLS, start=1):
    header_cell(rk, 4, i, hname)
for col, w in zip("ABCDE", [36, 11, 11, 66, 56]):
    rk.column_dimensions[col].width = w
rk.row_dimensions[4].height = 24

for i, (name, sev, state, meaning, action) in enumerate(RISKS):
    rr = 5 + i
    rk.cell(row=rr, column=1, value=name).font = Font(bold=True, size=10)
    rk.cell(row=rr, column=2, value=sev)
    rk.cell(row=rr, column=3, value=state)
    rk.cell(row=rr, column=4, value=meaning)
    rk.cell(row=rr, column=5, value=action)
    for c in range(1, 6):
        cell = rk.cell(row=rr, column=c)
        cell.border = BOX
        cell.alignment = Alignment(vertical="top", wrap_text=True,
                                   horizontal="center" if c in (2, 3) else "left")
        if c != 1:
            cell.font = Font(size=10)
    rk.row_dimensions[rr].height = 46

for sev, colr in [("High", "FEE2E2"), ("Medium", "FEF3C7"), ("Low", "F3F4F6")]:
    rk.conditional_formatting.add("B5:B{0}".format(4 + len(RISKS)), CellIsRule(
        operator="equal", formula=['"{0}"'.format(sev)],
        fill=PatternFill("solid", fgColor=colr), font=Font(bold=True, size=10)))
rk.freeze_panes = "A5"

# ---------------- Legend ----------------
lg = wb.create_sheet("Legend")
title_block(lg, "Legend & How To Use", "The weights below drive every percentage in this workbook.", 4)
for col, w in zip("ABCD", [4, 16, 10, 86]):
    lg.column_dimensions[col].width = w

header_cell(lg, 4, 2, "Status")
header_cell(lg, 4, 3, "Weight")
header_cell(lg, 4, 4, "Meaning")
weights = [
    ("Done",        1.0,  "Implemented and verified - real backend and/or real UI, covered by tests where tests exist."),
    ("Partial",     0.5,  "Started with known gaps. The gap is named in the Notes column."),
    ("Mock UI",     0.25, "A screen exists and is styled and translated, but reads StaticDataService - no real backend behind it."),
    ("Not started", 0.0,  "No implementation on this layer."),
    ("N/A",         0.0,  "This layer does not apply (e.g. a DB-only concern has no frontend). Excluded from the average."),
]
for i, (s, wt, meaning) in enumerate(weights):
    rr = 5 + i
    c = lg.cell(row=rr, column=2, value=s)
    bg, fg = FILL[s]
    c.fill = PatternFill("solid", fgColor=bg)
    c.font = Font(bold=True, color=fg, size=10)
    c.border = BOX
    w2 = lg.cell(row=rr, column=3, value=wt)
    w2.number_format = "0%"
    w2.alignment = Alignment(horizontal="center")
    w2.border = BOX
    w2.font = Font(size=10)
    m = lg.cell(row=rr, column=4, value=meaning)
    m.alignment = Alignment(wrap_text=True, vertical="top")
    m.border = BOX
    m.font = Font(size=10)
    lg.row_dimensions[rr].height = 30

notes = [
    "",
    "HOW TO KEEP THIS ACCURATE",
    "1. Change only the Backend and Frontend cells on 'Feature Status'. They are dropdowns - Progress, Overall and every Dashboard figure are formulas and recalculate on their own.",
    "2. A feature is not Done until it is localized. Per the project's own definition of done: coded errors from the API, keys in both en.json and ar.json, locale pipes, RTL-safe CSS, and e2e coverage.",
    "3. Mock UI means the screen is already built and translated. When you wire it to the real API, keep the existing translation keys.",
    "4. Priorities: P0 blocks release, P1 is the next meaningful increment, P2 is valuable but deferrable, P3 is nice to have.",
    "",
    "THE OVERALL COLUMN IS DERIVED, NOT TYPED",
    "Backend and Frontend are the statuses you set. The Overall column is calculated from the Progress percentage and uses its own four labels: Done (100%), Mostly done (50-99%), In progress (1-49%, which includes a Mock UI screen with no backend), Not started (0%).",
    "",
    "WHERE THIS CAME FROM",
    "Generated from the Obsidian vault - PMS_Memory/06 Status/Implementation Status.md plus the per-feature notes in PMS_Memory/03 Features/. The vault remains the authority for detail; this workbook is the roll-up.",
    "If the vault and this sheet ever disagree, trust the vault and regenerate.",
]
rr = 12
for line in notes:
    c = lg.cell(row=rr, column=2, value=line)
    lg.merge_cells(start_row=rr, start_column=2, end_row=rr, end_column=4)
    if line and line.isupper():
        c.font = Font(bold=True, size=11, color=PURPLE_DARK)
    else:
        c.font = Font(size=10)
    c.alignment = Alignment(wrap_text=True, vertical="top")
    lg.row_dimensions[rr] .height = 28 if len(line) > 110 else 16
    rr += 1

for ws in wb.worksheets:
    ws.sheet_view.showGridLines = False

wb.active = 0
from pathlib import Path
out = Path(__file__).resolve().parent.parent / "PMS-Project-Status.xlsx"
wb.save(out)
print("saved:", out)
print("feature rows:", len(ROWS), "| modules:", len(MODULES), "| last row:", LAST)
