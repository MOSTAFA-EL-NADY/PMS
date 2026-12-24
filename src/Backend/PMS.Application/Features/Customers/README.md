# Customers

Customers the tenant knows (name, phone, email, notes) and the loyalty program: the points ledger, manual point corrections, and the tenant's loyalty rules (earning rate, tiers, paying with points). Customers are never deleted, only deactivated, because sales and the ledger point at them. A customer's buying figures (order count, total spent, last purchase) and tier are computed in SQL on every read; nothing is stored as a counter except the two cached point totals the ledger keeps. What a sale, a void or a return does to points lives in `Application/Common/Loyalty/SaleLoyalty.cs` (called by SalesAndPos and Returns) and is summarized here because it decides the numbers this module shows.

## Endpoints

Controllers: `Api/Controllers/CustomersController.cs` (`api/customers`), `Api/Controllers/LoyaltySettingsController.cs` (`api/loyalty/settings`).

| Method | Route | Request | Permission | Returns |
|---|---|---|---|---|
| GET | `/api/customers?search&tier&isActive&sort&page&pageSize` | `GetCustomersQuery` | `customers.manage` or `pos.sell` | `PagedResult<CustomerDto>` |
| GET | `/api/customers/totals` | `GetCustomerTotalsQuery` | `customers.manage` | `CustomerTotalsDto` |
| GET | `/api/customers/{id}` | `GetCustomerQuery` | `customers.manage` or `pos.sell` | `CustomerDto` (404 `CUSTOMER.NOT_FOUND`) |
| POST | `/api/customers` | `CreateCustomerCommand` (`SaveCustomerRequest`) | `customers.manage` | `CustomerDto` |
| PUT | `/api/customers/{id}` | `UpdateCustomerCommand` | `customers.manage` | `CustomerDto` |
| PUT | `/api/customers/{id}/active` | `SetCustomerActiveCommand` | `customers.manage` | `CustomerDto` |
| GET | `/api/customers/{id}/loyalty?page&pageSize` | `GetLoyaltyLedgerQuery` | `customers.manage` | `PagedResult<LoyaltyTransactionDto>`, newest first |
| POST | `/api/customers/{id}/loyalty/adjustments` | `AdjustLoyaltyPointsCommand` | `loyalty.adjust` | `CustomerDto` |
| GET | `/api/loyalty/settings` | `GetLoyaltySettingsQuery` | `[AnyAuthenticatedUser]` | `LoyaltySettingsDto` |
| PUT | `/api/loyalty/settings` | `UpdateLoyaltySettingsCommand` | `settings.manage` | `LoyaltySettingsDto` |

**Sorting** (`sort`, "-" first for descending; before paging, over every row): `name`, `orders`, `spent`, `points`, `lastPurchase` (never bought: last). Default: name. Anything else → 400 `VALIDATION.INVALID_OPTION`.

A customer's purchases are not here: they are `GET /api/pos/orders?customerId=` (SalesAndPos). Two permission keys in one attribute mean "any of them".

## Use cases

- `GetCustomers` — paged list ordered by name, then id. `search` matches name or email (case-insensitive, any script) and, when it holds digits, the phone digits (Arabic-Indic digits are normalized first). An unknown `tier` code is ignored, not refused. `isActive` omitted = both.
- `GetCustomerTotals` — headline figures of the customers screen (see Calculations).
- `GetCustomer` — one customer (`null` → the controller answers 404).
- `CreateCustomer` — from the customers screen or the POS quick-add. Idempotent: a resent `id` that already exists returns that customer without adding a second one.
- `UpdateCustomer` — profile fields only; points columns are never written here.
- `SetCustomerActive` — activate / deactivate. A deactivated customer keeps history and points but can't be put on a new sale.
- `GetLoyaltyLedger` — the customer's entries with type code, signed points, user, linked receipt / return number and note.
- `AdjustLoyaltyPoints` — manual correction with a reason, for active or deactivated customers. Runs in `IUnitOfWork.ExecuteInTransactionAsync`; idempotent on the request `id`. Moves the balance only, never the tier.
- `GetLoyaltySettings` — the tenant's rules, or `LoyaltySettings.Defaults()` (loyalty off) when never saved. Open to every signed-in user because the POS needs them.
- `UpdateLoyaltySettings` — upsert of the single settings row. Past points are not recalculated; tiers follow the new thresholds at once because they are computed on read.

