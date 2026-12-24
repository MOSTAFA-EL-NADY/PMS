# Purchasing

Buying stock from suppliers: the supplier list (with what each is owed, computed in SQL), purchase orders
(Draft → Ordered → PartiallyReceived → Received, or Closed short, or Cancelled), goods receipts against an
order, supplier invoices for goods already in hand (order + full receipt in one step, with optional new
selling prices and learned supplier item codes), invoice-file import matching, and payments to suppliers.
Every receipt puts the units into the order's branch with a `Receipt` audit row and moves each item's cost
to the weighted average of what was on hand and what arrived.

## Endpoints

Controllers: `PurchaseOrdersController` (`api/purchase-orders`) and `SuppliersController` (`api/suppliers`), both `[Authorize]`. Commands that record who did it take the user id from the token (401 `AUTH.INVALID_TOKEN` if missing).

| Method | Route | Request | Permission | Returns |
|---|---|---|---|---|
| GET | `/api/purchase-orders?search&status&supplierId&storeId&paymentStatus&owedOnly&sort&page&pageSize` | `GetPurchaseOrdersQuery` | `purchasing.manage` | `PagedResult<PurchaseOrderSummaryDto>` (newest first) |
| GET | `/api/purchase-orders/totals?search&supplierId&storeId` | `GetPurchaseOrderTotalsQuery` | `purchasing.manage` | `PurchaseOrderTotalsDto` (count per status) |
| GET | `/api/purchase-orders/variants?search&page&pageSize` | `GetPurchasableVariantsQuery` | `purchasing.manage` | `PagedResult<PurchasableVariantDto>` (active items with cost) |
| GET | `/api/purchase-orders/variants/lookup?code` | `LookupPurchasableVariantQuery` | `purchasing.manage` | `PurchasableVariantDto`, or 404 `PURCHASE.ITEM_NOT_FOUND` |
| POST | `/api/purchase-orders/invoices` | `RecordPurchaseInvoiceCommand` | `purchasing.manage` **and** `purchasing.receive` | `PurchaseOrderDto` |
| POST | `/api/purchase-orders/invoices/import/match` | `MatchInvoiceImportQuery` | `purchasing.manage` | `List<ImportRowMatchDto>` (one per row, in order; not paged, ≤ 1000 rows) |
| GET | `/api/purchase-orders/{id}` | `GetPurchaseOrderQuery` | `purchasing.manage` | `PurchaseOrderDto`, or 404 `PURCHASE.NOT_FOUND` |
| POST | `/api/purchase-orders` | `CreatePurchaseOrderCommand` | `purchasing.manage` | `PurchaseOrderDto` (Draft) |
| PUT | `/api/purchase-orders/{id}` | `UpdatePurchaseOrderCommand` | `purchasing.manage` | `PurchaseOrderDto` |
| POST | `/api/purchase-orders/{id}/submit` | `SubmitPurchaseOrderCommand` | `purchasing.manage` | `PurchaseOrderDto` (Ordered) |
| POST | `/api/purchase-orders/{id}/cancel` | `CancelPurchaseOrderCommand` | `purchasing.manage` | `PurchaseOrderDto` (Cancelled) |
| POST | `/api/purchase-orders/{id}/close` | `ClosePurchaseOrderCommand(Reason)` | `purchasing.manage` | `PurchaseOrderDto` (Closed) |
| POST | `/api/purchase-orders/{id}/payments` | `RecordPurchasePaymentCommand` | `purchasing.pay` | `PurchaseOrderDto` |
| POST | `/api/purchase-orders/{id}/payments/{paymentId}/remove` | `RemovePurchasePaymentCommand` | `purchasing.pay` | `PurchaseOrderDto` |
| POST | `/api/purchase-orders/{id}/receipts` | `ReceivePurchaseOrderCommand` | `purchasing.receive` | `PurchaseOrderDto` |
| GET | `/api/suppliers?search&isActive&owedOnly&page&pageSize` | `GetSuppliersQuery` | `purchasing.manage` | `PagedResult<SupplierDto>` (by name) |
| GET | `/api/suppliers/{id}` | `GetSupplierQuery` | `purchasing.manage` | `SupplierDto`, or 404 `SUPPLIER.NOT_FOUND` |
| POST | `/api/suppliers` | `CreateSupplierCommand` | `purchasing.manage` | `SupplierDto` |
| PUT | `/api/suppliers/{id}` | `UpdateSupplierCommand` | `purchasing.manage` | `SupplierDto` |
| PUT | `/api/suppliers/{id}/active` | `SetSupplierActiveCommand` | `purchasing.manage` | `SupplierDto` (deactivate instead of delete) |

