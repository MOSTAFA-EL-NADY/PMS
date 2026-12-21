# Pricing

Automatic promotions: percentage off, a fixed amount off each unit, or buy X get Y free, on all items, on
chosen categories or on chosen products, for a period. This module stores and lists them (with live status
and how many sales used each) and hands the till the set it needs, scheduled ones included so an offline
till starts them on time. The discount arithmetic itself is `Domain/Pricing/PricingEngine`, run by the
server at checkout and offline sync (SalesAndPos) and mirrored by the POS
(`features/pos/state/pricing-engine.ts`). Promotions are switched off, never deleted, because past sales
point at them.

## Endpoints

Controller: `PromotionsController` (`api/promotions`, `[Authorize]`).

| Method | Route | Request | Permission | Returns |
|---|---|---|---|---|
| GET | `/api/promotions?search&status&page&pageSize` | `GetPromotionsQuery` | `pricing.manage` | `PagedResult<PromotionDto>` (latest start first) |
| GET | `/api/promotions/totals` | `GetPromotionTotalsQuery` | `pricing.manage` | `PromotionTotalsDto` (active / scheduled / expired / inactive counts) |
| GET | `/api/promotions/pos?page&pageSize` | `GetPosPromotionsQuery` | `pos.sell` | `PagedResult<PosPromotionDto>` (switched on and not ended, by id) |
| GET | `/api/promotions/{id}` | `GetPromotionQuery` | `pricing.manage` | `PromotionDto`, or 404 `PROMOTION.NOT_FOUND` |
| POST | `/api/promotions` | `CreatePromotionCommand(SavePromotionRequest)` | `pricing.manage` | `PromotionDto` |
| PUT | `/api/promotions/{id}` | `UpdatePromotionCommand` | `pricing.manage` | `PromotionDto` |
| PUT | `/api/promotions/{id}/active` | `SetPromotionActiveCommand(IsActive)` | `pricing.manage` | `PromotionDto` |

The permission constant is `Permissions.Catalog.PricingManage` (key `pricing.manage`); default roles Admin and Manager hold it.

## Use cases

