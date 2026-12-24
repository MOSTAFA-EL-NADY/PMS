# SalesAndPos

The till and its sales. Finds items to sell (grid search and barcode/SKU scan at one branch), checks out a cart (server-side pricing with promotions and manual discounts, tax, split tender, pay-later), records sales rung up offline, lists and shows sales, voids a sale, collects the rest of a sale paid in part, and clears the review flag on offline sales. It also owns the till rules: the default tax rate, the manual discount limit, and which payment methods are on (Settings → Taxes / Discounts / Payment methods). Returns against a sale are in `Returns`.

## Endpoints

| Method | Route | Request | Permission | Returns |
|---|---|---|---|---|
| GET | `/api/pos/items/scan?storeId&code` | `ScanPosItemQuery` | `pos.sell` | `PosItemDto`; 404 `POS.ITEM_NOT_FOUND` |
| GET | `/api/pos/items?storeId&search&category&page&pageSize&inStockOnly` | `SearchPosItemsQuery` | `pos.sell` | `PagedResult<PosItemDto>` (page size default 60) |
| GET | `/api/pos/items/snapshot?storeId&changedSince&cursor&limit` | `GetPosItemsSnapshotQuery` | `pos.sell` | `PosItemsSnapshotPageDto` — the till's offline copy in bulk pages (up to 5,000, by variant id, `next` cursor, `asOf` server time). Without `changedSince`: every sellable item, sold-out ones too. A refresh looks `SaleLimits.SnapshotOverlapMinutes` (5) before `changedSince`, so a save still running when the last copy was read is not missed. With it: only items whose variant, product, category, attribute values, picture or stock at that store changed since then, plus `removedIds` (no longer sellable). 400 `COMMON.INVALID_CURSOR`; warehouse 400 `STORE.WAREHOUSE_CANNOT_SELL` |
| POST | `/api/pos/checkout` | `CheckoutCommand` | `pos.sell` | `SalesOrderDto` |
| POST | `/api/pos/sync` | `SyncOfflineSalesCommand` | `pos.sell` | `SyncOfflineSalesResultDto` (one result per sale: `synced` / `duplicate` / `rejected`) |
| GET | `/api/pos/orders?storeId&status&from&to&search&customerId&needsReview&paymentStatus&sort&page&pageSize` | `GetSalesOrdersQuery` | any of `pos.sell`, `sales.view.all`, `reports.sales` | `PagedResult<SalesOrderSummaryDto>` |
| GET | `/api/pos/orders/{id}` | `GetSalesOrderQuery` | any of `pos.sell`, `sales.view.all`, `returns.create`, `reports.sales` | `SalesOrderDto`; 404 `SALE.NOT_FOUND` |
| POST | `/api/pos/orders/{id}/void` | `VoidSaleCommand` | `sales.void` | `SalesOrderDto` |
| POST | `/api/pos/orders/{id}/collect` | `CollectSaleBalanceCommand` | `sales.collect` | `SalesOrderDto` |
| POST | `/api/pos/orders/{id}/reviewed` | `MarkSaleReviewedCommand` | `sales.void` | `SalesOrderDto` |
| GET | `/api/pos/settings` | `GetPosSettingsQuery` | any of `pos.sell`, `settings.manage` | `PosSettingsDto` |
| PUT | `/api/pos/settings` | `UpdatePosSettingsCommand(UpdatePosSettingsRequest)` | `settings.manage` | `PosSettingsDto`; the request holds `MaxManualDiscountPercent` only (card and wallet go through `payment-methods`, 2026-12-21) |
| PUT | `/api/pos/settings/payment-methods` | `UpdatePaymentMethodsCommand` | `settings.manage` | `PosSettingsDto` |
| GET | `/api/tax-rate/default` | `GetDefaultTaxRateQuery` | `AnyAuthenticatedUser` | `TaxRateDto` or `null` (untaxed) |
| PUT | `/api/tax-rate/default` | `SetDefaultTaxRateCommand` | `settings.manage` | `TaxRateDto` |

**Sorting** (`sort`, "-" first for descending; before paging, over every row): `number`, `time`, `cashier`, `total`. Default: newest first. Anything else → 400 `VALIDATION.INVALID_OPTION`.

Checkout, sync, collect, void and reviewed take the acting user from the token (401 `AUTH.INVALID_TOKEN` without one). A concurrency loss (`xmin`) answers 409 `COMMON.CONCURRENCY_CONFLICT`.

## Use cases

