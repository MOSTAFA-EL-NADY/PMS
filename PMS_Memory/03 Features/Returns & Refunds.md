---
tags: [feature, returns]
status: done
---

# Returns & Refunds

**Status: 🟢 backend + frontend built (2026-10-31, branch `feature/returns-refunds`).** Returns against an original sale, partial or full, with server-side refunds, restock + `Return` audit, a real `/returns` screen, a return wizard (also opened from sales history) and an English printed return slip. Depends on [[POS & Checkout]].

## Decisions
- A return is its own record (`Returns` + `ReturnLines`), never a negative sale.
- **Final on creation** — no approval step, so no status column (add one with RBAC if approvals arrive).
- **Window: 30 days** from the sale (`SalesOrder.ReturnWindowDays`). Only `Completed` / `PartiallyReturned` sales; a voided or fully returned sale takes none.
- **Partial returns**: any number of returns per sale, up to the quantity sold on each line.
- **Refund worked out by the server**: each unit refunds what was paid for it (`LineTotal / Quantity`, tax included, rounded); the units that complete a line take `LineTotal − already refunded`, so the refunds of a line always add up to exactly what was paid — no rounding drift.
- **One refund method per return** (`cash`/`card`/`wallet` codes, the existing `PaymentMethod` enum; no PaymentMethods table). The UI defaults it to the sale's largest tender. Recorded only — no gateway reversal (same as void).
- **Cost on restock** (2026-12-18): restocked units come back at the cost they were sold at (`SalesOrderLines.UnitCost`), averaged into `CostPrice` like a delivery (`InventoryCostAveraging`). Units not restocked don't touch the cost.
- **Restock where the items come back**: the return's store may differ from the sale's; a stock row is opened there if the item was never stocked. `Restock` is per line — damaged/poor conditions default to *not* restocking in the UI, and the cashier can override.
- **Return numbers** sequential per store (`Stores.LastReturnNumber`, same atomic `UPDATE … RETURNING` as receipts), shown as `R-12`.
- A sale with any return can no longer be voided (`VoidableUntil` requires `Completed`).
- Online only — the wizard needs a connection; returns are not queued offline.

## Backend
- Domain: `SalesReturn`, `SalesReturnLine` (snapshots name/SKU), enums `ReturnReason` (`WrongSize, Defective, ChangedMind, WrongItem, NotAsDescribed`) and `ReturnCondition` (`Good, LikeNew, Damaged, Poor`). `SalesOrder.Return(...)` owns every rule (status, window, line belongs to the sale, quantity left, refund math, new status `PartiallyReturned`/`Returned`, `RefundedTotal`). `SalesOrder.ReturnableUntil(...)`.
- Feature folder `Features/Returns/`: `CreateReturn` (command, validator, handler), `GetReturns` (paged), `GetReturn`, `GetReturnTotals`, `Common/` (`ReturnCodes`, `ReturnFilters`, `ReturnProjection`).
- One explicit transaction: return + lines, return number, sale status + `RefundedTotal`, restock + `InventoryAuditLog` (`TransactionType = Return`, `ReferenceType = SalesReturn`, `Reason` = reason code). `RefundedTotal` always changes, so the sale row's **xmin** stops two tills over-returning a line at once (loser → 409 `COMMON.CONCURRENCY_CONFLICT`).
- Idempotent: optional client `id`; resending returns the original return.
- **Discounted sales** (2026-12-16): refunds are proportional to `LineTotal`, which is already after the line's discounts and its share of the sale discount — so a return refunds what the customer paid. The wizard says so when the sale had discounts.

