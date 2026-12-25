# Reporting

Read-only reports over sales, returns, payments, stock, expenses and purchasing. They cover the sales summary (with the previous period), profit and loss, daily trend, sales per category, store, cashier and item, stock value, slow movers, supplier activity, supplier aging and cost changes. Every figure is added up in PostgreSQL over all matching rows. A paged report sends a separate `/totals` query, so totals never come from the page on screen. All reports share one set of rules (`Common/SalesFacts`, `Common/PeriodTotals`), so they can't disagree:
- A sale counts unless it is voided.
- A return counts on its own date and at the store that took it back.
- Money is tax-exclusive and after discounts.
- Cost is the cost snapshotted on the sale line (`SalesOrderLines.UnitCost`), never today's cost.

The dashboard uses the summary and the trend too.

## Endpoints

Controller: `Api/Controllers/ReportController.cs` (`api/report`). `from` / `to` are UTC instants of the range **[from, to)**: the UI turns the user's local days into the zone's midnights (`core/time/zoned-date.ts`). `storeId` omitted (or `Guid.Empty`) = every store. Paged reports default to `Paging.ReportPageSize`.

| Method | Route | Request | Permission | Returns |
|---|---|---|---|---|
| GET | `/summary?from&to&storeId` | `GetSalesSummaryQuery` | `reports.sales` | `SalesSummaryDto` |
| GET | `/profit?from&to&storeId` | `GenerateDueExpensesCommand`, then `GetProfitReportQuery` | `reports.profit` | `ProfitReportDto` |
| GET | `/sales-trend?from&to&storeId` | `GetSalesTrendQuery` | `reports.sales` | `SalesTrendDto` (one point per local day) |
| GET | `/categories?from&to&storeId&page&pageSize` | `GetCategorySalesQuery` | `reports.sales` | `PagedResult<CategorySalesDto>` |
| GET | `/stores?from&to&storeId&page&pageSize` | `GetStoreSalesQuery` | `reports.sales` | `PagedResult<StoreSalesDto>` |
| GET | `/cashiers?from&to&storeId&page&pageSize` | `GetCashierReportQuery` | `pos.sell` or `sales.view.all` or `reports.sales` | `PagedResult<CashierReportRowDto>` |
| GET | `/cashiers/totals?from&to&storeId` | `GetCashierReportTotalsQuery` | same as above | `CashierReportTotalsDto` |
| GET | `/products?from&to&storeId&sort&page&pageSize` | `GetProductPerformanceQuery` | `reports.sales` | `PagedResult<ProductPerformanceDto>` |
| GET | `/inventory-valuation?storeId&page&pageSize` | `GetInventoryValuationQuery` | `reports.profit` | `PagedResult<InventoryValuationRowDto>` |
| GET | `/inventory-valuation/bulk?storeId&cursor&limit` | `GetInventoryValuationBulkQuery` | `reports.profit` | `CursorPage<InventoryValuationRowDto>` — every row, in the screen's order (most money tied up first, then variant id descending), for the export; `limit` up to `Paging.MaxStockExportSize` (200,000), so the export is one request |
| GET | `/inventory-valuation/totals?storeId` | `GetInventoryValuationTotalsQuery` | `reports.profit` | `InventoryValuationTotalsDto` |
| GET | `/slow-movers?storeId&days&page&pageSize` | `GetSlowMoversQuery` | `reports.sales` | `PagedResult<SlowMoverDto>` |
| GET | `/slow-movers/bulk?storeId&days&cursor&limit` | `GetSlowMoversBulkQuery` | `reports.sales` | `CursorPage<SlowMoverDto>` — every slow mover, in the screen's order, for the export; same `limit` |
| GET | `/suppliers?from&to&storeId&page&pageSize` | `GetSupplierReportQuery` | `reports.profit` | `PagedResult<SupplierReportRowDto>` |
| GET | `/suppliers/totals?from&to&storeId` | `GetSupplierReportTotalsQuery` | `reports.profit` | `SupplierReportTotalsDto` |
| GET | `/suppliers/aging?storeId&page&pageSize` | `GetSupplierAgingQuery` | `reports.profit` | `PagedResult<SupplierAgingRowDto>` |
| GET | `/cost-changes?from&to&storeId&page&pageSize` | `GetCostChangesQuery` | `reports.profit` | `PagedResult<CostChangeDto>` |

By default `reports.sales` is held by Admin and Manager, and `reports.profit` by Admin only (`Common/Security/DefaultRolePermissions`).

## Use cases

