---
tags: [feature, pricing, promotions]
status: not-started
---

# Pricing, Discounts & Promotions

**Status: 🔴 not started on the backend; `features/pricing/pricing.component.ts` is a mock screen only.**

## Spec
- Custom promotions (seasonal sales, bundle deals)
- Auto discount application based on rules
- Coupon codes & membership discounts
- Price book management for consistent pricing across a tenant

## Data model (spec only — no migration yet)
- **Discounts** — DiscountID, TenantID, OrderID, PromotionID (nullable — null means a manual/ad-hoc discount), Scope (`Order` or `Line`), LineID (nullable, only when Scope=Line), DiscountAmount, Reason (e.g. "BOGO", "Manager Override")
- **Promotions** — PromotionID, TenantID, Name, Type, StartDate, EndDate, DiscountValue, RuleConditions (JSON) — linked to `Discounts` rows at the moment a promotion is applied to an order

Note: an earlier schema draft had `Discounts.DiscountRuleID` pointing at a nonexistent table — this was fixed by renaming to nullable `PromotionID`. If you see `DiscountRuleID` anywhere, it's stale.

## How this plugs into POS
`SalesOrders.DiscountTotal` and `SalesOrderLines.LineDiscount` are **rolled-up totals** derived from the underlying `Discounts` rows, not independently entered values — when [[POS & Checkout]] is built, discount application must write a `Discounts` row and then recompute the order/line total from it, not the reverse.

## Business rules
- Coupon/discount validated against rule conditions before being subtracted from the subtotal (see [[Core User Flows]] Flow 1, step 4)
- A manager-override threshold for cashier-applied discounts is flagged in the user-flow doc as a **future enhancement** — current spec is just "basic discount application," don't over-build permission checks here yet

## Localization
The mock screen is fully localized. When building it for real ([[Localization]] checklist):
- Promotion **type** and **status** are codes (`percentage`/`fixed`/`buyXGetY`/`bundle`, `Active`/`Scheduled`/`Expired` → `pricing.type.*`, `pricing.status.*`); promotion names are data.
- Offer text is composed from keys with formatted params (`pricing.amountOff` with `money`/`appPercent`), never concatenated English.
- Coupon codes are technical (shown as-is); invalid/expired coupon → `ErrorCodes` + translation.

## Related
[[POS & Checkout]] · [[Database Schema]] §4 · [[Localization]] · [[Implementation Status]]
