---
tags: [feature, purchasing, suppliers]
status: done
---

# Purchasing & Suppliers

**Status: 🟢 built 2026-11-07 (branch `feature/purchasing-suppliers`)** — suppliers, purchase orders and receiving against a PO, on the real API, localized (EN/AR), covered by unit, integration and e2e tests. **Not built:** receiving without a PO ("manual receipt"), printed/emailed POs, vendor catalog sync, supplier returns, landed costs, supplier performance metrics, permissions.

## What it does
- **Suppliers** (`/suppliers`): paged list with search (name, contact, email, phone — any language) and an active/inactive filter; add/edit dialog; activate/deactivate. No hard delete: a deactivated supplier stays on its orders but can't get new ones. Name is unique per tenant **ignoring case**. The list shows each supplier's order count (drafts and cancelled excluded) and the cost of everything received, computed in SQL (no stored counters). The mock's rating and category columns were dropped.
- **Purchase orders** (`/purchases`, `/purchases/new`, `/purchases/:id`, `/purchases/:id/edit`): status tiles (also the status filter), search ("PO-12", a number or the supplier name), supplier and store filters, paged list. The editor picks items by name/SKU/barcode and pre-fills each line's cost from the variant's `CostPrice`; "Save draft" or "Save and order". The detail page shows ordered/received/remaining per line, receipt history, and the actions the status allows.
- **Receiving**: a dialog per delivery; quantities default to what's left, costs to the ordered cost. One transaction: receipt + lines, the order's received quantities/total/status, stock into the **order's store** (opening a stock row if the store never had the item), one `Receipt` audit row per item (`ReferenceType = GoodsReceipt`), and `ProductVariants.CostPrice` set to the cost just received.

## Rules
- Life cycle: `Draft` (editable) → `Ordered` (lines locked) → `PartiallyReceived` → `Received` (automatic once every line is complete). `Closed` = partially received and the rest won't come (reason required). `Cancelled` = Draft or Ordered with nothing received.
- **Over-receipt is refused** (`PURCHASE.OVER_RECEIPT`) — extra units go in through a stock adjustment.
- **Note rule (deliberate change from the original spec):** a note is required only when a received **cost differs** from the ordered cost (`PURCHASE.NOTE_REQUIRED`) and a **reason** when closing short. Partial deliveries on their own need no note — the spec's "comment whenever actual ≠ expected" would make the normal case a chore.
- **Cost rule:** last received cost becomes `CostPrice`. `GoodsReceiptLines.UnitCost` keeps the history and is never overwritten.
- PO numbers are **sequential per tenant** (`Tenants.LastPurchaseOrderNumber`, same atomic `UPDATE … RETURNING` as receipt numbers), shown as `PO-12`.
- Idempotent receipts: the client sends the receipt id; resending it returns the order unchanged.
- Concurrency: `xmin` on `PurchaseOrders`. The receive handler saves the order update **first** inside its transaction so a concurrent receipt waits on the row lock and gets **409** — instead of racing to insert the same new `InventoryStock` row (a unique-index violation → 500). Found by `ConcurrentReceipts_NeverOverReceive`.
- Inactive suppliers/stores: refused on create, edit and submit (`SUPPLIER.INACTIVE`, `PURCHASE.STORE_INACTIVE`); receiving also needs the store active.
- Permissions: none yet — any signed-in user can create, send, receive, close and cancel (as with void and returns).

## Endpoints
- `GET /api/suppliers?search&isActive&page&pageSize`, `GET /api/suppliers/{id}`, `POST /api/suppliers`, `PUT /api/suppliers/{id}`, `PUT /api/suppliers/{id}/active` `{ isActive }`
- `GET /api/purchase-orders?search&status&supplierId&storeId&page&pageSize`, `GET /api/purchase-orders/totals` (count per status, same filters minus status), `GET /api/purchase-orders/variants?search` (item picker with `costPrice`), `GET /api/purchase-orders/{id}`
- `POST /api/purchase-orders` (draft), `PUT /api/purchase-orders/{id}` (draft only), `POST …/{id}/submit`, `POST …/{id}/cancel`, `POST …/{id}/close` `{ reason }`, `POST …/{id}/receipts` `{ id, note?, lines: [{ lineId, quantity, unitCost }] }`

Application: `Features/Purchasing/` — CreateSupplier, UpdateSupplier, SetSupplierActive, GetSuppliers, GetSupplier, CreatePurchaseOrder, UpdatePurchaseOrder, SubmitPurchaseOrder, CancelPurchaseOrder, ClosePurchaseOrder, ReceivePurchaseOrder, GetPurchaseOrders, GetPurchaseOrderTotals, GetPurchaseOrder, GetPurchasableVariants; `Common/` holds the projection, filters, guards, status codes and `PurchaseLimits`. Domain rules live in `PurchaseOrder` (`SetDetails/SetLines/Submit/Cancel/Close/Receive`).

## Data model (migration `AddPurchasing`)
See [[Database Schema]] §7 — `Suppliers`, `PurchaseOrders`, `PurchaseOrderLines`, `GoodsReceipts`, `GoodsReceiptLines`, `Tenants.LastPurchaseOrderNumber`.

## Localization
- Status codes are the enum names → `purchases.status.*` (`Draft`, `Ordered`, `PartiallyReceived`, `Received`, `Closed`, `Cancelled`; the mock's `Pending`/`Partial` keys are gone). Supplier status uses `common.active`/`inactive`.
- Namespaces: `purchases.*` (incl. `editor`, `detail`, `receive`, `closeDialog`, `submitDialog`, `cancelDialog`), `suppliers.*` (incl. `form`). Errors: `SUPPLIER.*`, `PURCHASE.*`.
- Supplier names, contacts, notes, receipt notes and close reasons are data, any language; phone/email render LTR. PO numbers show as `PO-12` in both languages.
- Unit costs keep up to 4 decimals → new `unitMoney` pipe (`LocaleFormatService.unitMoney`); totals via `money`; expected dates are calendar dates (`yyyy-MM-dd`) turned into local dates (`localDate`) so they never shift a day.

## Tests
- Unit: `PurchaseOrderTests` (11) — draft editing, status flow, partial → received, over-receipt, foreign line, note rule, close/cancel rules.
- Integration: `PurchasingTests` (13, PostgreSQL) — supplier CRUD with Arabic data, case-insensitive names per tenant, validation codes, numbering and draft editing, partial receipts (stock, audit, cost price, supplier totals), over-receipt rollback, idempotent receipts, concurrent receipts (one wins, others 409/400), close/cancel, inactive supplier/store and bad lines, tenant isolation, list/search/status counts, item picker.
- e2e: localization audit covers `/suppliers` (+ add dialog), `/purchases/new`, PO detail, receive dialog (incl. the note-required state), close dialog and the list; `features.spec.ts` runs an Arabic supplier → PO → partial receipt → stock check.

## Related
[[Inventory Management]] · [[Product Catalog]] (cost/price resolution) · [[Database Schema]] §7 · [[Localization]] · [[Implementation Status]]