**Sorting** (`sort`, "-" first for descending; before paging, over every row): `number`, `supplier`, `created`, `expected` (no date: last), `total`. Default: newest first. Anything else → 400 `VALIDATION.INVALID_OPTION`.

Default roles: Admin has all three keys; Manager has `purchasing.manage` and `purchasing.receive` but not `purchasing.pay`; Cashier has none.

## Use cases

- `GetPurchaseOrders` / `GetPurchaseOrderTotals` — share `Common/PurchaseOrderFilters` (supplier, store, search "PO-12" / a bare number / part of the supplier name), so the status tiles match the rows; payment filters in `Common/PurchasePaymentFilters`.
- `GetPurchaseOrder` — `Common/PurchaseOrderProjection.FindDtoAsync`, the one shape every write also returns (lines, receipts, payments, current barcode and selling price for shelf labels).
- `CreatePurchaseOrder` — explicit transaction: the draft plus the tenant's next PO number (`Tenants.LastPurchaseOrderNumber`, atomic `UPDATE … RETURNING`).
- `UpdatePurchaseOrder` — replaces a draft's header and lines (same variant = updated in place).
- `SubmitPurchaseOrder` — Draft → Ordered; re-checks that the supplier and store are still active.
- `CancelPurchaseOrder` — Draft or Ordered → Cancelled.
- `ClosePurchaseOrder` — PartiallyReceived → Closed, with a reason.
- `ReceivePurchaseOrder` — explicit transaction: idempotent on the client receipt id; the receipt and order update are saved first (the order's `xmin` UPDATE takes the row lock, so a concurrent receipt fails with 409), then `Common/ReceiptStockPosting` (cost averaging, stock in, audit rows), then save.
- `RecordPurchaseInvoice` — explicit transaction: idempotent on the client order id; new order + PO number, `ReceiveInFull`, stock posting, selling-price updates, learned supplier codes. A unique-index race (same invoice number or code at the same moment) is turned into 409 so the client retries with the same id.
- `MatchInvoiceImport` — read-only, three set queries whatever the row count.
- `LookupPurchasableVariant` / `GetPurchasableVariants` — item picker and scan lookup.
- `RecordPurchasePayment` — idempotent on the client payment id; one save; the order's `xmin` makes a concurrent overpay a 409.
- `RemovePurchasePayment` — marks a payment removed (kept in history) and lowers the paid total.
- `CreateSupplier` / `UpdateSupplier` / `SetSupplierActive` / `GetSupplier` / `GetSuppliers` — supplier CRUD; activity (`OrderCount`, `ReceivedTotal`, `Owed`) computed in SQL by `Common/SupplierProjection`, no stored counters.

## Tables

| Entity | Table | Read / written here | Keys and constraints that matter |
|---|---|---|---|
| `Supplier` | `Suppliers` | R/W | index `(TenantID, Name)`; case-insensitive unique on `lower("Name")` (raw SQL, migration `AddPurchasing`) |
| `SupplierItemCode` | `SupplierItemCodes` | R/W | unique `(TenantID, SupplierId, lower("Code"))` (raw SQL, migration `AddSupplierItemCodes`); cascades with its supplier or variant |
| `PurchaseOrder` | `PurchaseOrders` | R/W | unique `(TenantID, PoNumber)`; unique `(TenantID, SupplierId, SupplierInvoiceNumber)` where not null; CHECK totals ≥ 0; FKs to supplier, store, user **restrict**; **`xmin` concurrency token** |
| `PurchaseOrderLine` | `PurchaseOrderLines` | R/W | unique `(TenantID, PurchaseOrderId, VariantId)`; CHECK `QuantityOrdered > 0`, `0 ≤ QuantityReceived ≤ QuantityOrdered`, `UnitCost ≥ 0`; product name / SKU are snapshots |
| `GoodsReceipt` / `GoodsReceiptLine` | `GoodsReceipts` / `GoodsReceiptLines` | W | CHECK quantity > 0, costs and totals ≥ 0; FKs restrict (financial records) |
| `PurchaseOrderPayment` | `PurchaseOrderPayments` | R/W | CHECK `Amount > 0`; FKs restrict; `RemovedAt` / `RemovedByUserId` for removed payments |
| `InventoryStock` / `InventoryAuditLog` | same | W | stock in at the order's store (rows opened as needed), `Receipt` audit rows referencing `GoodsReceipt` |
| `ProductVariant` / `Product` | same | R/W | `CostPrice` (weighted average), `Products.BaseCost` for the primary variant, `SellingPrice` (invoice price updates) |
| `Store`, `Tenant`, `User` | same | R / W (`Tenants.LastPurchaseOrderNumber`) | |

## Business rules

| Rule | Error code | Where |
|---|---|---|
| Supplier and store required; ≥ 1 line, ≤ `PurchaseLimits.MaxLinesPerOrder` (500); each item once; quantity 1..`MaxLineQuantity` (100 000); unit cost ≥ 0 at price scale | `PURCHASE.NO_LINES` / `PURCHASE.DUPLICATE_VARIANT` / `VALIDATION.*` | `Common/PurchaseOrderRules` (validators) |
| Supplier exists and is active | 404 `SUPPLIER.NOT_FOUND` / `SUPPLIER.INACTIVE` | `PurchasingGuards.EnsureActiveSupplierAsync` (create, update, submit, invoice, import) |
| Delivery store exists and is active | `PURCHASE.STORE_INACTIVE` | `PurchasingGuards.EnsureActiveStoreAsync` (create, update, submit, receive, invoice) |
| Every line names an active item of the tenant | `PURCHASE.VARIANT_NOT_FOUND` (`variantId`) | `PurchasingGuards.ResolveLinesAsync` |
| Only a draft can be edited | `PURCHASE.NOT_EDITABLE` (`status`) | `UpdatePurchaseOrderCommandHandler`, `PurchaseOrder.SetDetails/SetLines` |
| Status transitions: submit from Draft; cancel from Draft/Ordered; close from PartiallyReceived; receive from Ordered/PartiallyReceived | `PURCHASE.INVALID_STATUS` (`status`) | `PurchaseOrder` (domain) |
| Cancel refused while money is paid on it | `PURCHASE.HAS_PAYMENTS` (`paid`) | `PurchaseOrder.Cancel` |
| Closing short needs a reason (≤ `FieldLengths.CloseReason`) | `PURCHASE.CLOSE_REASON_REQUIRED` | validator and `PurchaseOrder.Close` |
| Receipt: ≥ 1 line, each order line once, quantity > 0, cost ≥ 0 | `PURCHASE.NO_LINES` / `PURCHASE.DUPLICATE_LINE` / `VALIDATION.*` | `ReceivePurchaseOrderCommandValidator` |
| Receipt line must belong to the order; can't receive more than is still to come | `PURCHASE.LINE_NOT_ON_ORDER` / `PURCHASE.OVER_RECEIPT` (`sku`, `ordered`, `received`, `requested`) | `PurchaseOrder.Receive` |
| A received cost different from the ordered cost needs a note | `PURCHASE.NOTE_REQUIRED` (`sku`) | `PurchaseOrder.Receive` |
| Two receipts or payments on one order at once | 409 `COMMON.CONCURRENCY_CONFLICT` | `xmin` on `PurchaseOrders` |
| A supplier invoice number is recorded once per supplier | `PURCHASE.INVOICE_NUMBER_TAKEN` (`number`); a race → 409 | `RecordPurchaseInvoiceCommandHandler` + unique index |
| Invoice price updates: each item once, > 0, only items on the invoice | `PURCHASE.DUPLICATE_PRICE_UPDATE` / `PURCHASE.PRICE_UPDATE_INVALID` / `PURCHASE.PRICE_UPDATE_NOT_ON_INVOICE` | `RecordPurchaseInvoiceCommandValidator` |
| Learned supplier codes: only items on the invoice, no code twice (case-insensitive) | `PURCHASE.SUPPLIER_CODE_NOT_ON_INVOICE` / `PURCHASE.DUPLICATE_SUPPLIER_CODE` | `RecordPurchaseInvoiceCommandValidator` |
| Import: ≤ `MaxImportRows` (1000) rows; every row has a supplier code, barcode or SKU | `PURCHASE.IMPORT_TOO_MANY_ROWS` (`max`) / `PURCHASE.IMPORT_ROW_NO_CODE` (`row`) | `MatchInvoiceImportQueryValidator` |
| Payment > 0 at money scale; only on Ordered/PartiallyReceived/Received/Closed; never more than what is left | `VALIDATION.*` / `PURCHASE.NOT_PAYABLE` / `PURCHASE.PAYMENT_EXCEEDS_REMAINING` (`remaining`, `amount`) | validator / `PurchaseOrder.RecordPayment` |
| Payment date can't be after today at the order's branch (its time zone) | `PURCHASE.PAYMENT_DATE_IN_FUTURE` | `RecordPurchasePaymentCommandHandler` (`IBusinessTimeZones`) |
| Removing a payment: it must be on the order and not already removed | `PURCHASE.PAYMENT_NOT_FOUND` / `PURCHASE.PAYMENT_ALREADY_REMOVED` | `PurchaseOrder.RemovePayment` |
| Status / payment-status filters must be known codes (enum names, not numbers) | `PURCHASE.INVALID_STATUS_FILTER` / `PURCHASE.INVALID_PAYMENT_STATUS_FILTER` | `GetPurchaseOrdersQueryValidator` |
| Supplier name unique per tenant ignoring case; email valid if given | `SUPPLIER.NAME_TAKEN` (`name`) / `VALIDATION.EMAIL` | `SupplierRules` (handler / validator) |
| Suppliers are deactivated, never deleted; deactivated ones stay on old orders but get no new ones | `SUPPLIER.INACTIVE` | `SetSupplierActive` + guards |
- **New selling price** (2026-12-21): a price chosen on a supplier invoice for a product's primary variant also sets the product's own price (`Products.BasePrice`), as the cost averaging sets `BaseCost`.
- **At the same moment** (2026-12-22): a receipt locks its branch before it posts stock (B05). Where: `ReceiptStockPosting`, `IBranchStockLock`.
- **At the same moment** (2026-12-22): the same receipt or payment sent twice at the same moment is saved once; both get the order (B08). Where: `UniqueRaces.OrExistingAsync`.
- **At the same moment** (2026-12-22): two suppliers saved with one name at the same moment: the second is told the name (B13). `SUPPLIER.NAME_TAKEN`. Where: `UniqueRaces.SaveCheckingAsync`.

## Calculations

| Figure | Formula |
|---|---|
| Line total | `MoneyMath.Round(QuantityOrdered × UnitCost)` |
| `OrderedTotal` | Σ line totals (recomputed on every `SetLines`) |
| Receipt line total / `Total` | `MoneyMath.Round(Quantity × UnitCost)`; receipt total = Σ lines; `ReceivedTotal += receipt.Total` |
| Status after a receipt | `Received` when every line's `Remaining = QuantityOrdered − QuantityReceived` is 0, else `PartiallyReceived` |
| `AmountToPay` | `OrderedTotal` while Ordered/PartiallyReceived; `ReceivedTotal` once Received/Closed; 0 for Draft/Cancelled (`PurchaseOrder.AmountToPayOf`, restated in SQL by `PurchasePaymentFilters` and `SupplierProjection` — keep them in step) |
| `Remaining` | `AmountToPay − PaidTotal` (negative = overpaid) |
| `PaymentStatus` | null if not payable; `Overpaid` if paid > to pay; `Paid` if equal; `Unpaid` if paid = 0; else `PartiallyPaid` |
| Supplier `Owed` | Σ over its payable orders of (`AmountToPay − PaidTotal`); `OrderCount` = orders not Draft/Cancelled; `ReceivedTotal` = Σ `ReceivedTotal` |
| **Weighted-average cost** (`Domain/Common/WeightedAverageCost.Blend`, applied by `Common/Inventory/InventoryCostAveraging` before the stock rows change) | `onHand ≤ 0 → costIn`; else `round((onHand × currentCost + qtyIn × costIn) / (onHand + qtyIn), PriceScale)`. `onHand` is the item's total over **all** branches; several inflows of one item in one receipt blend in order. A primary variant copies the result to `Products.BaseCost`. Sales snapshot `SalesOrderLines.UnitCost`, so past profit never changes. |
| Import match order | supplier code (this supplier only, case-insensitive) → barcode (exact) → SKU (case-insensitive); an active item wins over an inactive one; else `Inactive` or `NotFound` |
| Lookup | exact barcode or case-insensitive SKU among active items; a barcode match wins |

## Related

- Vault: [Purchasing & Suppliers](<../../../../../PMS_Memory/03 Features/Purchasing & Suppliers.md>)
- Plans: [rbac-plan](../../../../../docs/rbac-plan.md), [PMS_Unimplemented_Features](../../../../../docs/PMS_Unimplemented_Features.md) (phase 4 e-invoice JSON, phase 5 OCR)
- Tests: `tests/PMS.Api.IntegrationTests/PurchasingTests.cs`, `PurchaseInvoiceTests.cs`, `PurchaseInvoiceImportTests.cs`; `tests/PMS.Application.UnitTests/Domain/PurchaseOrderTests.cs`, `PurchasePaymentTests.cs`, `WeightedAverageCostTests.cs`
