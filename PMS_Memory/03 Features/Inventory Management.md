---
tags: [feature, inventory]
status: built
---

# Inventory Management

**Status: 🟢 built — the most complete non-catalog module.** Real backend (`InventoryController`) and real frontend (`features/inventory/inventory.component.ts` via `core/api/inventory.api.ts`), including stock adjust and stock transfer.

## What's actually implemented
- `GET /api/inventory` — paged list with search/category/status/**storeId** filters → `GetInventoryQuery`. `storeId` (2026-12-16) is optional: left out = every store; `Guid.Empty` → 400 `VALIDATION.INVALID`; an unknown or another tenant's store → 404 `STORE.NOT_FOUND` (inactive stores of the tenant are allowed). The dashboard's low-stock card uses it to follow its store picker. `status` = `in-stock`/`low`/`out` (or `All`/empty), applied on the server via `StockStatusCodes.WhereStatus` (it was accepted but ignored until 2026-10-30); anything else → 400 `VALIDATION.INVALID_OPTION`. Thresholds live once in `InventoryControl/Common/StockStatusCodes` (also used by the POS grid). Since 2026-12-18 the inventory screen sends search/category/status/store to the server and pages the table (50 rows, `PAGE_SIZES.inventory`); it no longer loads 200 rows and filters them on the client
- `GET /api/inventory/overview?storeId=` (2026-12-18) → `GetInventoryOverviewQuery`: the figures at the top of the inventory page, computed **in the database over all of the tenant's stock** (never from the paged table). `storeId` left out = every store; `Guid.Empty` → 400 `VALIDATION.INVALID`; unknown/other tenant's store → 404 `STORE.NOT_FOUND`. Returns:
  - `itemCount` (distinct variants in scope, never-stocked active ones included), `productCount`, `units` (positive on-hand only), `inStockCount`/`lowCount`/`outCount` (per stock row = item at a branch; under "all stores" an item low at two branches counts twice), `negativeCount`
  - `value` — cost value, retail value, potential profit, margin %, cost held in slow movers, count of items with no cost, top 5 by cost value. Only stock > 0 is valued. **`value` and the breakdowns' `costValue` are `null` for users who may not see costs** — today `CostVisible` is always true; RBAC (`catalog.cost.view`) flips it in one place
  - `slowMoverCount` — in-stock rows with no sale in 30 days (voided sales excluded). The "running out within 7 days" list (`runningOut*`) was removed 2026-12-18 on the owner's request, from the page and the API
  - `categories` and (all stores only) `stores` breakdowns: items, units, low, out, cost and retail value. Every active store is listed, empty ones with zeros
  - Constants: `InventoryOverviewRules` (`SalesWindowDays` 30, `TopListSize` 5); the page takes the window from the response (`salesWindowDays`). Cost is read as stored on the variant (`ProductVariant.CostPrice`)
- **Never-stocked items count (2026-12-18).** Stock rows are only created by an adjustment, a transfer, a receipt, a return or a void — creating a product makes none. So an item that was never received had no row: the Products page showed it at 0 (its `Sum` over no rows comes back 0) but the inventory list and every out-of-stock count skipped it (the user saw many items at 0 on Products and "2 out of stock" on Inventory; the old page also counted only its first 200 loaded rows). `InventoryControl/Common/StockPositions` now gives every stock row **plus a zero position for each active variant at each active store with no row** (one query, an anti-join on variant + store). `GET /api/inventory` and `/overview` both read it, so such an item lists at 0 as out of stock, `InventoryItemDto.Stocked = false` (`Id` = empty GUID, `LastUpdated` null; the row shows "Not stocked here yet", no Transfer and no reorder-point edit until stock is added — Adjust works and creates the row). The dashboard's out-of-stock alerts include them too. Not given positions: variants switched off (`IsActive = false`) and inactive stores
- `GET /api/inventory/stockable?storeId=&page=&pageSize=` — variants stockable at a given store, paged → `GetStockableVariantsQuery`
- `POST /api/inventory/adjust` — `AdjustStockCommand`, returns new on-hand quantity
- `POST /api/inventory/transfer` — `CreateStockTransferCommand`, returns transfer ID
- `GET /api/inventory/transfers?storeId=&page=&pageSize=` — paged transfer history with lines → `GetStockTransfersQuery` (`storeId` matches source **or** destination)
- `PUT /api/inventory/reorder-point` — `SetReorderPointCommand`, returns the new value; fails if the variant isn't stocked at that store
- `InventoryStock` uses **optimistic concurrency** (`xmin`) — see [[Database Schema]] §3
- The inventory table shows On hand but **hides Reserved and Available** (2026-12-16): until reservations exist they always read 0 / on hand. Both stay in the API (`InventoryItemDto.Reserved`/`Available`) for when hold/park lands
- **Inventory page (redesigned 2026-12-18):** a branch picker (one branch or all, kept in the address as `?store=`) drives both the figures and the table. Under it `features/inventory/overview/` shows 4 tiles (items "of N products", units, low, out — the low/out tiles toggle the table's status filter), the stock value panel (cost, retail, profit, margin bar, no-cost warning), "no sales in 30 days" with the top items by value, and breakdowns by category and by branch. The old "Stock items" tile (it counted stock rows, item × branch) is gone; "Items" counts distinct SKUs
- Frontend has Adjust / Transfer / Add-Item modals (per [[Implementation Status]] Phase 3.5), plus a Transfer History modal and a click-to-edit Reorder Point cell in the grid

## Data model
- `InventoryStock` — one row per (Tenant, Variant, Store); `QuantityOnHand`, `Reserved` (currently always 0 — will be populated once sales reserve stock), `ReorderPoint` (editable from the inventory grid; drives the `low` status)
- `InventoryAuditLog` — immutable log; `TransactionType` enum defines Sale/Return/Receipt/Adjustment/Transfer/Void. **Every type is produced now**: Adjustment, Transfer, Sale (checkout), Void, Return ([[Returns & Refunds]]) and **Receipt** (goods received against a purchase order, `ReferenceType = GoodsReceipt` — [[Purchasing & Suppliers]], 2026-11-07)
- `StockTransfers` + `StockTransferLines` — header/line for moving stock between stores

## Spec features not yet built
- Low-stock **alerts** / automated reorder recommendations — the threshold is now editable and drives the `low` badge, but nothing notifies or auto-suggests a reorder
- Bulk import/export (CSV/Excel)
- Barcode/QR generation for SKUs — **not built** (checked 2026-12-16): `BarcodeGeneratorService` exists only in the architecture docs; barcodes are typed in by hand on the variant (unique per tenant)
- Unit conversion (cases/packs → pieces)

## Business rules
- Explicit transaction required for stock adjustments (per [[Coding Rules & Conventions]])
- Concurrency conflict on `InventoryStock` update → reject and surface to the user rather than silently overwriting
- Every stock movement should produce an `InventoryAuditLog` row — this is the reconciliation trail; don't mutate `InventoryStock.QuantityOnHand` directly without one

## Localization
🟢 Fully localized and covered by `e2e/features.spec.ts` (add → adjust → transfer → history → reorder point, in Arabic with Arabic data) and `e2e/inventory-overview.spec.ts` (branch picker, figures vs. a 56-row paged table, low/out filters, phone width; Arabic and English):
- The overview's text is under `inventory.overview.*` (en + ar); every number uses `appNumber`/`money`/`appPercent`.
- Stock statuses `in-stock` / `low` / `out` and transfer statuses (`Completed`, …) are codes → `inventory.status.*`, `inventory.transferStatus.*`.
- Business-rule errors come back as `INVENTORY.*` codes (`NEGATIVE_STOCK`, `INSUFFICIENT_STOCK` with `available`/`requested`, `NOT_STOCKED`, …); the client-side over-transfer check uses the same `errors.INVENTORY.INSUFFICIENT_STOCK` text.
- The "Add to stock" default reason is pre-filled in the user's language (it's stored as data).
- Dates via `appDate`. For reorder alerts / bulk import (not built yet): alert text keys + import-error codes per row, and accept any-language product names in the file.

## Related
[[Database Schema]] · [[Backend Architecture]] · [[Core User Flows]] (Flow 4 — Stock Receiving) · [[Purchasing & Suppliers]] · [[Localization]] · [[Implementation Status]]

## Regression fixes (2026-12-22)

- **Regression B14 (2026-12-22):** Add item is a server search (`/api/inventory/stockable?search=`, one page of 20) like Adjust/Transfer, instead of a select of every unstocked item. The overview's slow-mover count uses NOT EXISTS too.
- **Regression B05 (2026-12-22):** adjustments, transfers (both branches, in id order), voids and purchase receipts lock the branch with `IBranchStockLock` (`SELECT … FOR NO KEY UPDATE` on `Stores`, the first step of the transaction) before reading stock; supplier invoices too.
- **Regression B04, B11, B14 (2026-12-23):** positions are one left-join pass; overview figures and the list count come from `StockPositionStats` (no item × branch pairs); second-half pages read from the end. Overview 3.4 s → 1 s, first/last page 0.8 → 0.2 s on 120,000 items × 6 branches; middle pages still ~1.5 s. Adjust/Transfer pickers and the dashboard alerts get faster with it.

- **Adjust / Transfer and Escape (2026-12-24, NEW-03):** the dialogs pick the first item themselves; that no longer counts as an unsaved change, so Escape or an outside click closes an untouched dialog. e2e `dialog-defaults.spec.ts`.
- **Second regression pass, B04 (2026-12-24):** the screen loads the table first, then the figures (4.8 s → 3.7 s on 120,000 items). The category and branch lists scroll inside their cards: with hundreds of categories they pushed the table 20,000 px down. e2e `big-shop-loading.spec.ts`.
