---
tags: [feature, pos, checkout]
status: done
---

# POS & Checkout

**Status: 🟢 POS stage done (steps 1–4)** — scan/search, NgRx cart, taxed checkout (one money tender per sale, or **a partial payment** — 2026-12-19), English printed receipt, sales history and void, all on the real API. Discounts and promotions are built ([[Pricing, Discounts & Promotions]], 2026-12-16): the server prices every sale, the till shows the same total. Belongs to other modules, not built: hold/park (needs `Reserved`), email/SMS receipts, payment gateway, offline app start (service worker — [[Offline Sync]]; offline selling + sync are done).

## Spec (from `docs/PMS Rules.md`, `docs/archive/product_management_user_flow.md`)
Fast, intuitive checkout: barcode/SKU scan (with variant-selection modal when needed) → cart with qty +/- → optional discount/promo → payment (cash/card/wallet, large buttons) → PAID + Sale ID → digital receipt (email/SMS). See [[Core User Flows]] Flow 1 for the full step table.

Offline: if connectivity drops mid-transaction, POS stays functional, sale is flagged OFFLINE and written to local IndexedDB, then batch-synced centrally on reconnect (see [[Offline Sync]]).

## What needs to be built (backend)
- ~~Tables~~ ✅ done in step 1 (no `PaymentMethods` table — method is a code enum)
- ✅ `CheckoutCommand` (step 2) — in a **single ACID transaction**: inserts SalesOrders + SalesOrderLines + Payments, decrements `InventoryStock.QuantityOnHand` with optimistic concurrency, writes an `InventoryAuditLog` row with `TransactionType = Sale`
- On concurrency conflict (two cashiers selling the last unit): rollback, prompt cashier to re-scan/reconfirm — do not silently oversell
- `ProcessOfflineSaleCommand` / a `/pos/sync` endpoint for the offline reconciliation batch (see [[Offline Sync]])
- Multi-payment support (a sale can split cash+card — `Payments` supports multiple rows per order; method is `PaymentMethod` enum)

## What needs to be built (frontend)
- ✅ All built: NgRx (`@ngrx/signals`) cart in `features/pos/state/`, auto-focused barcode/SKU input, `pos.api.ts` on the real API (`StaticDataService` is gone). A customer on a sale is built too ([[CRM & Loyalty]]).
- POS-specific UI rules apply here more than anywhere else — see [[Dark Theme Design System]] "POS-specific rules" (32px bold totals, instant scan feedback, large payment buttons)

## Business rules to enforce when building this
- Discounts validated against rules before subtraction (see [[Pricing, Discounts & Promotions]])
- Returns are a separate flow, not a negative-quantity sale — see [[Returns & Refunds]]
- `SalesOrders` has no payment-method column on the header; `Payments` is the sole record of how an order was paid
- Explicit DB transaction required — this is non-negotiable per [[Coding Rules & Conventions]] ("Explicit transactions required for Sales, Returns, and Stock Adjustments")

## Step 1 — ✅ done (branch `feature/pos-checkout`): schema + item lookup
- **Tables** (migration `AddSalesAndPos`): `SalesOrders`, `SalesOrderLines`, `Payments`, `TaxRates`. Guid PKs (device-generated ids sync without remapping), composite `(TenantID, …)` FKs, tenant query filters. Totals `numeric(18,2)`, unit prices `(18,4)`, rates `(7,4)`.
  - `SalesOrderLine` **snapshots** `ProductName`, `Sku`, `TaxRatePercent` — receipts/history survive renames and rate edits. `TaxRateId` is nullable (untaxed lines).
  - `SalesOrder.CustomerId` (nullable, composite FK to `Customers` since 2026-12-16): the cart's customer bar / picker sets it; the sale earns loyalty points in the checkout transaction and the receipt prints customer, points earned and balance — see [[CRM & Loyalty]].
  - **Payment method is a fixed code enum** `PaymentMethod { Cash, Card, Wallet }` on `Payments.Method` — **no `PaymentMethods` table** (product decision, 2026-10-03). `Payment.TenderedAmount` (cash handed over) and `Reference` (card/wallet terminal id).
  - `OrderStatus` now `Completed, PendingSync, Returned, PartiallyReturned, Voided` (append-only to keep stored ints stable).