- **ScanPosItem** — exact barcode or case-insensitive SKU among sellable items (active variant of an active, published product); a barcode match wins. Finds sold-out items too (the till then says out of stock). Cost only with `catalog.cost.view`.
- **SearchPosItems** — paged grid by name/SKU/barcode and category name, ordered by product name, primary variant, SKU. `inStockOnly=true` (default) keeps items with stock > 0 at that branch, filtered in SQL before paging; `false` is the offline copy.
- **Checkout** — idempotent on the client's order `id`. Checks rights and settings, then **one explicit transaction**: loads sellable variants, the default tax rate and stock rows; checks stock per item; adds lines (snapshot of name, SKU, price, tax %, `UnitCost`); removes stock with a `Sale` audit row per line (`InventoryStock` `xmin` → 409 if two tills sell the last unit); prices with `PricingEngine` (running promotions + manual discounts); adds payments; allocates the store's next receipt number; spends and earns loyalty points.
- **SyncOfflineSales** — up to 100 sales per call, oldest first, **each in its own transaction**. Nothing is re-priced: device prices, discounts, tax and time are kept; inactive stores/items/users are fine; stock may go negative (shortfall SKUs reported). Known ids → `duplicate`. Unknown store/item/cashier or payments that don't add up → `rejected` with a coded error (the device keeps it). An unknown customer is dropped with warning `CUSTOMER.NOT_FOUND`. What the cashier wasn't allowed to do is recorded and flagged (`NeedsReview`, `SaleReviewReasons`).
- **GetSalesOrders** — newest first; filters by store, status, UTC period, customer, needs-review, payment status (`Paid` / `PartiallyPaid`; voided has neither). Search: `#42` = receipt 42 only; a bare number = receipt number or product/SKU text; other text = product name or SKU on any line. Without `sales.view.all`: own sales only, plus the sale whose exact receipt number was searched.
- **GetSalesOrder** — one sale with lines, discounts, payments, returned quantities, points, void/review info (`SalesOrderProjection.FindDtoAsync`).
- **VoidSale** — **one transaction**: `SalesOrder.Void`, weighted-average cost update at the sold cost (`InventoryCostAveraging.ApplyAsync`, before stock moves), every line back to stock with a `Void` audit row (stock row recreated if gone), all the sale's points reversed. Order and stock carry `xmin`. No money is sent back through the system.
- **CollectSaleBalance** — **one transaction**: one payment of the whole `BalanceDue` (dated now, `ReceivedByUserId` = collector), sale paid in full, points on that money (`EarnCollectedAsync`).
- **MarkSaleReviewed** — clears `NeedsReview`, stamps who/when; reasons stay. Saying it twice changes nothing.
- **GetPosSettings / UpdatePosSettings / UpdatePaymentMethods** — the tenant's `PosSettings` row, or defaults (10 %, card on, wallet on); upsert on save.
- **GetDefaultTaxRate / SetDefaultTaxRate** — the one default rate (active); upserted in place. Past lines keep the percent they were taxed at.

## Tables

| Entity | Table | Notes |
|---|---|---|
| `SalesOrder` | `SalesOrders` | UUID PK (device can create it). Unique `(TenantID, StoreId, ReceiptNumber)`. Indexes for history (`TransactionDateTime` desc, per tenant and per store), per customer, and a partial index for `BalanceDue > 0`. Check `CK_SalesOrders_Balance` (`PaidTotal ≥ 0`, `0 ≤ BalanceDue ≤ TotalAmount`). `xmin` concurrency token. `ReviewReasons` is `text[]`. Composite FKs to Stores, Users (cashier, voided by, reviewed by), Customers — restrict. |
| `SalesOrderLine` | `SalesOrderLines` | Snapshots `ProductName`, `Sku`, `UnitPrice` (4 dp), `TaxRatePercent`, `UnitCost`. FK to order (cascade), variant and tax rate (restrict; `TaxRateId` nullable). |
| `Payment` | `Payments` | `Method` (cash/card/wallet/points), `TenderedAmount` (cash only), `Points` + `PointValue` (check `CK_Payments_Points`), `ReceivedByUserId`; index `(TenantID, ReceivedByUserId, PaidAt)` for the cashier report. |
| `SalesOrderDiscount` | `SalesOrderDiscounts` | Each promotion / manual line / manual order discount behind `DiscountTotal`; `Amount ≥ 0`. |
| `TaxRate` | `TaxRates` | Unique `(TenantID, Name)`; partial unique on `TenantID` where `IsDefault` (one default). |
| `PosSettings` | `PosSettings` | One per tenant (unique `TenantID`); check `0 < MaxManualDiscountPercent < 100`. |
| `InventoryStock` | `InventoryStock` | Unique `(TenantID, VariantID, StoreID)`; `xmin` concurrency token. Read and written by checkout, sync, void. |
| `InventoryAuditLog` | `InventoryAuditLog` | One row per stock movement (`Sale`, `Void`), reference `SalesOrder`. |
| `Store` | `Stores` | `LastReceiptNumber` bumped by `ReceiptNumberAllocator.NextAsync` (row lock, `UPDATE … RETURNING`). |
| `LoyaltyTransaction`, `Customer` | `LoyaltyTransactions`, `Customers` | Written through `Common/Loyalty/SaleLoyalty` (earn, redeem, reversals). |
| Read only | `ProductVariants`, `Products`, `Categories`, `ProductMedia`, `Promotions`, `PromotionTargets`, `RolePermissions`, `LoyaltySettings` | |

