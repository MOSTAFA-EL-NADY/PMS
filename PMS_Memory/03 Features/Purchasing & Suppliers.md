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

## Purchase invoice — goods received without a PO (2026-12-17, branch `feature/purchase-invoice`)
Phase 1 of the "enter the supplier's invoice" plan. For goods already in hand, the user enters the supplier's invoice instead of ordering first.
- **Screen:** `/purchases/invoice` (the PO editor in invoice mode, route data `mode: 'invoice'`). The primary button on `/purchases` is now **Purchase invoice**, with **New PO** beside it. The screen has a supplier, a store, the **supplier's invoice number** (optional) and notes, and the lines.
- **Telling the two apart:** the two screens share most of the form. Each button on the list has a line under it saying when to use it (`purchases.newHint`, `purchases.invoice.newHint`), which is also the link's accessible description. The invoice screen opens with a green notice (`role=note`) saying the goods go into stock at the chosen store on save (`purchases.invoice.noticeTitle`, param `store`). The PO editor has no such notice.
- **Saving:** **Save and receive** asks first. One transaction then creates the order and sends and receives it in full: stock goes in, a `Receipt` audit row is written, the last cost becomes `CostPrice`, and the total is owed to the supplier. The detail page shows the invoice number. From there the order is an ordinary Received PO, so it can be paid.
- **Scanning (invoice and PO editor):** the scan box takes a barcode, or a SKU in any case, then Enter. A known item adds a line at its last cost, or one more unit of an existing line. A code no item has opens **New item**: name, category (a new category can be added inline), selling price, this purchase's cost, and barcode/SKU prefilled with the code. It creates the product through `POST /api/product` and puts it on the invoice. The scan box gets the focus back after each scan, and an `aria-live` line reads out what was added.
- **Rules:**
  - The invoice number is unique **per supplier**: same supplier → `PURCHASE.INVOICE_NUMBER_TAKEN` (param `number`); another supplier may print the same number. It is trimmed, and blank means none.
  - Resending the same client `id` records once.
  - Quantities are whole numbers. There is no purchase tax; totals are recorded as entered.
  - Creating an item from a scan needs the same rights as adding a product, which today means any signed-in user.
- **Endpoints:**
  - `POST /api/purchase-orders/invoices` with `{ id?, supplierId, storeId, supplierInvoiceNumber?, notes?, lines }` → `PurchaseOrderDto` (Received).
  - `GET /api/purchase-orders/variants/lookup?code=` → `PurchasableVariantDto`; the barcode match wins; an inactive item, another tenant's item or no match → 404 `PURCHASE.ITEM_NOT_FOUND` (param `code`).
- **Code:**
  - Slices `RecordPurchaseInvoice`, `LookupPurchasableVariant`.
  - The stock-in / audit / last-cost posting moved into `Common/ReceiptStockPosting`, shared with `ReceivePurchaseOrder`.
  - Domain `PurchaseOrder.ReceiveInFull`.
  - Line rules shared via `PurchaseOrderRules.ValidateLines` + `IPurchaseLinesRequest`.
- **Data:** `PurchaseOrders.SupplierInvoiceNumber` `varchar(50)` null, with a filtered unique index `(TenantID, SupplierId, SupplierInvoiceNumber)` where the number is not null (migration `AddSupplierInvoiceNumber`).
- **Next phases (planned, not built):**
  - 2: price-update suggestion, shelf labels, an internal EAN-13 generator.
  - 3: Excel/CSV import with a review screen and supplier item codes.
  - 4: ETA e-invoice JSON import.
  - 5: OCR (deferred).
- **Tests:**
  - Unit: +2 `PurchaseOrderTests`.
  - Integration: `PurchaseInvoiceTests` (7) covers the full receive, the per-supplier uniqueness, retry, coded refusals with stock unchanged, lookup, an item created from a scan and invoiced, and tenant isolation.
  - e2e: `purchase-invoice.spec.ts` (ar/en × desktop/phone), plus the invoice screen, new-item dialog and confirmation in the localization audit.
  - Screenshots: `docs/ui-review/purchase-invoice/`.