## Tables

| Entity | Table | Notes |
|---|---|---|
| `Customer` | `Customers` | Read and written. Index `(TenantID, Name)`; unique `(TenantID, PhoneDigits)` where not null; raw-SQL unique `IX_Customers_TenantID_LowerEmail` on `(TenantID, lower(Email))`; trigram GIN indexes on lower(Name), lower(Email), PhoneDigits (migration `20261216124130_AddCustomersAndLoyalty`). `LoyaltyPoints` / `LifetimePoints` are cached ledger totals. |
| `LoyaltyTransaction` | `LoyaltyTransactions` | Append-only ledger, written by `ILoyaltyLedger` (`Infrastructure/Services/LoyaltyLedger.cs`). Check `Points <> 0`. Composite FKs (Restrict) to Customers, SalesOrders, Returns, Users. Index `(TenantID, CustomerId, CreatedAt DESC)`, plus `(TenantID, SalesOrderId)`, `(TenantID, SalesReturnId)`, `(TenantID, UserId)`. |
| `LoyaltySettings` | `LoyaltySettings` | One row per tenant (unique `TenantID`). Checks: `AmountPerPoint > 0`; `PointValue > 0 AND MinRedeemPoints > 0`; `0 < Silver < Gold < Platinum`. |
| `SalesOrder` | `SalesOrders` | Read only, for `OrderCount`, `TotalSpent`, `LastPurchaseAt` and the totals' average spend. |
| `User`, `SalesReturn` | `Users`, `Returns` | Read only, for the ledger's user name and return number. |

**Ledger writes.** `LoyaltyLedger.PostAsync` runs one atomic `UPDATE "Customers" SET LoyaltyPoints += p, LifetimePoints += (counts toward tier ? p : 0)` and then adds the entry; the row lock serializes two sales for one customer. `SpendAsync` deducts only `WHERE LoyaltyPoints >= points` in the same statement, so the balance check has no read-then-write race.

## Business rules

| Rule | Error code | Where |
|---|---|---|
| Name required, max `FieldLengths.CustomerName`; phone, email, notes have max lengths; email must be a valid address when given | `VALIDATION.*` | Validator (`Common/CustomerRules.Validate`) |
| A customer needs a phone or an email | `CUSTOMER.CONTACT_REQUIRED` | Validator |
| A phone must contain at least one digit | `CUSTOMER.PHONE_INVALID` | Validator |
| No other customer of the tenant has the same phone digits (param `phone`) | `CUSTOMER.PHONE_TAKEN` | Handler (`EnsureContactsFreeAsync`), backed by the unique index |
| No other customer has the same email, ignoring case (param `email`) | `CUSTOMER.EMAIL_TAKEN` | Handler, backed by the raw-SQL unique index |
| Customer must exist (update, activate, ledger, adjust) | `CUSTOMER.NOT_FOUND` (404) | Handler / `LoyaltyLedger` |
| An adjustment of 0 points is refused | `LOYALTY.ADJUSTMENT_ZERO` | Validator |
| Adjustment within ±`LoyaltyLimits.MaxAdjustmentPoints` (1,000,000); a note is required (max `FieldLengths.LoyaltyNote`) | `VALIDATION.BETWEEN` / `VALIDATION.REQUIRED` | Validator |
| Money per point > 0, ≤ 1,000,000, at most 2 decimals (param `max`) | `LOYALTY.AMOUNT_PER_POINT_INVALID` | Validator |
| Thresholds rise: 0 < silver < gold < platinum ≤ 100,000,000 (param `max`) | `LOYALTY.THRESHOLDS_ORDER` | Validator (and DB check) |
| A point's value > 0, ≤ 1,000,000, at most 4 decimals (param `max`) | `LOYALTY.POINT_VALUE_INVALID` | Validator |
| Fewest points per sale between 1 and 1,000,000 (param `max`) | `LOYALTY.MIN_REDEEM_INVALID` | Validator |
| A deactivated customer can't be put on a new sale | `CUSTOMER.INACTIVE` | `SaleLoyalty.EnsureCanBuyAsync` (called by checkout) |
| Paying with points needs loyalty and redemption on | `LOYALTY.REDEMPTION_DISABLED` | `SaleLoyalty.RedemptionRulesAsync` |
| Points spent on a sale ≥ `MinRedeemPoints` (param `min`) | `LOYALTY.BELOW_MIN_REDEEM` | `SaleLoyalty.RedemptionRulesAsync` |
| A customer can't spend more points than they hold (params `balance`, `points`) | `LOYALTY.INSUFFICIENT_POINTS` | `LoyaltyLedger.SpendAsync` (atomic SQL) |