### Endpoints (`ReturnsController`)
| Endpoint | Notes |
|---|---|
| `POST /api/returns` | `{ id?, orderId, storeId, reason, note?, refundMethod, lines:[{ orderLineId, quantity, condition, restock }] }` → `ReturnDto`. 400 `RETURN.*` / `PAYMENT.INVALID_METHOD` / validation; 404 `SALE.NOT_FOUND`, `STORE.NOT_FOUND`; 409 concurrent |
| `GET /api/returns` | paged, newest first; `storeId`, `from`/`to` (UTC), `search` = `R-12` (return), `#42` (original receipt), bare number (either), product/SKU (any language) → `ReturnSummaryDto` |
| `GET /api/returns/totals` | same filters → `{ returnCount, itemCount, refundTotal }` (the screen's KPI cards) |
| `GET /api/returns/{id}` | `ReturnDto` with lines, original receipt/store/date; 404 `RETURN.NOT_FOUND` |
- `SalesOrderDto` gained `returnableUntil`, `refundedTotal`; its lines gained `id` and `returnedQuantity`. Sales history filters by `Returned` / `PartiallyReturned`.

- **Loyalty** (2026-12-16): a return on a sale with a customer takes back that share of the points it earned, in the same transaction (cumulative and proportional to what is left of the sale) — `ReturnDto.pointsReversed`, shown on the return detail and slip. See [[CRM & Loyalty]].
- **Sales paid partly in points** (2026-12-16): the return gives the same share of the spent points back to the customer (`pointsRefunded`, worth `pointsRefundValue`); only `refundTotal − pointsRefundValue` is handed back in money. `points` is never a refund method (`PAYMENT.POINTS_NOT_REFUND_METHOD`).

## Frontend
- `core/api/returns.api.ts`, `core/models/return.models.ts`.
- `features/returns/returns.component.*` — real API: KPI cards (count, items, refunded) for the current filters, search / period / store filters, paged table, detail dialog with "Print return slip". Mock data (`StaticDataService.returns`) removed.
- `features/returns/return-wizard/` — find sale (store + receipt number) → items (quantity, condition, restock, refund preview) → reason, note, refund method, store the items come back to → done (number, refund, print slip). Opened from `/returns` ("New Return") or a sale in `/sales` ("Return items", pre-filled). Preview math in `return-math.ts` mirrors the server; the server figure is final.
- `features/returns/return-slip/` — English-only printed slip; shares `pos/receipt/print-receipt.ts` (80 mm iframe print) with the sale receipt. The sale receipt now prints a "Refunded" line when anything was refunded.

## Localization
- New error codes: `RETURN.NOT_FOUND`, `SALE_NOT_RETURNABLE` (status), `WINDOW_EXPIRED` (days), `LINE_NOT_IN_SALE` (lineId), `QUANTITY_EXCEEDS_REMAINING` (sku, sold, returned, requested), `LINES_REQUIRED`, `DUPLICATE_LINE`, `INVALID_REASON` (reason), `INVALID_CONDITION` (condition) — translated in `en.json`/`ar.json`.
- Reasons/conditions are codes (`returns.reasons.*`, `returns.conditions.*`); the note is data, any language. New keys under `returns.*` (incl. `returns.wizard.*`) and `sales.history.returnItems/returnedQty/refunded`. The mock-only `returns.status.*` keys were removed.
- Return slip English-only, like receipts.

## Tests
- Unit: `SalesReturnTests` (refund math incl. rounding remainder, snapshots, over-return, foreign line, status, window, no void after a return).
- Integration: `ReturnsTests` (8) — partial then full return with tax, damaged not restocked, return at another store (stock row opened, numbering per store), every refusal as a code, idempotent retry, concurrent tills, list/search/totals/detail, tenant isolation, paging validation.
- E2E: localization audit covers the wizard (items, refund, done), the partly returned sale, `/returns` list, detail, new-return search and "sale not found" in en + ar; `features.spec.ts` returns the Arabic split sale; `pos.spec.ts` returns a whole sale by receipt number at another store.

## Sales paid in part (2026-12-19)

- A return against a sale that still owes money comes off the debt first: `SalesReturn.CreditedToBalance = min(BalanceDue, RefundTotal)` and `SalesOrder.BalanceDue` drops by it; only the rest is paid back (`CashRefund = RefundTotal − PointsRefundValue − CreditedToBalance`, in the DTO). Points given back are capped at what is really paid back. The wizard warns when the sale still owes; the detail, done screen and slip (`Off balance due`) show the split. The payment-mix report subtracts only the money paid back.

## Not built / later
- Exchanges, no-receipt returns, offline returns, gateway refunds, manager approval / permissions ([[Multi-Store & RBAC]]).

## Related
[[POS & Checkout]] · [[Inventory Management]] · [[CRM & Loyalty]] · [[Database Schema]] · [[Localization]] · [[Implementation Status]]

## Regression fixes (2026-12-22)

- **Regression B07 (2026-12-22):** a cashier's New return starts at their own branch (receipt numbers repeat per branch, so another branch's #42 is another sale). Cross-branch returns stay allowed by design.
- **Regression B08 (2026-12-22):** the same return sent twice at the same moment is taken once; both requests get it.