- `GetPromotions` — filter by status at the current UTC moment (`Common/PromotionProjection.InStatus`) and name search (any script); page loaded as DTOs in one query with targets and `TimesUsed`.
- `GetPromotionTotals` — four counts over all promotions, same status rule as the list.
- `GetPosPromotions` — `IsActive && (EndsAt == null || EndsAt > now)`, ordered by id (the engine's tie-break order, same on server and till); targets as id lists.
- `GetPromotion` — one promotion with names of its targets.
- `CreatePromotion` — checks the targets exist, applies the request (`PromotionRules.Apply`), one save.
- `UpdatePromotion` — replaces every field and all targets in one save. Sales already discounted keep their snapshot (name and amount on `SalesOrderDiscounts`).
- `SetPromotionActive` — switch on or off.

## Tables

| Entity | Table | Read / written here | Keys and constraints that matter |
|---|---|---|---|
| `Promotion` | `Promotions` | R/W | CHECK `Value >= 0`; CHECK `EndsAt IS NULL OR EndsAt > StartsAt`; indexes `(TenantID, IsActive, EndsAt)` (POS live set), `(TenantID, StartsAt)` (list) |
| `PromotionTarget` | `PromotionTargets` | R/W | CHECK exactly one of `CategoryId` / `ProductId`; composite FKs to promotion, category, product, all cascade; index `(TenantID, PromotionId)` |
| `SalesOrderDiscount` | `SalesOrderDiscounts` | R (`TimesUsed`) | FK to promotion **restrict** (why promotions are never deleted); index `(TenantID, PromotionId)` |
| `SalesOrder` | `SalesOrders` | R | voided sales don't count in `TimesUsed` |
| `Category`, `Product` | `Categories`, `Products` | R | target existence and names |

## Business rules

| Rule | Error code | Where |
|---|---|---|
| Name required, ≤ `FieldLengths.PromotionName` | `VALIDATION.*` | `Common/PromotionRules.Validate` |
| Type is `percentage`, `fixed` or `buyXGetY`; scope is `all`, `categories` or `products` | `PROMOTION.INVALID_TYPE` (`type`) / `PROMOTION.INVALID_SCOPE` (`scope`) | `PromotionRules.Validate` |
| A percentage is more than 0 and **less than** `PromotionLimits.MaxPercent` (100): only buy X get Y may make an item free | `PROMOTION.INVALID_VALUE` (`max`) | `PromotionRules.Validate` |
| A fixed amount is more than 0 | `PROMOTION.INVALID_VALUE` | `PromotionRules.Validate` |
| Buy and get quantities are each 1..`MaxBuyGetQuantity` (100) | `PROMOTION.INVALID_BUY_GET` (`max`) | `PromotionRules.Validate` |
| A start is required; an end, if set, is after the start | `VALIDATION.*` / `PROMOTION.INVALID_PERIOD` | `PromotionRules.Validate` (and DB CHECK) |
| Scope `categories` / `products` needs at least one target, at most `MaxTargets` (500) | `PROMOTION.TARGET_REQUIRED` / `VALIDATION.*` | `PromotionRules.Validate` |
| Every target belongs to the tenant | 404 `CATEGORY.NOT_FOUND` / `PRODUCT.NOT_FOUND` | `PromotionRules.EnsureTargetsExistAsync` (handler) |
| Status filter must be a known status or `All` | `VALIDATION.INVALID_OPTION` (`value`) | `GetPromotionsQueryValidator` |
| Unknown id on update / switch | 404 `PROMOTION.NOT_FOUND` | handlers |
| On save: value rounded to `DecimalPrecision.PriceScale`; buy X get Y stores value 0, other types store buy/get 0; times stored as UTC; targets de-duplicated; targets of the other scope dropped | — | `PromotionRules.Apply` |

Rules enforced when a sale is priced (`Domain/Pricing`, raised from SalesAndPos):

| Rule | Error code |
|---|---|
| A line discount or sale discount can't be negative or more than what it's taken off | `DISCOUNT.EXCEEDS_PRICE` (`max`) |
| A cashier's line discount can't make the item free (no discount reaches 100%) | `DISCOUNT.FREE_ITEM` |
| Discounts can't bring the whole sale to zero | `DISCOUNT.FREE_SALE` |
| A manual discount above `PosSettings.MaxManualDiscountPercent` without `pos.discount.unlimited` | `DISCOUNT.ABOVE_LIMIT` (`max`) — `ManualDiscountLimit`; an offline sale is recorded and flagged instead |

## Calculations

**Status at a moment** (`PromotionStatusCodes.For`): `inactive` if switched off; else `scheduled` if `StartsAt > now`; else `expired` if `EndsAt ≤ now`; else `active`. A sale applies a promotion when `IsActive && StartsAt ≤ at < EndsAt` (`Promotion.RunsAt`, `Common/Pricing/RunningPromotions`).

**`TimesUsed`**: distinct non-voided sales with a `SalesOrderDiscount` row for the promotion.

**Pricing engine** (`PricingEngine.Price`, all amounts tax-exclusive, `MoneyMath.Round` to the cent):

1. `gross = round(unitPrice × quantity)` per line.
2. A cashier's line discount takes the line (percent: `round(gross × value / 100)`; amount: `round(value)`); that line gets no promotion.
3. Promotions, greedily, biggest saving first; a line taken by one promotion is not offered to another; ties go to the promotion listed first (by id), then the earlier line:
   - Percentage: `round(gross × value / 100)`.
   - Fixed: `round(value × quantity)`, skipped on an item whose unit price ≤ the amount (never makes an item free).
   - Buy X get Y: all covered units sorted dearest first; each full group of X+Y units makes its Y cheapest units free; leftover units stay unclaimed. The saving is split over the participating lines in proportion to their value (`MoneyMath.Allocate`), so a partial return refunds fairly.
   - Each saving is capped at the line's gross.
4. The sale (order) discount comes last, off what's left (`Σ gross − line discounts`), shared across lines in proportion to their remaining value.
5. Tax is charged on what remains. `PricingEngine.Recorded` (offline sales) keeps the line discounts as charged and only recomputes the order-discount split.

**Manual discount cap** (`ManualDiscountLimit`): each manual discount ≤ `round(base × maxPercent / 100)`, where base is the line's gross for a line discount and the sale after line discounts for the sale discount. Promotions don't count toward the cap.

## Related

- User guide: [12-pricing](../../../../../docs/user-guide/en/12-pricing.md); flow [12-promotion](../../../../../docs/user-guide/en/flows/12-promotion.md)
- Vault: [Pricing, Discounts & Promotions](<../../../../../PMS_Memory/03 Features/Pricing, Discounts & Promotions.md>)
- Plans: [rbac-plan](../../../../../docs/rbac-plan.md) (decision 4, manual discount cap), [PMS Rules](<../../../../../docs/PMS Rules.md>)
- Tests: `tests/PMS.Api.IntegrationTests/PricingTests.cs`; `tests/PMS.Application.UnitTests/Pricing/PricingEngineVectorTests.cs`, `PricingRulesTests.cs`, `ManualDiscountLimitTests.cs`, `BelowCostTests.cs`
- The manual cap itself (`PosSettings.MaxManualDiscountPercent`, Settings → Discounts) is saved by SalesAndPos `UpdatePosSettings`, not here.
