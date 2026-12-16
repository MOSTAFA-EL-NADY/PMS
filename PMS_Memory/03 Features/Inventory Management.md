---
tags: [feature, inventory]
status: built
---

# Inventory Management

**Status: 🟢 built — the most complete non-catalog module.** Real backend (`InventoryController`) and real frontend (`features/inventory/inventory.component.ts` via `core/api/inventory.api.ts`), including stock adjust and stock transfer.

## What's actually implemented
- `GET /api/inventory` — paged list with search/category/status/**storeId** filters → `GetInventoryQuery`. `storeId` (2026-12-16) is optional: left out = every store; `Guid.Empty` → 400 `VALIDATION.INVALID`; an unknown or another tenant's store → 404 `STORE.NOT_FOUND` (inactive stores of the tenant are allowed). The dashboard's low-stock card uses it to follow its store picker. `status` = `in-stock`/`low`/`out` (or `All`/empty), applied on the server via `StockStatusCodes.WhereStatus` (it was accepted but ignored until 2026-10-30); anything else → 400 `VALIDATION.INVALID_OPTION`. Thresholds live once in `InventoryControl/Common/StockStatusCodes` (also used by the POS grid). The inventory screen still filters its loaded rows client-side
- `GET /api/inventory/stockable?storeId=&page=&pageSize=` — variants stockable at a given store, paged → `GetStockableVariantsQuery`
- `POST /api/inventory/adjust` — `AdjustStockCommand`, returns new on-hand quantity
- `POST /api/inventory/transfer` — `CreateStockTransferCommand`, returns transfer ID
- `GET /api/inventory/transfers?storeId=&page=&pageSize=` — paged transfer history with lines → `GetStockTransfersQuery` (`storeId` matches source **or** destination)
- `PUT /api/inventory/reorder-point` — `SetReorderPointCommand`, returns the new value; fails if the variant isn't stocked at that store
- `InventoryStock` uses **optimistic concurrency** (`xmin`) — see [[Database Schema]] §3
- The inventory table shows On hand but **hides Reserved and Available** (2026-12-16): until reservations exist they always read 0 / on hand. Both stay in the API (`InventoryItemDto.Reserved`/`Available`) for when hold/park lands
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
🟢 Fully localized and covered by `e2e/features.spec.ts` (add → adjust → transfer → history → reorder point, in Arabic with Arabic data):
- Stock statuses `in-stock` / `low` / `out` and transfer statuses (`Completed`, …) are codes → `inventory.status.*`, `inventory.transferStatus.*`.
- Business-rule errors come back as `INVENTORY.*` codes (`NEGATIVE_STOCK`, `INSUFFICIENT_STOCK` with `available`/`requested`, `NOT_STOCKED`, …); the client-side over-transfer check uses the same `errors.INVENTORY.INSUFFICIENT_STOCK` text.
- The "Add to stock" default reason is pre-filled in the user's language (it's stored as data).
- Dates via `appDate`. For reorder alerts / bulk import (not built yet): alert text keys + import-error codes per row, and accept any-language product names in the file.

## Related
[[Database Schema]] · [[Backend Architecture]] · [[Core User Flows]] (Flow 4 — Stock Receiving) · [[Purchasing & Suppliers]] · [[Localization]] · [[Implementation Status]]