## Business rules

| Rule | Error code | Where |
|---|---|---|
| Cart not empty; line qty 1–10,000 (`SaleLimits.MaxLineQuantity`) | `SALE.EMPTY_CART`; `VALIDATION.*` | Checkout / offline validators |
| At least one payment; method known | `PAYMENT.REQUIRED`; `PAYMENT.INVALID_METHOD` | validators (`PaymentRequestValidator`) |
| Tendered amount only for cash, and ≥ the cash amount | `PAYMENT.TENDER_NOT_CASH`; `PAYMENT.TENDER_TOO_LOW` | `PaymentRequestValidator` |
| Points: whole number > 0, no reference, once per sale, needs a customer; not offline | `PAYMENT.POINTS_INVALID`; `PAYMENT.POINTS_NEED_CUSTOMER`; `PAYMENT.POINTS_OFFLINE` | validators |
| Points pay exactly points × point value; redemption on and ≥ minimum; customer has the points | `PAYMENT.AMOUNT_MISMATCH`; `LOYALTY.REDEMPTION_DISABLED` / `LOYALTY.BELOW_MIN_REDEEM` / `LOYALTY.INSUFFICIENT_POINTS` | Checkout handler, `SaleLoyalty` |
| Payments add up to the total exactly; never more; less only with `PayLater` | `PAYMENT.AMOUNT_MISMATCH` | domain `SalesOrder.ApplyPayments` |
| Pay-later needs a customer (offline: recorded, flagged `partial-without-customer`) | `PAYMENT.PARTIAL_NEEDS_CUSTOMER` | validator + domain |
| Customer must exist and be active (online) | `CUSTOMER.NOT_FOUND` / `CUSTOMER.INACTIVE` | `SaleLoyalty.EnsureCanBuyAsync` |
| Store exists and is active (online sell, scan, search) | `STORE.NOT_FOUND` (404) | `PosStores.EnsureSellingStoreAsync` |
| A warehouse never sells (online sell, scan, search); the till doesn't list warehouses | `STORE.WAREHOUSE_CANNOT_SELL` (400) | `PosStores.EnsureTillStoreAsync`; `pos.component.ts` `applyStores` |
| A cashier sells and collects at their own branch only | `AUTH.STORE_NOT_ALLOWED` (403) | `SaleRights.EnsureStore` (`StoreBinding`) |
| Typing a discount needs `pos.discount.manual` | `AUTH.FORBIDDEN` (403) | `SaleRights.EnsureMayDiscount` |
| Manual discount ≤ `MaxManualDiscountPercent` of what it comes off, unless `pos.discount.unlimited` | `DISCOUNT.ABOVE_LIMIT` (param `max`) | domain `ManualDiscountLimit` via `SaleRights.EnsureWithinLimit` |
| Manual discount kind known, value > 0 and < 100 % | `DISCOUNT.INVALID_KIND`; `DISCOUNT.INVALID_VALUE` | `ManualDiscountRequestValidator` |
| A discount can't exceed the price, can't make an item free, can't bring the sale to zero | `DISCOUNT.EXCEEDS_PRICE`; `DISCOUNT.FREE_ITEM`; `DISCOUNT.FREE_SALE` | domain `PricingEngine` |
| Card / wallet only while turned on (cash always; points follow Loyalty). Offline: recorded, flagged `payment-method-disabled` | `PAYMENT.METHOD_DISABLED` | `PosSettings.EnsureAccepts` (checkout, collect) |
| Every item sellable now (online) | `SALE.ITEM_NOT_SELLABLE` | Checkout handler |
| Enough stock at the branch (online); offline may go negative | `SALE.INSUFFICIENT_STOCK` (params `sku`, `available`, `requested`) | Checkout handler, then `InventoryStock.Remove` |
| Offline: batch ≤ 100, ids unique, time ≤ now + 5 min, unit price ≥ 0, tax 0–100 % | `SALE.SYNC_BATCH_TOO_LARGE`; `SALE.SYNC_DUPLICATE_ID`; `VALIDATION.*` | `SyncOfflineSalesCommandValidator` (fails the whole batch) |
| Offline: unknown item / cashier / store rejects that sale only | `SALE.UNKNOWN_ITEM`; `SALE.UNKNOWN_CASHIER`; `STORE.NOT_FOUND` | Sync handler |
| Offline review flags: `cannot-sell`, `discount-not-allowed`, `discount-above-limit`, `store-not-allowed`, `payment-method-disabled`, `partial-without-customer`, `warehouse-sale` (sold at a warehouse) | — (recorded, never refused) | `SaleRights.ReviewReasons`, Sync handler |
| Void only a `Completed` sale (not returned in part), within 24 h | `SALE.NOT_VOIDABLE`; `SALE.VOID_WINDOW_EXPIRED` | domain `SalesOrder.Void` |
| Void reason required, ≤ 200 | `VALIDATION.*` | `VoidSaleCommandValidator` |
| Collect only a Completed/PartiallyReturned sale that owes; not in points; cash ≥ due | `SALE.NOT_COLLECTABLE`; `SALE.ALREADY_PAID`; `PAYMENT.POINTS_NOT_COLLECT_METHOD`; `PAYMENT.TENDER_TOO_LOW` | domain `SalesOrder.CollectBalance` (+ validator) |
| Discount limit > 0 and < 100, at most rate precision | `DISCOUNT.LIMIT_INVALID` | `UpdatePosSettingsCommandValidator` |
| Tax rate 0–100 %, name required | `VALIDATION.*` | `SetDefaultTaxRateCommandValidator` |
| Cost goes out only with `catalog.cost.view` (`PosItemDto.Cost`) | — (`null`) | `PosItemProjection.ToPosItemsAsync` |
| Tills selling the same item queue at the branch instead of clashing: the receipt number (a lock on the branch) is taken before stock is read; void locks the branch too (B05) | — | `CheckoutCommandHandler`, `SyncOfflineSalesCommandHandler`, `VoidSaleCommandHandler`, `IBranchStockLock` |
| The same checkout sent twice at the same moment sells once; both requests get the sale (B08) | — | `UniqueRaces.OrExistingAsync` in `CheckoutCommandHandler` |
| Anything else a unique index refuses at the same moment | `COMMON.DUPLICATE` (409) | `ExceptionHandlingMiddleware` |

