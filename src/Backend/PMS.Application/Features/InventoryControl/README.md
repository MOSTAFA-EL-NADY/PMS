# InventoryControl

Stock per item per branch: the inventory list, the overview figures (counts, units, stock value, slow
movers, per-category and per-branch breakdowns), manual stock adjustments, transfers between branches,
and each branch's reorder point (the low-stock threshold). It owns the one definition of stock status
(`Common/StockStatusCodes`) and of a stock position (`Common/StockPositions`) that the products list, the
POS and the reports also use. Every quantity change goes through `InventoryStock` methods, which return
the `InventoryAuditLog` row for the movement. Sales, returns, voids and goods receipts move stock from
their own modules with the same methods.

## Endpoints

Controller: `InventoryController` (`api/inventory`, `[Authorize]`).

| Method | Route | Request | Permission | Returns |
|---|---|---|---|---|
| GET | `/api/inventory?search&category&status&storeId&sort&page&pageSize` | `GetInventoryQuery` (default page size `Paging.InventoryPageSize` = 100) | `inventory.view` | `PagedResult<InventoryItemDto>` (one row per item per branch) |
| GET | `/api/inventory/overview?storeId` | `GetInventoryOverviewQuery` | `inventory.view` | `InventoryOverviewDto` |
| GET | `/api/inventory/stockable?storeId&search&page&pageSize` | `GetStockableVariantsQuery` | any of `inventory.adjust`, `inventory.transfer` | `PagedResult<StockableVariantDto>` (active items with no stock row at that store; `search` matches name, SKU or barcode — the Add item picker shows one page of 20) |
| POST | `/api/inventory/adjust` | `AdjustStockCommand(AdjustStockRequest)` | `inventory.adjust` | new on-hand quantity |
| POST | `/api/inventory/transfer` | `CreateStockTransferCommand(CreateTransferRequest)` | `inventory.transfer` | transfer id |
| GET | `/api/inventory/transfers?storeId&page&pageSize` | `GetStockTransfersQuery` | `inventory.view` | `PagedResult<StockTransferDto>` (newest first; `storeId` matches source or destination) |
| PUT | `/api/inventory/reorder-point` | `SetReorderPointCommand(SetReorderPointRequest)` | `inventory.adjust` | the saved reorder point |

**Sorting** (`sort`, "-" first for descending; before paging, over every row): `name`, `sku`, `store`, `onHand`, `reorderPoint`, `lastUpdated` (never stocked: last). Default: name. Anything else → 400 `VALIDATION.INVALID_OPTION`.

## Use cases

