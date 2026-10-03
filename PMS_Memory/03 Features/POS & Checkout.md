---
tags: [feature, pos, checkout]
status: not-started-backend
---

# POS & Checkout

**Status: 🟡 backend started (step 1: schema + item lookup done), frontend is a mock UI shell.** `PosController` has scan/search endpoints; checkout is not built yet. `features/pos/pos.component.ts` reads from `StaticDataService`. This is the highest-priority gap — POS is the product's primary value prop and is supposed to load first (see [[Frontend Architecture]]).

## Spec (from `docs/PMS Rules.md`, `product_management_user_flow.md`)
Fast, intuitive checkout: barcode/SKU scan (with variant-selection modal when needed) → cart with qty +/- → optional discount/promo → payment (cash/card/wallet, large buttons) → PAID + Sale ID → digital receipt (email/SMS). See [[Core User Flows]] Flow 1 for the full step table.

Offline: if connectivity drops mid-transaction, POS stays functional, sale is flagged OFFLINE and written to local IndexedDB, then batch-synced centrally on reconnect (see [[Offline Sync]]).

## What needs to be built (backend)
- ~~Tables~~ ✅ done in step 1 (no `PaymentMethods` table — method is a code enum)
- `CheckoutCommand` (or similar) that, in a **single ACID transaction**: inserts SalesOrders + SalesOrderLines + Payments, decrements `InventoryStock.QuantityOnHand` with optimistic concurrency, writes an `InventoryAuditLog` row with `TransactionType = Sale`
- On concurrency conflict (two cashiers selling the last unit): rollback, prompt cashier to re-scan/reconfirm — do not silently oversell
- `ProcessOfflineSaleCommand` / a `/pos/sync` endpoint for the offline reconciliation batch (see [[Offline Sync]])
- Multi-payment support (a sale can split cash+card — `Payments` supports multiple rows per order; method is `PaymentMethod` enum)

## What needs to be built (frontend)
- Real cart state (currently no NgRx store exists anywhere in the app — see [[Frontend Architecture]]); a signal-based cart service is the pragmatic near-term choice given the codebase's current pattern, unless/until NgRx is actually introduced
- Barcode input component with auto-focus and variant-selection modal
- Wire `pos.component.ts` to a real `pos.api.ts` once the backend exists, replacing `StaticDataService`
- POS-specific UI rules apply here more than anywhere else — see [[Dark Theme Design System]] "POS-specific rules" (32px bold totals, instant scan feedback, large payment buttons)

## Business rules to enforce when building this
- Discounts validated against rules before subtraction (see [[Pricing, Discounts & Promotions]])
- Returns are a separate flow, not a negative-quantity sale — see [[Returns & Refunds]]
- `SalesOrders` has no payment-method column on the header; `Payments` is the sole record of how an order was paid
- Explicit DB transaction required — this is non-negotiable per [[Coding Rules & Conventions]] ("Explicit transactions required for Sales, Returns, and Stock Adjustments")

## Step 1 — ✅ done (branch `feature/pos-checkout`): schema + item lookup
- **Tables** (migration `AddSalesAndPos`): `SalesOrders`, `SalesOrderLines`, `Payments`, `TaxRates`. Guid PKs (device-generated ids sync without remapping), composite `(TenantID, …)` FKs, tenant query filters. Totals `numeric(18,2)`, unit prices `(18,4)`, rates `(7,4)`.
  - `SalesOrderLine` **snapshots** `ProductName`, `Sku`, `TaxRatePercent` — receipts/history survive renames and rate edits. `TaxRateId` is nullable (untaxed lines).
  - `SalesOrder.CustomerId` is a nullable column with **no FK yet** (Customers table comes with CRM).
  - **Payment method is a fixed code enum** `PaymentMethod { Cash, Card, Wallet }` on `Payments.Method` — **no `PaymentMethods` table** (product decision, 2026-10-03). `Payment.TenderedAmount` (cash handed over) and `Reference` (card/wallet terminal id).
  - `OrderStatus` now `Completed, PendingSync, Returned, PartiallyReturned, Voided` (append-only to keep stored ints stable).
- **Endpoints** (`PosController`, `[Authorize]`, handlers in `Features/SalesAndPos/Queries/`):
  - `GET /api/pos/items/scan?storeId&code` — exact barcode, or case-insensitive SKU (barcode wins). 404 `POS.ITEM_NOT_FOUND` (param `code`).
  - `GET /api/pos/items?storeId&search&category&page&pageSize` — paged grid; search by name (any language), SKU or barcode.
  - Both return `PosItemDto` with **stock at that store** (`onHand`, `stockStatus` code `in-stock`/`low`/`out` — same thresholds as inventory) and attribute values. Only **sellable** items: active variant of an active, non-draft product (`PosItemProjection.Sellable`). Inactive or other-tenant store → 404 `STORE.NOT_FOUND`.
- **Tests:** `PosEndpointsTests` (8, incl. Arabic data, per-store stock, draft exclusion, tenant isolation) + smoke-tested against real PostgreSQL.

## Next steps
2. **Checkout** — `CheckoutCommand` in one transaction: order + lines + payments, decrement `InventoryStock` (xmin concurrency → `COMMON.CONCURRENCY_CONFLICT`), `InventoryAuditLog` `Sale` rows; tax resolution (which `TaxRate` applies to a line — decide: per product, or tenant default); human-readable order number; new `SALE.*` / `PAYMENT.*` error codes.
3. Wire `pos.component.ts` to `pos.api.ts` (scan + grid + checkout) and add the cart store (NgRx per CLAUDE.md).
4. Receipt (English-only print view) and void.
5. Tests: backend + Playwright POS flow with Arabic data.

## Localization
The mock POS screen is already fully en/ar (cart, totals, payment modal, success screen). When the real POS is built, follow the [[Localization]] checklist, plus:
- **Printed receipts are English-only** (product decision). On-screen POS follows the cashier's language.
- Amounts via the `money` pipe in the tenant currency; the cash-input adornment uses `LocaleFormatService.currencySymbol`. Western digits in Arabic.
- Payment methods travel as codes (`cash` / `card` / `wallet` → `sales.payment.*`); order status as codes (`sales.status.*`).
- Every checkout failure (insufficient stock, payment declined, voided order…) gets an `ErrorCodes` constant + `errors.*` translations.
- Barcode/SKU search must match data typed in any script (product names may be Arabic).
- Add the POS flow (scan → pay → success, one error path) to `e2e/features.spec.ts`.

## Related
[[Core User Flows]] · [[Database Schema]] · [[Offline Sync]] · [[Inventory Management]] · [[Localization]] · [[Implementation Status]]
