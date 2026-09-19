---
tags: [feature, inventory]
status: built
---

# Inventory Management

**Status: 🟢 built — the most complete non-catalog module.** Real backend (`InventoryController`) and real frontend (`features/inventory/inventory.component.ts` via `core/api/inventory.api.ts`), including stock adjust and stock transfer.

## What's actually implemented
- `GET /api/inventory` — paged list with search/category/status filters → `GetInventoryQuery`
- `GET /api/inventory/stockable?storeId=` — variants stockable at a given store → `GetStockableVariantsQuery`
- `POST /api/inventory/adjust` — `AdjustStockCommand`, returns new on-hand quantity
- `POST /api/inventory/transfer` — `CreateStockTransferCommand`, returns transfer ID
- `GET /api/inventory/transfers?storeId=&page=&pageSize=` — paged transfer history with lines → `GetStockTransfersQuery` (`storeId` matches source **or** destination)
- `PUT /api/inventory/reorder-point` — `SetReorderPointCommand`, returns the new value; fails if the variant isn't stocked at that store
- `InventoryStock` uses **optimistic concurrency** (`xmin`) — see [[Database Schema]] §3
- Frontend has Adjust / Transfer / Add-Item modals (per [[Implementation Status]] Phase 3.5), plus a Transfer History modal and a click-to-edit Reorder Point cell in the grid

## Data model
- `InventoryStock` — one row per (Tenant, Variant, Store); `QuantityOnHand`, `Reserved` (currently always 0 — will be populated once sales reserve stock), `ReorderPoint` (editable from the inventory grid; drives the `low` status)
- `InventoryAuditLog` — immutable log; `TransactionType` enum defines Sale/Return/Receipt/Adjustment/Transfer, but **only Adjustment and Transfer entries are actually produced today** — Sale/Return/Receipt entries wait on [[POS & Checkout]], [[Returns & Refunds]], and [[Purchasing & Suppliers]] respectively
- `StockTransfers` + `StockTransferLines` — header/line for moving stock between stores

## Spec features not yet built
- Low-stock **alerts** / automated reorder recommendations — the threshold is now editable and drives the `low` badge, but nothing notifies or auto-suggests a reorder
- Bulk import/export (CSV/Excel)
- Barcode/QR generation for SKUs (`BarcodeGeneratorService` is described in the architecture docs; verify it exists before relying on it)
- Unit conversion (cases/packs → pieces)

## Business rules
- Explicit transaction required for stock adjustments (per [[Coding Rules & Conventions]])
- Concurrency conflict on `InventoryStock` update → reject and surface to the user rather than silently overwriting
- Every stock movement should produce an `InventoryAuditLog` row — this is the reconciliation trail; don't mutate `InventoryStock.QuantityOnHand` directly without one

## Related
[[Database Schema]] · [[Backend Architecture]] · [[Core User Flows]] (Flow 4 — Stock Receiving) · [[Purchasing & Suppliers]] · [[Implementation Status]]
