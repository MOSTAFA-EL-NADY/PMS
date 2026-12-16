---
tags: [feature, pricing, promotions]
status: done
---

# Pricing, Discounts & Promotions

**Status: ✅ promotions, manual line/sale discounts and their POS, receipt, history, returns, offline and report support are built** (branch `feature/pricing-promotions`, part 1). Points redemption is part 2; coupon codes and price books are not started.

## What exists
- **Promotions** (Pricing screen, `api/promotions`): `percentage` (off the line), `fixed` (money off each unit, never below zero), `buyXGetY` (in each full group of X+Y units of what it covers — sorted dearest first — the cheapest Y are free). Scope `all` / `categories` / `products`. A period (`StartsAt`, optional exclusive `EndsAt`, UTC instants; the screen picks whole local days) and an on/off switch — never deleted. Status is computed: `active` / `scheduled` / `expired` / `inactive`. `TimesUsed` = sales (not voided) it took something off.
- **Manual discounts** at the till: a percent or an amount on **one line** (replaces any promotion on it) or on **the whole sale**, with an optional reason (any language). No RBAC/threshold yet.
- **The server prices every sale** (`PricingEngine`, `PMS.Domain/Pricing`): the client sends only the cashier's typed discounts; running promotions are looked up at checkout (`RunningAtAsync(now)`), so a client can't slip one in. The POS runs an exact TypeScript mirror (`features/pos/state/pricing-engine.ts`, BigInt cents) so the total shown is the total charged; both run the shared cases in `tests/shared/pricing-vectors.json`.

## Rules (the engine)
1. Discounts come off **before tax**; tax is charged on what's left (`SalesOrder.ApplyPricing`).
2. A line carries at most **one line-level discount**: the cashier's, or else the best promotion.
3. Promotions are applied **greedily, biggest saving first**. Percentage/fixed compete line by line; buy-X-get-Y competes as one block whose saving is spread over the lines in its groups in proportion to their value. Ties → the promotion first in id order (uuid order = lowercase hex string order), then the earlier line.
4. The **sale discount** comes last, off what the line discounts left, split over the lines by remaining value (`MoneyMath.Allocate`: whole cents, leftover cents to the largest remainders, ties to the earliest line). Each line's `LineDiscount` = its own discounts + its share, so a partial return refunds fairly.
5. A discount above what it's taken off → `DISCOUNT.EXCEEDS_PRICE` (`max`). Typed values are kept to 4 decimals.
6. `SubTotal` = sum of lines **before** discounts; `TotalAmount = SubTotal − DiscountTotal + TaxTotal`.
7. **Offline**: the till prices with its snapshot of promotions and records the line discounts **as charged** (unknown promotion ids are kept as a name only); the server re-splits only the sale discount (deterministic).
8. **Returns** refund from `LineTotal` (already discounted) — no change needed. **Reports** measure sales after discounts (`SubTotal − DiscountTotal`) and show a separate **Discounts** figure (summary, P&L, export).

## Data model
- `Promotions` (Name, Type, Value, BuyQuantity, GetQuantity, Scope, StartsAt, EndsAt?, IsActive) · `PromotionTargets` (PromotionId + CategoryId **or** ProductId) · `SalesOrderDiscounts` (OrderId, LineId? — null for the sale discount, Source `promotion`/`line`/`order`, PromotionId?, Name snapshot, Kind/Value for manual ones, Amount, Reason). See [[Database Schema]].
- `SalesOrders.DiscountTotal` and `SalesOrderLines.LineDiscount` are the roll-ups of those rows.

## Endpoints
`GET /api/promotions` (search, status, paged) · `GET /api/promotions/totals` · `GET /api/promotions/pos` (switched on and not over, id order, paged — the till reads all pages and keeps them offline) · `GET /api/promotions/{id}` · `POST` · `PUT /{id}` · `PUT /{id}/active`. Checkout takes `lines[].discount` and `orderDiscount`; offline sync takes `lines[].discounts` (as charged) and `orderDiscount`.

## Localization
Codes only from the API (`pricing.type.*`, `pricing.scope.*`, `pricing.status.*`, `sales.discount.*`); errors `PROMOTION.*` and `DISCOUNT.*` translated in en/ar. Promotion names and reasons are data. Printed receipts are English (`Sale discount 10%`, `You saved`). Screens checked in Arabic (e2e `pricing.spec.ts`, localization audit covers the promotion edit dialog and both POS discount dialogs).

## Not built / open
- Coupon codes, price books, membership discounts (loyalty redemption is part 2).
- Manager-override threshold / permission for cashier discounts (no RBAC yet).
- A sale discounted to exactly **0** can't be checked out: checkout still requires a payment above zero (`PAYMENT.REQUIRED`).

## Related
[[POS & Checkout]] · [[Returns & Refunds]] · [[Offline Sync]] · [[Reports & Analytics]] · [[Database Schema]] · [[Localization]] · [[Implementation Status]]