- **Endpoints** (`PosController`, `[Authorize]`, one folder per use case under `Features/SalesAndPos/` (`ScanPosItem/`, `SearchPosItems/`, …)):
  - `GET /api/pos/items/scan?storeId&code` — exact barcode, or case-insensitive SKU (barcode wins). 404 `POS.ITEM_NOT_FOUND` (param `code`).
  - `GET /api/pos/items?storeId&search&category&page&pageSize&inStockOnly` — paged grid; search by name (any language), SKU or barcode. **Only items with stock on hand (> 0) at that store** by default (`inStockOnly=true`, `PosItemProjection.InStockAt`, judged in the database before paging, so totals and pages cover every match; 2026-12-19). A never-stocked item, one stocked only at another branch and one sold or adjusted down to zero are left out. `inStockOnly=false` lists every sellable item — only the till's offline copy asks for that.
  - A **scan** still finds a sold-out item (with `onHand` 0, status `out`), so the till says it is out of stock (`pos.notEnoughStock`) instead of "unknown code".
  - Both return `PosItemDto` with **stock at that store** (`onHand`, `stockStatus` code `in-stock`/`low`/`out` — same thresholds as inventory) and attribute values. Only **sellable** items: active variant of an active, non-draft product (`PosItemProjection.Sellable`). Inactive or other-tenant store → 404 `STORE.NOT_FOUND`.
- **Tests:** `PosEndpointsTests` (incl. Arabic data, per-store stock, draft exclusion, tenant isolation; since 2026-12-19 the in-stock filter: never stocked / other branch only / adjusted to zero, `inStockOnly=false`, 11 items over 3-item pages) + smoke-tested against real PostgreSQL. E2E `e2e/pos-in-stock.spec.ts` (ar + en, Arabic data): only the stocked item on the grid, a sold-out scan says so, the last unit sold takes it off the grid, stock judged at the selected branch.

## Step 2 — ✅ done: checkout + default tax rate
- **Tax:** one **default rate per tenant** (decision 2026-10-03) — `TaxRates.IsDefault` with a filtered unique index (migration `AddDefaultTaxRate`). `GET`/`PUT /api/tax-rate/default` (upsert in place; 0% = no tax; no rate = untaxed). **Prices are tax-exclusive**: tax is added on top, per line, rounded to 2 dp (half away from zero).
- **`POST /api/pos/checkout`** (`CheckoutCommand`) — in **one explicit transaction** (`IUnitOfWork.ExecuteInTransactionAsync`):
  - prices from the variant's `SellingPrice` and tax from the default rate — **never from the client** (request has only variant ids, quantities, payments)
  - duplicate cart lines are merged; only sellable items (`SALE.ITEM_NOT_SELLABLE` otherwise)
  - stock checked and decremented at the store (`SALE.INSUFFICIENT_STOCK` with `sku/available/requested`), one `InventoryAuditLog` `Sale` row per line (`ReferenceType = "SalesOrder"`, `UserId` = cashier)
  - the rules live on the entities: `SalesOrder.AddLine/AddPayment/EnsureFullyPaid/Void` keep totals and status consistent; `InventoryStock.Remove/Add/Adjust/RemoveAllowingShortfall` enforce stock rules and **return the audit row** for each movement (see [[Backend Architecture]])
  - payments: method codes `cash`/`card`/`wallet` (`PAYMENT.INVALID_METHOD`), split tender, must equal the total exactly (`PAYMENT.AMOUNT_MISMATCH` with `expected/paid`), cash `tenderedAmount` ≥ amount (`PAYMENT.TENDER_TOO_LOW`) → change; tendered only for cash (`PAYMENT.TENDER_NOT_CASH`); `PAYMENT.REQUIRED`, `SALE.EMPTY_CART`
  - **idempotent**: an optional client `id`; resending the same id returns the original order (safe retries; offline sync later)
  - **concurrency:** two tills selling the last units → losers get **409 `COMMON.CONCURRENCY_CONFLICT`** (xmin). Verified on Postgres: 8 simultaneous sales of 3 units → exactly 3 sold, 5 × 409, stock 0, no oversell. **The POS UI must retry a 409 once with the same order id.**
