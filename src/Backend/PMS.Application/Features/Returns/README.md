# Returns

Taking items back against a sale. A return names the sale, the branch that takes it back, a reason, a refund method and, per sale line, how many units come back, in what condition and whether they go back into stock. The server works out the refund from what the customer paid, takes any debt on a sale paid in part first, gives back points that paid for the returned share, takes back points the sale earned, and restocks the ticked units. It also lists returns with server-side totals and shows one return for the detail view and the return slip. The refund is recorded only; no money moves through a payment gateway.

## Endpoints

| Method | Route | Request | Permission | Returns |
|---|---|---|---|---|
| POST | `/api/returns` | `CreateReturnCommand` | `returns.create` | `ReturnDto` |
| GET | `/api/returns?storeId&from&to&search&page&pageSize` | `GetReturnsQuery` | any of `returns.create`, `sales.view.all`, `reports.sales` | `PagedResult<ReturnSummaryDto>` |
| GET | `/api/returns/totals?storeId&from&to&search` | `GetReturnTotalsQuery` | any of `returns.create`, `sales.view.all`, `reports.sales` | `ReturnTotalsDto` (count, units, refunds) |
| GET | `/api/returns/{id}` | `GetReturnQuery` | any of `returns.create`, `sales.view.all`, `reports.sales` | `ReturnDto`; 404 `RETURN.NOT_FOUND` |

The return wizard finds the sale through `GET /api/pos/orders` (exact receipt number works without `sales.view.all`) and `GET /api/pos/orders/{id}` (`SalesAndPos`). Create takes the user from the token (401 `AUTH.INVALID_TOKEN` without one).

## Use cases

- **CreateReturn** — idempotent on the client's return `id`. Before the transaction: the returning store is active, the refund method is turned on. Then **one explicit transaction**: loads the sale with its lines and earlier returns (tracked), `SalesOrder.Return` builds the return and moves the sale's status and totals, allocates the returning store's next return number (`ReceiptNumberAllocator.NextReturnAsync`), applies the weighted-average cost for restocked units at their sold cost (`InventoryCostAveraging.ApplyAsync`, before stock moves), adds stock with a `Return` audit row (reason code as note; stock row opened if the branch never stocked the item), then `SaleLoyalty.ReverseReturnAsync` (points back for the points-paid share, earned points taken back). The sale row's `xmin` makes two tills returning against it at once lose with 409.
- **GetReturns** — paged, newest first, filtered by store, UTC period and search (`Common/ReturnFilters`).
- **GetReturnTotals** — count, units and refund total over the **same filters** as the list, in SQL (not over the page).
- **GetReturn** — one return with its lines and money split (`Common/ReturnProjection`).

## Tables