Other rules:
- The balance may go below zero through an adjustment or an offline sale. Only redemption is checked against the balance.
- Only `Earn`, `ReturnReversal` and `VoidReversal` entries count toward `LifetimePoints`, and so toward the tier (`LoyaltyTransaction.CountsTowardTier`). `Adjustment`, `Redeem` and `RedeemReversal` move the balance only.
- An offline sale for a customer who has been deactivated since is still accepted (`SaleLoyalty.ExistsAsync`).
- Ledger type codes go out camelCase (`earn`, `returnReversal`, …, translated as `loyalty.type.*`). Tier codes go out as their names (`Bronze`…`Platinum`, translated as `customers.tier.*`). Numeric tier codes are refused by `LoyaltyCodes.TryParseTier`.
- **At the same moment** (2026-12-22): the same customer or points adjustment sent twice at the same moment is saved once; both get the customer (B08). Where: `UniqueRaces.OrExistingAsync`.
- **At the same moment** (2026-12-22): two customers saved with one phone or email at the same moment: the second is told which (B13). `CUSTOMER.PHONE_TAKEN`; `CUSTOMER.EMAIL_TAKEN`. Where: `UniqueRaces.SaveCheckingAsync`.

## Calculations

| Figure | Formula |
|---|---|
| Tier | `Platinum` if `LifetimePoints ≥ PlatinumThreshold`, else `Gold` if `≥ GoldThreshold`, else `Silver` if `≥ SilverThreshold`, else `Bronze`. Defaults: 500 / 2000 / 5000. Computed with the current rules on every read, never stored. |
| `OrderCount` | count of the customer's sales with `Status ≠ Voided` |
| `TotalSpent` | Σ (`TotalAmount − RefundedTotal`) over those sales. Tax included, and includes any balance still owed on a sale paid in part. |
| `LastPurchaseAt` | max `TransactionDateTime` of those sales |
| Totals: `TotalCustomers` / `ActiveCustomers` | count of all customers / of active ones |
| Totals: `ByTier[code]` | active customers per tier, every tier present (zeros included) |
| Totals: `PointsOutstanding` | Σ `LoyaltyPoints` of active customers (negative balances included as they are) |
| Totals: `AverageSpend` | Σ (`TotalAmount − RefundedTotal`) of non-voided sales of active customers ÷ number of distinct active customers who bought, rounded to the cent; 0 when nobody bought |
| Points earned by a sale | `⌊(PaidTotal − PaidInPoints) ÷ AmountPerPoint⌋` when loyalty is on (default 10 money per point). Tax included; what points paid earns nothing. |
| Points earned on a collected balance | `⌊collected amount ÷ AmountPerPoint⌋`, posted as another `Earn` entry of the same sale. Each payment is rounded down on its own. |
| Value of points spent | `round(points × PointValue, 2)` (`LoyaltySettings.ValueOf`) |
| Points taken back by a return | `earned − ⌊earned × (TotalAmount − RefundedTotal) ÷ TotalAmount⌋ − alreadyReversed` (`LoyaltySettings.ReversalFor`). It is cumulative, so after a full refund exactly `earned` has come back. |
| Spent points given back by a return | The same formula over the points spent. Capped at `⌊(RefundTotal − CreditedToBalance) ÷ PointValue⌋`, because what came off a debt gives nothing back. Recorded on the return as `PointsRefunded` and `PointsRefundValue = min(round(points × PointValue), refundable)`. |
| Void | `VoidReversal` of every point the sale still holds (Σ of its non-spending entries) and `RedeemReversal` of every point spent on it |

## Related

- Vault: `PMS_Memory/03 Features/CRM & Loyalty.md`
- Plans: `docs/rbac-plan.md` (permissions), `docs/partial-payment-plan.md` (points on collected balances)
- Shared code: `Application/Common/Loyalty/SaleLoyalty.cs`, `LoyaltySettingsQueries.cs`; `Infrastructure/Services/LoyaltyLedger.cs`; domain `Customer`, `LoyaltyTransaction`, `LoyaltySettings`