- **`GET /api/pos/orders/{id}`** — receipt data (`SalesOrderDto`: lines with snapshots, payments with change, `changeDue`, status code, `number` = the **receipt number**: sequential per store (`SalesOrders.ReceiptNumber`, unique per tenant+store), taken from `Stores.LastReceiptNumber` with one atomic `UPDATE … RETURNING` inside the sale's transaction (`IReceiptNumberAllocator`) — the store row stays locked until commit, so receipt numbering serializes per store. Offline sales get theirs at sync. History search: `#42` = receipt 42 only; a bare number matches the receipt number or a product/SKU containing it. Migration `ReceiptNumbersAndOfflineSync` backfilled existing sales in date order per store). 404 `SALE.NOT_FOUND`.
- **Discounts** (2026-12-16): running promotions are applied by the server; the request carries only the cashier's `lines[].discount` and `orderDiscount` (`percent`/`amount`, optional reason). Lines are grouped by variant **and** discount. Discounts come off before tax. See [[Pricing, Discounts & Promotions]].
- **Paying with points** (2026-12-16): a `points` tender (with `points`; amount = points × the tenant's point value), online only, for the sale's customer, once per sale; tax unchanged; spent atomically in the sale's transaction. See [[CRM & Loyalty]].
- Tests: `CheckoutEndpointsTests` (9) + Postgres smoke/race tests. 69 backend tests passing.

## Step 3 — ✅ done: POS screen on the real API
- `core/api/pos.api.ts` (`PosApi`: scan, items, checkout, order; `TaxRateApi`), `core/models/pos.models.ts`.
- **Cart + store context in NgRx** — `features/pos/state/cart.store.ts` (`@ngrx/signals` SignalStore, root-provided so the cart survives navigation): lines, selected store (remembered on the device; switching store empties the cart), tenant tax rate, and the **client order id** (kept across retries, renewed after a sale). Totals mirror the API's rounding exactly (`state/sale-math.ts` ↔ `SaleMath.cs` — change both together).
- `pos.component`: the grid shows only items in stock at the selling store (2026-12-19: no greyed-out sold-out tiles any more; an empty grid with no search says `pos.noItemsInStock`); typing filters the grid (debounced, any-language search); **Enter = exact barcode/SKU scan**; quantities capped at the store's stock (`pos.notEnoughStock`); category pills from real categories; store selector when the tenant has several stores; **F4** opens payment, **Esc** closes it; cash tendered + quick amounts + change, or card/wallet with an optional reference; **409 → one automatic retry with the same order id**; success screen shows the order number, total and change from the server; the grid refreshes so stock is current.
- Removed UI with no backend yet (would mislead): promo code, Hold. **Discounts are back** (2026-12-16): promotion chips and struck-through prices on cart lines, a discount button per line and "+ Discount on the sale" (`features/pos/discount/discount-dialog.component.ts`), totals from `pricing-engine.ts` (the server's engine, mirrored exactly); promotions reload when payment opens and are kept for offline sales.
- **Settings → Payment methods** (2026-12-21) turns card and wallet on or off (cash always on): the till, the collect dialog and the return wizard offer only what is on (`acceptedMoneyMethods`, kept in the offline snapshot); the API refuses the rest with `PAYMENT.METHOD_DISABLED`, an offline sale paid that way is flagged `payment-method-disabled`.
- **Settings → Receipts** (2026-12-21): line under the business name, closing message, branch address / business phone / points on or off; the receipt and return slip print them (`ReceiptSettingsService`, kept on the device).
- **Settings → Taxes** edits the tenant default rate (name + %); the old mock toggles (inclusive pricing, auto-calc) were removed — prices are tax-exclusive by decision.
- Mock `posProducts`/`posCategories` deleted from `StaticDataService`.
- e2e: `features.spec.ts` now sets the tax in Settings and rings up a real Arabic-data sale (unknown code + out-of-stock errors, lower-case SKU scan, grid add, 300 + 14% = 342, cash 400 → change 58, stock 35 → 33). The localization audit's POS dialogs now perform real checkouts.

## POS layout (redesign, 2026-10-03)
- Two zones that always fit the viewport: **catalog** (`minmax(0,1fr)`, so long content can never push the sale off-screen) + **current sale** column (`clamp(340px, 30vw, 400px)`). The POS is full-bleed (`.main:has(app-pos) { padding: 0 }`).
- **Below 1100px** the sale becomes a drawer (inline-end) and a sticky bottom bar shows item count, total, "View current sale" and Pay — the sale is never out of reach.
- Category pills scroll inside their own track (faded edge). Compact tiles: name (2 lines), attributes or SKU, price, stock dot + count (status as tooltip/aria-label), thumbnail only when an image exists, `×N` marker for items already in the sale.
- Sale lines: big ± (− at 1 removes), line total, a one-off highlight on the line that just received an item (motion only in response to the cashier; respects reduced motion). Large tabular total, Pay button with the F4 key shown, "Clear sale".
- Data text uses `unicode-bidi: plaintext` + page-direction alignment so English names read correctly inside Arabic tiles (and vice versa). The same rule is global as `.data` in `styles.scss` for every other screen (see [[Localization]]).
- Root cause of the old "cart not visible" bug: the flex catalog column had no `min-width: 0`, so the non-wrapping row of 13 category pills widened it past the viewport.

## Step 4 — ✅ done (2026-10-30): sales history, receipt, void, split tender
- **Cost on void** (2026-12-18): a voided sale's units go back at the cost they were sold at, averaged into `CostPrice` (`InventoryCostAveraging`), so a void undoes the sale's effect on the average. Each sale line keeps `UnitCost` = `CostPrice` at checkout (weighted average, see [[Purchasing & Suppliers]]).
- **`GET /api/pos/orders`** (`GetSalesOrdersQuery`) — paged, newest first; filters `storeId`, `status` (code, case-insensitive; unknown ignored), `from`/`to` (UTC); `search` = order-number prefix **or** product name/SKU on any line (any language). Returns `SalesOrderSummaryDto` (number, store, cashier, item count, total, distinct payment method codes, `voidableUntil`).
- **`POST /api/pos/orders/{id}/void`** (`VoidSaleCommand`, body `{ reason }`) — **one explicit transaction**: every line's quantity back to the store's `InventoryStock`, one `InventoryAuditLog` row per line with the new **`Void`** type (`ReferenceType = "SalesOrder"`), order kept with status `Voided` + `VoidedAt/VoidedByUserId/VoidReason`. `xmin` on `SalesOrders` → concurrent voids get 409, never a double restock.
  - **Rules:** only `Completed` sales (`SALE.NOT_VOIDABLE`, param `status`); only within **24 hours** of the sale (`SALE.VOID_WINDOW_EXPIRED`, param `hours`) — later corrections are returns; reason required (≤200, any language); 404 `SALE.NOT_FOUND` incl. other tenants.
  - **Why 24h, not "same business day":** first because tenants had no time zone. Branches have one since 2026-12-20 (`Stores.TimeZone`), and Mostafa decided then to keep 24 hours (and returns at 30 days). `SaleVoiding.WindowHours` is the one place to change it; an "until the end of the branch's day" rule would use `TimeZones.LocalDay` with the store's zone.
  - **Times shown in the branch's zone (2026-12-20):** the receipt, sales history, the return wizard and the offline queue show a sale's time in its branch's zone (`TimeZoneService.forStore`, zones kept on the device so an offline till prints them too).
  - **Any signed-in user can void** — there are no permission checks yet ([[Multi-Store & RBAC]]). No money moves: the cashier hands cash back / reverses the card manually (no gateway).
  - `SalesOrderDto` now carries `voidableUntil`, `voidedAt`, `voidedBy`, `voidReason`.
- **Frontend `/sales`** (`features/sales/`, sidebar under POS) — filters (search, period today/7d/30d/all, store, status), prev/next paging, detail dialog (lines, totals, payments, void banner), **Print receipt**, **Void sale** with a required reason (only shown while `voidableUntil` is set).
- **Printed receipt** (`features/pos/receipt/`) — English-only by decision; hidden on screen, printed through a throwaway iframe with an 80 mm light stylesheet (independent of the dark theme and RTL page). Print from the POS success screen or any sale in history; voided sales print `*** VOIDED ***` with the reason.
- **Split tender in the POS** — enter less than what's left and "Add" it as a partial payment, then pay the rest with another method (card/wallet amount defaults to the remainder). Partial payments can be removed before completing.
- Tests: `SalesHistoryAndVoidTests` (4) → 73 backend tests (20 unit + 53 integration). Playwright: features spec does a split sale (cash + card), checks the English receipt, searches history, voids a sale with an Arabic reason and checks stock; localization audit covers `/sales`, sale detail, void form, voided sale and the split-tender dialog → 16 e2e tests passing. The order-number prefix search (`Id::text LIKE`) and the migration run against real PostgreSQL in e2e; integration tests now run on real PostgreSQL, and `ConcurrentTills_NeverOversell` fires 6 simultaneous checkouts at 3 units (xmin → 409 / insufficient stock, stock never negative). Concurrent voids still have no dedicated test.

## Full-cycle e2e + fixes (2026-10-31)
- **`e2e/pos.spec.ts`** — 22 serial tests, English UI, one fresh tenant: categories, a product with 4 variants (EAN-13 barcode, **QR payload** `https://shop.test/p/TEE-WHT?lot=…`, never-stocked, non-sellable), a second product/category, a second store, stock via Inventory → Add Item, 10% tax — all through the UI. Then: store context, category pills, search (name / partial barcode / no match), scans typed like a keyboard-wedge scanner (EAN-13, QR matched verbatim, case-insensitive SKU, unknown / retired / out-of-stock codes), **a burst of back-to-back scans**, stock caps on +/tile/scan, − removes at 1, totals (44.50 + 4.45 = 48.95), cart surviving navigation, F4/Esc/Cancel, quick cash + Exact + partial cash, cash sale with change, receipt text and the iframe print call, card with reference, **cash + wallet + card split** with a payment removed, Clear sale, store switch (cart resets, per-store stock, choice remembered across reload), **another till selling the last unit** (`SALE.INSUFFICIENT_STOCK` shown, cart kept, fixed and completed), sales history search + void with restock checked on POS and Inventory, and the narrow-screen sale drawer. Shared locators moved to `e2e/support/ui.ts`.
- **Fixed: scan bar race** — `scan()` cleared the bar when the lookup *returned*, so a scanner's next code was appended to / wiped by the previous one. The bar now clears on Enter; a scan that adds nothing puts its code back (unless the cashier has typed on).
- **Fixed: checkboxes/radios inside every modal could not be toggled** — backdrop handlers `(click)="$event.target===$event.currentTarget&&close()"` evaluate to `false` for clicks inside the panel and Angular then calls `preventDefault()`. All 12 backdrops (products, inventory ×5, categories, stores, users, POS payment, pricing, sales) now use `cond ? close() : null`. Visible e.g. in the variant *Sellable* checkbox, the default-variant radio and the store *Warehouse* checkbox.
- **Offline mode (2026-10-31):** the POS keeps selling without a connection (local catalog snapshot, queued sales, offline receipt) and syncs on reconnect — details in [[Offline Sync]].
- QR scanning means a QR **hardware** scanner in keyboard-wedge mode (same path as barcodes). There is no camera-based scanning in the app.

## Partial payment (2026-12-19, plan: `docs/partial-payment-plan.md`)

- **Payment dialog:** the 30 / 50 / 100 quick-cash buttons are gone; **Exact amount** is the only shortcut. Split tender between money methods is gone too: a money entry below what's left is a **partial payment**. Points still go first as an applied payment, then one money tender pays the rest.
- **Partial payment:** the cashier types what the customer paid; the dialog shows *paid now* and *still owed* (amber). It needs a **registered customer** on the sale: without one the note says so, the Complete button stays off, and "Choose customer" opens the picker from the dialog. The button reads "Complete with balance due".
- **API:** `CheckoutRequest.PayLater` (and `OfflineSaleRequest.PayLater`) allows payments below the total — never above — and needs `CustomerId` (`PAYMENT.PARTIAL_NEEDS_CUSTOMER`, validator + domain). Without it the old exact-total rule holds (`PAYMENT.AMOUNT_MISMATCH`), so a till bug never records a debt. `SalesOrders.PaidTotal` / `BalanceDue` are stored; `PaymentStatus` (`Paid` / `PartiallyPaid`, none for a voided sale) is worked out from them and sent as a code.
- **Collect the rest:** `POST /api/pos/orders/{id}/collect` `{ method, tenderedAmount?, reference? }` (`CollectSaleBalance`, `sales.collect`) adds one payment of the whole balance (dated now), makes the sale paid in full and earns the points of that money. Errors: `SALE.NOT_FOUND` (other tenant too), `SALE.ALREADY_PAID`, `SALE.NOT_COLLECTABLE` (voided / fully returned), `PAYMENT.POINTS_NOT_COLLECT_METHOD`, `PAYMENT.TENDER_NOT_CASH`, `PAYMENT.TENDER_TOO_LOW`, 403 `AUTH.STORE_NOT_ALLOWED` for a cashier of another branch, 409 when two tills collect at once (`xmin`).
- **Sales page:** "Payment" filter (`?paymentStatus=PartiallyPaid|Paid`, in SQL), an amber "Partially paid · owes X" tag on the row, *Paid so far* / *Balance due* in the detail, and "Collect the rest" (method pills, cash tendered with change, reference). The receipt prints `Paid` and `Balance due`.
- **Void** of a sale paid in part clears the balance. **Returns** come off the balance first (see [[Returns & Refunds]]). **Loyalty**: points on the money paid at checkout, the rest when collected. **Offline**: allowed with a customer on the sale; if the customer is unknown at sync, the sale is recorded owing and flagged `partial-without-customer`.
- Tests: `PartialPaymentTests` (10 integration), `Domain/PartialPaymentTests` (7 unit), `e2e/partial-payment.spec.ts` (en + ar: till → Sales collect → report), and the `pos.spec.ts` / `features.spec.ts` / localization audit flows updated for the new dialog.

## Selling below cost warning (2026-12-19)
- `PosItemDto.Cost` is sent **only** to a user with `catalog.cost.view` (owner, manager) by scan and search; a cashier gets null (decision 3 of the RBAC plan).
- The cart keeps the line's cost and `cart.belowCost()` flags a line whose net (after promotion, manual and share of the sale discount) is under cost × quantity; the line shows "Sells below its cost of X". It **warns only**, the sale goes through (user's decision). The cashier sees no warning at all (user's decision: the warning alone would tell them the item loses money).
- The offline snapshot saved on the device never holds cost (a till can be shared), and the in-memory copy drops it for a user without cost view, so offline there is no below-cost warning.

## Next steps
- POS stage complete. [[Returns & Refunds]] is built (2026-10-31): a sale with a return shows `PartiallyReturned`/`Returned`, can't be voided any more, and its detail in sales history has a "Return items" button (30-day window, `returnableUntil`). Other follow-ups: [[Pricing, Discounts & Promotions]], [[Offline Sync]].

## Localization
The mock POS screen is already fully en/ar (cart, totals, payment modal, success screen). When the real POS is built, follow the [[Localization]] checklist, plus:
- **Printed receipts are English-only** (product decision). On-screen POS follows the cashier's language.
- Amounts via the `money` pipe in the tenant currency; the cash-input adornment uses `LocaleFormatService.currencySymbol`. Western digits in Arabic.
- Payment methods travel as codes (`cash` / `card` / `wallet` → `sales.payment.*`); order status as codes (`sales.status.*`).
- Every checkout failure (insufficient stock, payment declined, voided order…) gets an `ErrorCodes` constant + `errors.*` translations.
- Barcode/SKU search must match data typed in any script (product names may be Arabic).
- POS flow covered in Arabic by `e2e/features.spec.ts` and end to end in English by `e2e/pos.spec.ts`.

## Related
[[Core User Flows]] · [[Database Schema]] · [[Offline Sync]] · [[Inventory Management]] · [[Localization]] · [[Implementation Status]]

## Scanner bursts and event coalescing (fixed 2026-11-21)
The app runs `provideZoneChangeDetection({ eventCoalescing: true })`: Angular renders once per frame. On a slow till (and on CI) a whole scanned code + Enter, and the next code, can arrive inside one frame; the model went code → '' between two renders, Angular saw no change and never cleared the input, so the next code was appended and the scan was lost (CI failed "a burst of back-to-back scans" since Oct 2026). `PosComponent.scan()` now reads the code from the input element and clears the **element** at once (and `restoreScan` writes it back the same way). Regression test: `pos.spec.ts` "scans that arrive within one rendered frame all land" dispatches three codes + Enters in one task.

## Regression fixes (2026-12-22)

- **Regression B01 (2026-12-22):** see [[Offline Sync]]: the offline copy downloads in the background, one request at a time, and is refreshed with only what changed.
- **Regression B05, B08 (2026-12-22):** a checkout takes the branch's receipt number (a lock on the branch) before it reads stock, so tills selling the same item wait for each other instead of one getting 409. The same sale sent twice at the same moment sells once and both requests get it (`UniqueRaces.OrExistingAsync`). A 409 is sent once more after a random 150–600 ms wait (`POS.checkoutRetryDelayMs`). Anything a unique index still refuses is 409 `COMMON.DUPLICATE` (en/ar). Tests: `ConcurrentSavesTests`, `e2e/concurrent-saves.spec.ts`.

- **Sales search keeps to the period (owner's decision, 2026-12-24):** a receipt number is found only inside the period chosen on the Sales screen (it opens on Today). For an older sale the user picks All time first. Kept on purpose, not a bug.
