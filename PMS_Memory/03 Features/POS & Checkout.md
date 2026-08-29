---
tags: [feature, pos, checkout]
status: not-started-backend
---

# POS & Checkout

**Status: 🔴 backend not started, frontend is a mock UI shell.** `PosController` is an empty class with zero endpoints. `features/pos/pos.component.ts` reads from `StaticDataService`. This is the highest-priority gap — POS is the product's primary value prop and is supposed to load first (see [[Frontend Architecture]]).

## Spec (from `docs/PMS Rules.md`, `product_management_user_flow.md`)
Fast, intuitive checkout: barcode/SKU scan (with variant-selection modal when needed) → cart with qty +/- → optional discount/promo → payment (cash/card/wallet, large buttons) → PAID + Sale ID → digital receipt (email/SMS). See [[Core User Flows]] Flow 1 for the full step table.

Offline: if connectivity drops mid-transaction, POS stays functional, sale is flagged OFFLINE and written to local IndexedDB, then batch-synced centrally on reconnect (see [[Offline Sync]]).

## What needs to be built (backend)
- Tables: `SalesOrders`, `SalesOrderLines`, `Payments`, `PaymentMethods`, `TaxRates` (see [[Database Schema]] §4) — no migration exists yet
- `CheckoutCommand` (or similar) that, in a **single ACID transaction**: inserts SalesOrders + SalesOrderLines + Payments, decrements `InventoryStock.QuantityOnHand` with optimistic concurrency, writes an `InventoryAuditLog` row with `TransactionType = Sale`
- On concurrency conflict (two cashiers selling the last unit): rollback, prompt cashier to re-scan/reconfirm — do not silently oversell
- `ProcessOfflineSaleCommand` / a `/pos/sync` endpoint for the offline reconciliation batch (see [[Offline Sync]])
- Wire real payment method / multi-payment support (a sale can split cash+card — `Payments` supports multiple rows per order)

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

## Related
[[Core User Flows]] · [[Database Schema]] · [[Offline Sync]] · [[Inventory Management]] · [[Implementation Status]]