## Calculations

All money rounded to 2 dp, halves away from zero (`MoneyMath.Round`); prices are tax-exclusive.

- **Line gross** = round(unit price × qty). **Line discount** = its line-level discount (manual, or the best promotion) + its share of the order discount.
- **Promotions** (`PricingEngine`): greedy, biggest saving first; a line takes at most one line-level discount (a manual one replaces any promotion). Percentage = round(gross × % / 100); Fixed = round(value × qty), skipped when value ≥ unit price; Buy X get Y: units sorted dearest first, in every full group of X+Y the cheapest Y are free, the saving spread over the lines in proportion to their value.
- **Order discount** = percent of, or a fixed amount off, the total left after line discounts; split across lines in proportion to what's left (`MoneyMath.Allocate`: floor to the cent, leftover cents to the largest remainders).
- **Line tax** = round((gross − line discount) × tax % / 100). **Line total** = gross − discount + tax.
- **SubTotal** = Σ gross; **DiscountTotal** = Σ line discounts; **TaxTotal** = Σ line tax; **TotalAmount** = SubTotal − DiscountTotal + TaxTotal.
- **PaidTotal** = Σ payments (points included); **BalanceDue** = TotalAmount − PaidTotal (0 unless pay-later; 0 after a void or a collection).
- **Change** per cash payment = tendered − amount; **ChangeDue** = Σ change.
- **Points payment** = round(points × point value).
- **Points earned** = ⌊(PaidTotal − paid in points) / amount per point⌋ at checkout; collected money earns ⌊amount / amount per point⌋ later.
- **Manual discount cap** = round(base × max % / 100), base = line gross for a line discount, the sale after line discounts for the order discount.
- **VoidableUntil** = sale time + 24 h (Completed only); **ReturnableUntil** = sale time + 30 days.
- **Void restock cost**: weighted average over all branches — (on-hand × current cost + qty × sold `UnitCost`) ÷ (on-hand + qty).

## Related

- Vault: `PMS_Memory/03 Features/POS & Checkout.md`, `PMS_Memory/03 Features/Offline Sync.md`, `PMS_Memory/03 Features/Pricing, Discounts & Promotions.md`
- Plans: `docs/partial-payment-plan.md`, `docs/rbac-plan.md` (decisions 2, 4, 8), `docs/cashier-report-plan.md`
- Code outside the module: `PMS.Domain/Entities/SalesOrder.cs`, `PMS.Domain/Pricing/` (`PricingEngine`, `ManualDiscountLimit`, `BelowCost`), `Common/Pricing/`, `Common/Loyalty/SaleLoyalty.cs`, `Common/Inventory/InventoryCostAveraging.cs`