- `GetSalesSummary` — `PeriodTotals.ComputeAsync` for the range and for the same length just before it. Also returns the percent changes, the payment mix, what customers still owe on the range's sales, and `HasEstimatedCost`.
- `GetProfitReport` — the same sales totals as the summary, minus expenses (per category) for the range and the previous one. The controller runs the recurring-expense catch-up first. `StoreExpensesOnly` = a store was chosen.
- `GetSalesTrend` — net sales and sale count per local day. PostgreSQL groups the days with `ReportDbFunctions.LocalDate` (`timezone(tz, instant)::date`), so a daylight-saving change is exact. Days with nothing are filled with zeros. `TimeZone` says which zone was used.
- `GetCategorySales` — sold and returned lines are first grouped per item with no catalog joins (`LineFact`), then two single-table reads give each item's product and each product's category, and the handler adds the items up per category. Biggest net sales first. A join here can make PostgreSQL pick a plan that never ends; see the comment in the handler.
- `GetStoreSales` — sales and refunds per store, biggest net sales first. A store appears once it sold or took something back.
- `GetCashierReport` / `GetCashierReportTotals` — per user, or over every user (`CashierFacts`, plan `docs/cashier-report-plan.md`). A sale counts for the user who rang it up, a return for the user who took it back, and money for the user who received it, each on its own time. Without `sales.view.all` the answer holds only the caller (`ICurrentUserPermissions`), so a cashier can close their own drawer.
- `GetProductPerformance` — per item: units, net sales, cost, gross profit, margin and `CostEstimated`. `sort` = `netSales` (default), `quantity`, `profit` or `margin`, always biggest first.
- `GetInventoryValuation` / `...Totals` — stock rows with `QuantityOnHand > 0` (negative offline balances are not stock), valued at the item's **current** cost and selling price. Most money tied up first.
- `GetSlowMovers` — items in stock with no non-voided sale in the last `days` days (in that store, if one is given), with their last sale time. Most money tied up first.
- `GetSupplierReport` / `...Totals` — per supplier: deliveries, units and value received in the range, payments dated in the range, owed now, average delivery days and on-time share. Suppliers with no activity and nothing owed are left out. Biggest received value first.
- `GetSupplierAging` — what each supplier is owed now, by days since its goods first arrived. Most owed first.
- `GetCostChanges` — deliveries in the range whose unit cost differs from the item's previous delivery (any supplier, any store). Biggest relative change first.

Every handler is a read: no transactions, `Query()` is no-tracking, and the paged ones use `IPaginator.PaginateAsync`. Names (items, categories, stores, users, suppliers) are loaded for the page only, after grouping.

## Tables

All read-only:
- Sales: `SalesOrders`, `SalesOrderLines`, `SalesOrderDiscounts`, `Payments`, `Returns` (`SalesReturn`), `ReturnLines` (`SalesReturnLine`, joined to its `OriginalLine`)
- Catalog: `ProductVariants`, `Products`, `Categories`
- Stock: `InventoryStock`
- Organization: `Stores`, `Users`
- Expenses: `Expenses` (profit report only)
- Purchasing: `Suppliers`, `PurchaseOrders`, `GoodsReceipts`, `GoodsReceiptLines`, `PurchaseOrderPayments`

Indexes these queries rely on:
- `SalesOrders (TenantID, TransactionDateTime DESC)` and `(TenantID, StoreId, TransactionDateTime DESC)`
- `Returns (TenantID, ReturnDateTime DESC)`
- `SalesOrderLines (TenantID, OrderId)`, `(TenantID, VariantId)`
- `ReturnLines (TenantID, ReturnId)`, `(TenantID, OriginalLineId)`
- `Payments (TenantID, OrderId)`, `(TenantID, ReceivedByUserId, PaidAt)`
- `InventoryStock (TenantID, VariantID, StoreID)` unique

Every query passes through the tenant query filter.

## Business rules

| Rule | Error code | Where |
|---|---|---|
| `to` must be after `from` | `REPORT.INVALID_RANGE` | Validator (`Common/ReportPeriodRules.AddPeriodRules`) on every report with a period |
| A range covers at most `ReportLimits.MaxRangeDays` = 367 days (param `maxDays`) | `REPORT.RANGE_TOO_LONG` | Validator |
| `sort` must be `netSales`, `quantity`, `profit` or `margin` (param `sort`) | `REPORT.INVALID_SORT` | Validator (`GetProductPerformanceQueryValidator`) |
| `days` between 1 and `ReportLimits.MaxSlowMoverDays` = 365 (default 30) | `VALIDATION.BETWEEN` | Validator |
| Paging: page ≥ 1, pageSize 1–200 | `VALIDATION.*` | `PagedQueryValidator` |
| No permission | `AUTH.FORBIDDEN` (403) | `AuthorizationBehavior` |