- `GetInventory` — `StockPositions` (every stock row plus a zero position for each active item never stocked at an active branch), filtered by search (product name or SKU), category name and status, ordered by product, SKU, store; attribute badges for the page in one extra query.
- `GetInventoryOverview` — all figures are aggregates in the database over every position in scope (never over a page); value block only with `catalog.cost.view`. The slow movers are the report's own rows (`StockValueRows.SlowMovers`). The screen asks for it after the table has loaded.
- `GetStockableVariants` — the picker for "add an item to this branch".
- `AdjustStock` — opens a stock row if the branch has none (reorder point 15), applies a signed change with reason, writes an `Adjustment` audit row; one `SaveChanges` (optimistic concurrency on `xmin`).
- `CreateStockTransfer` — for each line: source row must exist, destination row is opened if missing (copying the source's reorder point); `Remove` from source (`TransferOut`), `Add` to destination (`TransferIn`); the transfer is stored as `Completed` with `QuantityReceived = QuantityRequested`. One `SaveChanges` = one atomic transaction (both stock rows, both audit rows, transfer and lines).
- `GetStockTransfers` — paged history with lines and total quantity.
- `SetReorderPoint` — changes the threshold on an existing stock row; no audit row (no quantity moved).

## Tables

| Entity | Table | Read / written here | Keys and constraints that matter |
|---|---|---|---|
| `InventoryStock` | `InventoryStock` | R/W | unique `(TenantID, VariantId, StoreId)`; composite FKs to variant and store (cascade); **`xmin` concurrency token** (409 `COMMON.CONCURRENCY_CONFLICT` on a lost race) |
| `InventoryAuditLog` | `InventoryAuditLog` | W | indexes `(TenantID, ReferenceType, ReferenceId)`, `(TenantID, VariantId, StoreId)`; `BalanceAfter` stored per row |
| `StockTransfer` | `StockTransfers` | R/W | FKs `(TenantID, SourceStoreId)` / `(TenantID, DestinationStoreId)` restrict; index `(TenantID, TransferDate)` |
| `StockTransferLine` | `StockTransferLines` | R/W | FK to transfer cascade, to variant restrict |
| `ProductVariant`, `Product`, `Category`, `Store` | `ProductVariants`, `Products`, `Categories`, `Stores` | R | positions, names, cost and selling price |
| `Attributes`, `AttributeValues`, `VariantAttributeMap` | same | R | attribute badges |
| `SalesOrderLine`, `SalesOrder` | `SalesOrderLines`, `SalesOrders` | R | slow movers (overview) |

Audit `ReferenceType` values (`Domain/Common/AuditReferenceTypes`): `Adjustment`, `StockTransfer` here; `SalesOrder`, `SalesReturn`, `GoodsReceipt` from other modules. Transaction types: `Adjustment`, `Receipt`, `Sale`, `Return`, `TransferOut`, `TransferIn`, `Void`.

## Business rules

| Rule | Error code | Where |
|---|---|---|
| An adjustment changes the quantity by something other than 0; reason ≤ `FieldLengths.AuditReason` | `INVENTORY.QUANTITY_ZERO` | `AdjustStockCommandValidator` |
| An adjustment can't leave stock below zero | `INVENTORY.NEGATIVE_STOCK` (`available`, `change`) | `InventoryStock.Adjust` (domain) |
| A transfer goes between two different stores, with at least one line, each quantity > 0; notes ≤ `TransferNotes` | `INVENTORY.SAME_STORE_TRANSFER` / `INVENTORY.TRANSFER_ITEMS_REQUIRED` / `VALIDATION.*` | `CreateStockTransferCommandValidator` |
| The source store must hold a stock row for each item | `INVENTORY.NOT_STOCKED` | `CreateStockTransferCommandHandler` |
| A transfer can't take more than the source has (stock never goes negative) | `INVENTORY.INSUFFICIENT_STOCK` (`available`, `requested`) | `InventoryStock.Remove` (domain) |
| Reorder point ≥ 0, and only on an existing stock row | `INVENTORY.REORDER_POINT_NEGATIVE` / `INVENTORY.NOT_STOCKED` | validator / handler |
| Status filter must be `in-stock`, `low` or `out` (or `All`) | `VALIDATION.INVALID_OPTION` | `GetInventoryQueryValidator` |
| `storeId` can't be the empty GUID; an unknown store (or another tenant's) is 404 | `VALIDATION.INVALID` / 404 `STORE.NOT_FOUND` | validators / handlers |
| Cost value, profit, margin, zero-cost count, top-by-value and every breakdown's `CostValue` are `null` without `catalog.cost.view` | — | `GetInventoryOverviewQueryHandler` |
| Only `InventoryStock` methods change a quantity; every movement writes one audit row with the balance after it | — | `Domain/Entities/InventoryStock` |
| Adjustments and transfers never change an item's cost | — | by design (only inflows at a cost do, see Purchasing) |
- **Coded, not 500** (2026-12-21): a transfer listing an item twice is 400 `INVENTORY.DUPLICATE_TRANSFER_ITEM` (validator); adjusting an item or branch that doesn't exist (for this tenant) is 404 `INVENTORY.VARIANT_NOT_FOUND` / `STORE.NOT_FOUND` (handler). Adjustments and transfers write the signed-in user on their audit rows.
- **Branch lock** (2026-12-22, regression B05): an adjustment or a transfer locks its branch (a transfer both, in id order) with `IBranchStockLock` before it reads stock, so it waits for a sale there instead of failing with 409.
- **Big shops** (2026-12-23, regression B04, B11, B14): the positions are one pass (every item × every branch in scope, left-joined to its stock row), so a page sorted by name stops early. The overview's figures and the list's count come from `StockPositionStats` (stock rows added up per category × branch, never-stocked positions counted, no item × branch pairs built), and a page in the second half is read from the end. 120,000 items × 6 branches: overview 3.4 s → 1 s, first and last page 0.8 s → 0.2 s, the dashboard's out / low lists 0.6 s → 0.16 s. A page in the middle still sorts every position (about 1.5 s there).

## Calculations

**Stock status** (`StockStatusCodes.For`, per item per branch): `out` when on hand ≤ 0; `low` when 0 < on hand ≤ that branch's reorder point (default `InventoryStock.DefaultReorderPoint` = 15); else `in-stock`. Over several branches (`ForStores`): `out` only when out at every branch, `low` when any branch is low or out. An active item never stocked at an active branch is a zero position there, so it counts as out.

**List row**: `Available = OnHand − Reserved`.

**Overview** (over every position in scope; units and values count only positive on hand):

| Figure | Formula |
|---|---|
| `ItemCount` / `ProductCount` | distinct variants / distinct products among the positions |
| `Units` | Σ max(on hand, 0) |
| `InStockCount` / `LowCount` / `OutCount` / `NegativeCount` | positions counted by status; negative = on hand < 0 |
| `CostValue` | Σ on hand × variant cost price (on hand > 0), rounded with `MoneyMath.Round` |
| `RetailValue` | Σ on hand × variant selling price (on hand > 0) |
| `PotentialProfit` | `RetailValue − CostValue` |
| `MarginPercent` | `ReportMath.MarginPercent(PotentialProfit, RetailValue)` |
| `SlowMoverCount` / `SlowMoverCostValue` | items in stock in scope that sold nothing (non-voided sales, same scope) in the last `InventoryOverviewRules.SalesWindowDays` (30) days, and their cost value |
| `ZeroCostCount` | distinct in-stock items whose cost price is ≤ 0 |
| `TopByValue` | top `InventoryOverviewRules.TopListSize` (5) items by cost value |
| `Categories` / `Stores` | the same counts and values grouped by category / branch, sorted by retail value; every active branch shows (an empty one at zero), an inactive one only while it holds stock rows |

Value uses the variant's current (weighted-average) cost, not the cost at any past date.

## Related

- Vault: [Inventory Management](<../../../../../PMS_Memory/03 Features/Inventory Management.md>), [Multi-Store & RBAC](<../../../../../PMS_Memory/03 Features/Multi-Store & RBAC.md>)
- Plans: [rbac-plan](../../../../../docs/rbac-plan.md), [PMS Rules](<../../../../../docs/PMS Rules.md>)
- Tests: `tests/PMS.Api.IntegrationTests/InventoryOverviewTests.cs`, `tests/PMS.Application.UnitTests/Inventory/InventoryOverviewTests.cs`, `src/Frontend/e2e/inventory-overview.spec.ts`