| Entity | Table | Notes |
|---|---|---|
| `SalesReturn` | `Returns` | UUID PK. Unique `(TenantID, StoreId, ReturnNumber)`; indexes `(TenantID, OriginalOrderId)`, `(TenantID, ReturnDateTime desc)`, `(TenantID, UserId)`. Checks `CK_Returns_RefundTotal` (≥ 0) and `CK_Returns_PointsRefund` (`PointsRefundValue + CreditedToBalance ≤ RefundTotal`, all ≥ 0). Composite FKs to SalesOrders, Stores, Users — restrict. `CashRefund` is computed, not stored. |
| `SalesReturnLine` | `ReturnLines` | Snapshots `ProductName`, `Sku`; `Quantity > 0`, `RefundAmount ≥ 0`; `Condition`, `Restock`. Composite FKs to the return (cascade), the original sale line and the variant (restrict). |
| `SalesOrder` / `SalesOrderLine` | `SalesOrders` / `SalesOrderLines` | Written: `Status`, `RefundedTotal`, `BalanceDue` (`xmin` concurrency token on the order). |
| `InventoryStock` / `InventoryAuditLog` | `InventoryStock` / `InventoryAuditLog` | Restocked units, `Return` movement, reference `SalesReturn`; stock row `xmin`. |
| `ProductVariant` / `Product` | `ProductVariants` / `Products` | Cost price updated by weighted average (and the primary variant's cost copied to `Products.BaseCost`). |
| `Store` | `Stores` | `LastReturnNumber` bumped atomically (row lock). |
| `LoyaltyTransaction`, `Customer` | `LoyaltyTransactions`, `Customers` | `ReturnReversal` and `RedeemReversal` entries linked to the return. |
| Read | `PosSettings` | Which refund methods are on. |

## Business rules

| Rule | Error code | Where |
|---|---|---|
| Sale id, store id, at least one line | `VALIDATION.REQUIRED`; `RETURN.LINES_REQUIRED` | `CreateReturnCommandValidator` |
| Reason is a known code (`wrongSize`, …) | `RETURN.INVALID_REASON` | validator (`ReturnCodes`) |
| Condition is a known code (`likeNew`, …) | `RETURN.INVALID_CONDITION` | validator |
| Refund method known; never points (spent points go back by themselves) | `PAYMENT.INVALID_METHOD`; `PAYMENT.POINTS_NOT_REFUND_METHOD` | validator |
| Refund method must be turned on (cash always is) | `PAYMENT.METHOD_DISABLED` | handler (`PosSettings.EnsureAccepts`) |
| A sale line appears once per return; qty 1–10,000 | `RETURN.DUPLICATE_LINE`; `VALIDATION.*` | validator |
| Note ≤ 500 characters | `VALIDATION.MAX_LENGTH` | validator |
| Returning store exists and is active | `STORE.NOT_FOUND` (404) | `PosStores.EnsureSellingStoreAsync` |
| Sale exists (tenant-filtered) | `SALE.NOT_FOUND` (404) | handler |
| Only a `Completed` or `PartiallyReturned` sale (not voided, not fully returned) | `RETURN.SALE_NOT_RETURNABLE` | domain `SalesOrder.Return` |
| Within 30 days of the sale (`SalesOrder.ReturnWindowDays`) | `RETURN.WINDOW_EXPIRED` | domain |
| The line belongs to this sale | `RETURN.LINE_NOT_IN_SALE` | domain |
| No more than sold − already returned | `RETURN.QUANTITY_EXCEEDS_REMAINING` (params `sku`, `sold`, `returned`, `requested`) | domain |
| Two returns on one sale at the same moment | 409 `COMMON.CONCURRENCY_CONFLICT` | `SalesOrders.xmin` |
| Search: `R-12` = return 12; `#42` = returns of receipt 42; a bare number = either, or product/SKU text; other text = product name or SKU | — | `ReturnFilters.Apply` |
| `to` after `from`; search ≤ 200 | `VALIDATION.*` | list and totals validators |
- **Cashier's branch and own returns** (2026-12-21): a cashier takes returns at their own branch only (`SaleRights.EnsureStore`, 403 `AUTH.STORE_NOT_ALLOWED`, handler), and without `sales.view.all` the list, totals and detail hold only the returns the caller took (`ReturnFilters.VisibleToAsync`; someone else's return reads as 404). `ReturnDto.OrderStoreId` lets the slip and detail show the sale's time in its branch's zone.
- **Sent twice at once** (2026-12-22, regression B08): the same return (one client id) sent twice at the same moment is taken once, and both requests get it (`UniqueRaces.OrExistingAsync` in `CreateReturnCommandHandler`).

## Calculations

All amounts rounded to 2 dp (`MoneyMath.Round`); refunds include tax (they are shares of `LineTotal`).

- **Line refund** = round(line total × qty returned / qty sold); the **last units** of a line take what's left: line total − Σ earlier refunds of that line, so a line's refunds always add up to exactly what was paid.
- **RefundTotal** = Σ line refunds.
- **CreditedToBalance** = min(sale's `BalanceDue`, RefundTotal) — the debt of a sale paid in part goes first; `BalanceDue` −= it.
- **Sale `RefundedTotal`** += RefundTotal (includes the credited part). **Status** → `Returned` when every line is fully back, else `PartiallyReturned`.
- **Points given back** (sale paid partly in points): `ReversalFor(spent, total, refunded, alreadyGiven)` = spent − ⌊spent × (total − refunded) / total⌋ − already given; capped so their value ≤ RefundTotal − CreditedToBalance. **PointsRefundValue** = min(round(points × point value), that refundable).
- **Earned points taken back** = earned − ⌊earned × (total − refunded) / total⌋ − already taken back (cumulative, never drifts).
- **CashRefund** (money to hand back, by the refund method) = RefundTotal − PointsRefundValue − CreditedToBalance.
- **Restock cost** (weighted average over all branches) = (on-hand × current cost + qty back × sold `UnitCost`) ÷ (on-hand + qty back).
- **Totals** (`/totals`): `ReturnCount` = count; `ItemCount` = Σ line quantities; `RefundTotal` = Σ return refund totals — over every matching row.

## Related

- Vault: `PMS_Memory/03 Features/Returns & Refunds.md`
- Plans: `docs/partial-payment-plan.md` (debt first), `docs/rbac-plan.md` (`returns.create`, decision 5)
- Code outside the module: `PMS.Domain/Entities/SalesOrder.cs` (`Return`, `ReturnableUntil`), `Common/Loyalty/SaleLoyalty.cs`, `PMS.Domain/Entities/LoyaltySettings.cs` (`ReversalFor`), `Common/Inventory/InventoryCostAveraging.cs`, `Features/SalesAndPos/Common/` (`PaymentMethodCodes`, `PosStores`)