Shared rules:
- **What counts.** A sale counts when its status is not Voided and `TransactionDateTime ∈ [from, to)`, filtered by its store. A return counts when `ReturnDateTime ∈ [from, to)`, at the store that took it back, whatever day the sale was. Voids count only in the cashier report, as voids.
- **Money.** Money is tax-exclusive and after discounts. `RefundTotal` (tax included) and the payment amounts (tax included) are shown on their own.
- **Cost.** Cost is the line's snapshotted `UnitCost`. `HasEstimatedCost` / `CostEstimated` is true when any line in the figure had `IsCostEstimated`. Stock value and slow movers use the variant's current `CostPrice` instead.
- **Days.** The profit report's expense days, the trend's days, the supplier payments (`PaidOn`), the on-time check and "today" for aging use the branch's time zone, or the tenant's main zone for all branches (`IBusinessTimeZones.ForStoreAsync`). The server's clock is never used for this. Query instants of unspecified kind are treated as UTC (`ReportMath.AsUtc`).
- **Store filter.** With a store, the profit report counts only that store's own expenses. Business-wide expenses are not split between stores.
- **Who sees whom.** Without `sales.view.all`, the cashier report is the caller's own figures. Cost and margin go out only with `catalog.cost.view` (2026-12-21): without it the sales summary's cost of goods, gross profit and margin, the product report's cost / profit / margin, the category report's profit and the slow movers' value are `null`, and sorting products by `profit` or `margin` is 403 `AUTH.FORBIDDEN`. The `reports.profit` reports (profit, suppliers, stock value) always carry cost; every role that holds `reports.profit` also holds `catalog.cost.view` (`DefaultRolePermissionsTests`).
- **Codes, not text.** Payment methods go out as codes (`PaymentMethodCodes`). Product, category, store, user and supplier names go out as stored, in any language.
- **Long periods** (2026-12-23, regression B10): no aggregate over a navigation inside GroupBy (each became a subquery per group: the year's trend summed the returns once per day). Returned lines join their sold line explicitly in the trend and `PeriodTotals`; categories and branches are read once and paged in memory; cost changes read each delivery's previous cost once and are filtered, sorted and paged in memory. A year of a 750,000-sale shop: trend 7.8 s → 0.4 s, categories 3.2 s → 0.8 s. Checked by `QueryShapeTests`.
- **Category sales never join the catalog in SQL** (2026-12-25): B10's join of every line to its item's category never answered on a shop PostgreSQL had no statistics for (just loaded with sales). Per item in SQL, categories joined in the handler: over 45 s → 2.4 s without statistics; a year of a 500,000-sale shop with them 2.0 s → 2.4 s. Checked by `QueryShapeTests`.

## Calculations

Period totals (`Common/PeriodTotals.cs`, shared by the summary and the profit report):

| Figure | Formula |
|---|---|
| `SaleCount` | number of counted sales |
| `GrossSales` | Σ (`SubTotal − DiscountTotal`) of counted sales (`SubTotal` = Σ unit price × qty, tax-exclusive) |
| `Discounts` / `TaxCollected` | Σ `DiscountTotal` / Σ `TaxTotal` of counted sales |
| `ItemsSold` / `ItemsReturned` | Σ line quantity sold / returned |
| `ReturnCount` / `RefundTotal` | number of counted returns / Σ `RefundTotal` (tax included) |
| `RefundNet` | round₂ Σ `returnedQty × (orig.LineTotal − orig.TaxAmount) ÷ orig.Quantity`, the tax-exclusive share of the original line |
| `NetSales` | `GrossSales − RefundNet` |
| `AverageSale` | round₂ (`GrossSales ÷ SaleCount`); 0 with no sales |
| `CostOfGoods` | round₂ (Σ sold `UnitCost × qty` − Σ returned `qty × orig.UnitCost`) |
| `GrossProfit` | `NetSales − CostOfGoods` |
| `MarginPercent` | `GrossProfit ÷ NetSales × 100`, 4 decimals; null when net sales = 0 |
| Previous period | the same length just before: `[from − (to − from), from)` |
| Percent change (`ReportMath.PercentChange`) | `(current − previous) ÷ |previous| × 100`, 4 decimals; null when previous = 0. Dividing by the size means a smaller loss reads as a rise. Summary: net sales, sale count, average sale, gross profit, refunds. Profit: net sales, gross profit, expenses, net profit. |

Summary extras:
- Payment mix, per method (cash, card, wallet, points; every method listed):
  - `Received` = Σ `Payment.Amount` with `PaidAt ∈ range`, on non-voided sales. A balance collected later counts on the day it was collected.
  - `Refunded` = Σ (`RefundTotal − PointsRefundValue − CreditedToBalance`) of the range's returns, under their refund method. Σ `PointsRefundValue` is added under points.
  - `Net = Received − Refunded`.
  - `SharePercent` = `max(Received, 0) ÷ Σ max(Received, 0) × 100`, 4 decimals; 0 when nothing was received.
- `OutstandingBalance` = Σ `BalanceDue` of the range's sales; `PartiallyPaidCount` = count of those sales with `BalanceDue > 0`.

Profit report: `Expenses` = Σ expense `Amount` dated in the period's local days; `NetProfit = GrossProfit − Expenses`; `NetMarginPercent = NetProfit ÷ NetSales × 100` (null at 0 net sales); `ExpensesByCategory` = Σ per category, biggest first.

Trend: per day `NetSales = Σ(SubTotal − DiscountTotal) − round₂(that day's refund net)`. The range `Total` rounds the refunds once over the range, like the summary, so it can differ by a cent from the sum of the days.

Category, store and product:
- `NetSales` = round₂ Σ line net (sold lines `LineTotal − TaxAmount`, returned lines negative).
- `GrossProfit` = `NetSales − round₂(Σ cost)`.
- Product `MarginPercent` = `GrossProfit ÷ NetSales × 100`. The `margin` sort orders by `(net − cost) ÷ net` (0 when net = 0).
- Store `NetSales = GrossSales − RefundNet`.

Cashier report (`CashierFacts.Fill`):
- `GrossSales` = Σ (`SubTotal − DiscountTotal`) of the user's non-voided sales; `Discounts` = Σ `DiscountTotal`.
- `ManualDiscounts` = Σ `SalesOrderDiscounts.Amount` whose source is not a promotion.
- `AverageSale` = round₂ (`GrossSales ÷ SaleCount`); `NetSales = GrossSales − round₂(RefundNet of returns they took)`.
- Cash / Card / Wallet / Points received = Σ payments they received in the range, on non-voided sales.
- `Collected` / `CollectionCount` = payments whose `PaidAt ≠ sale time`, i.e. the rest of a sale paid in part.
- `CashRefunded` = Σ over their cash returns of (`RefundTotal − PointsRefundValue − CreditedToBalance`).
- **`ExpectedCash = CashReceived − CashRefunded`**.
- `OutstandingBalance` = Σ `BalanceDue` of their sales (a void sets it to 0); `PartiallyPaidCount` = how many of those sales have `BalanceDue > 0`.
- `VoidCount` / `VoidTotal` = their voided sales (count / Σ `TotalAmount`); `NeedsReviewCount` = offline sales flagged for review.
- Totals add up the per-user sums once more; `CashierCount` = number of users with activity.

Stock:
- `CostValue` = Σ `QuantityOnHand × variant.CostPrice`; `RetailValue` = Σ `QuantityOnHand × variant.SellingPrice` (rows with `QuantityOnHand > 0` only, rounded to 2 decimals).
- Totals: `ItemCount` = distinct variants in stock, `Units` = Σ on hand.
- Slow mover = in stock and no non-voided sale line with `TransactionDateTime ≥ now − days` — a NOT EXISTS anti-join (`Common/StockValueRows.SlowMovers`), never `NOT IN`, which times out on a busy shop at 180 days. Stock is valued per item after its units are added up (`StockValueRows.Valuation`). The screen and the export share these queries and their order.

Suppliers (`Common/SupplierFacts.cs`, `SupplierAging.cs`):
- Owed per order:
  - Ordered or PartiallyReceived: `OrderedTotal − PaidTotal`.
  - Received or Closed: `ReceivedTotal − PaidTotal`.
  - Drafts and cancelled orders owe nothing.
- `ReceivedValue` = Σ `GoodsReceipt.Total` received in the range; `Paid` = Σ non-removed payments with `PaidOn` in the range's local days.
- `AverageDeliveryDays` = mean (first receipt − `OrderedAt`) in days, 1 decimal, over orders first delivered in the range.
- `OnTimePercent` = share of those orders with an expected date whose first delivery's local day ≤ `ExpectedDate`, 1 decimal.
- Aging: each order's positive remainder goes to a bucket by `today − first delivery local day`: 0–30, 31–60, 61–90, over 90 days, or "not delivered" when nothing has arrived.

Cost changes: `ChangePercent = (NewCost − PreviousCost) ÷ PreviousCost × 100`, 4 decimals; null when the previous cost was 0. Sorted by `|new − previous| ÷ previous` (÷ 1 when previous = 0).

## Related

- Vault: `PMS_Memory/03 Features/Reports & Analytics.md`
- Plans: `docs/cashier-report-plan.md`, `docs/partial-payment-plan.md` (payment mix on the collection day, outstanding balance), `docs/rbac-plan.md` (who sees which tab)
- Tests that prove totals cover more rows than one page: see the "Totals come from the server" rule in `CLAUDE.md`
- Frontend mirror of the limits: the `REPORTS` constants (`ReportLimits` says so)