## Paying suppliers (2026-11-07, branch `feature/po-payments`)
Deliberately simple: it tracks numbers only — what was paid to each supplier and what is still owed. No payment methods, references or statement page.
- **On a PO** (detail page, "Payment" card): record any number of payments (amount, date, optional note); **Pay the remaining X** fills in the whole rest; each payment can be **removed** if entered by mistake (it stays in the history, struck through, with who removed it and when).
- **Amount to pay** = the order total while goods are still coming (Ordered, PartiallyReceived); what actually arrived once the order is Received or Closed — an order closed short is only owed for what came. Drafts and cancelled orders aren't paid (`PURCHASE.NOT_PAYABLE`).
- **Remaining** = amount to pay − paid. A payment can't exceed what's left (`PURCHASE.PAYMENT_EXCEEDS_REMAINING`, param `remaining`); a payment date can't be in the future (1 day of slack for time zones).
- **Payment status** (derived, never stored): `Unpaid`, `PartiallyPaid`, `Paid`, `Overpaid`. **Overpaid** can't come from a payment — only from paying in full and then receiving goods cheaper than ordered, or closing short after paying; the supplier then owes the difference (shown as "credit").
- An order with payments can't be cancelled (`PURCHASE.HAS_PAYMENTS`) — remove them first.
- **Suppliers list:** an **Owed** column (sum of remaining over sent, not cancelled orders; negative = credit) linking to `/purchases?supplierId=…&owedOnly=true`, and an "Owed only" filter. **PO list:** Paid / Remaining / payment-status columns and a payment filter (any status code, or "still to pay").
- Concurrency: `PaidTotal` lives on the PO row (xmin) — two people paying the same remainder at once: one wins, the other gets 409. Resending a payment with the same client id records it once.
- Endpoints: `POST /api/purchase-orders/{id}/payments` `{ id, amount, paidOn?, note? }`, `POST /api/purchase-orders/{id}/payments/{paymentId}/remove`; `GET /api/purchase-orders?paymentStatus=&owedOnly=`; `GET /api/suppliers?owedOnly=`. Use cases `RecordPurchasePayment`, `RemovePurchasePayment`; SQL filters in `Common/PurchasePaymentFilters` restate `PurchaseOrder.AmountToPayOf` — keep them in step.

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
- Payments: unit `PurchasePaymentTests` (7) — partial → paid, the cap, drafts/cancelled, closed short, overpaid after cheaper goods, removing, cancel blocked; integration (5 more in `PurchasingTests`) — paid/remaining on the order and supplier "owed" across orders, codes, closed short, idempotent + concurrent payments, filters and tenant isolation; e2e — the audit covers the payment card, dialog (with an error), history and remove dialog; `features.spec.ts` pays part, follows the supplier's Owed link, pays the rest.
- Unit: `PurchaseOrderTests` (11) — draft editing, status flow, partial → received, over-receipt, foreign line, note rule, close/cancel rules.
- Integration: `PurchasingTests` (13, PostgreSQL) — supplier CRUD with Arabic data, case-insensitive names per tenant, validation codes, numbering and draft editing, partial receipts (stock, audit, cost price, supplier totals), over-receipt rollback, idempotent receipts, concurrent receipts (one wins, others 409/400), close/cancel, inactive supplier/store and bad lines, tenant isolation, list/search/status counts, item picker.
- e2e: localization audit covers `/suppliers` (+ add dialog), `/purchases/new`, PO detail, receive dialog (incl. the note-required state), close dialog and the list; `features.spec.ts` runs an Arabic supplier → PO → partial receipt → stock check.

## Related
[[Inventory Management]] · [[Product Catalog]] (cost/price resolution) · [[Database Schema]] §7 · [[Localization]] · [[Implementation Status]]

## Reports
Supplier reports (2026-11-21) read this data: the **Suppliers** tab on `/reports` shows per supplier what was received and paid in a period, what is owed now and its age since delivery, delivery time and on-time share, and cost changes between deliveries — see [[Reports & Analytics]].
