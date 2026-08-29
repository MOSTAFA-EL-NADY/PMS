---
tags: [feature, returns]
status: not-started
---

# Returns & Refunds

**Status: 🔴 not started on the backend; `features/returns/returns.component.ts` is a mock screen only.** Depends on [[POS & Checkout]] existing first (a return references an original `SalesOrder`).

## Spec
Returns are a **first-class flow**, modeled explicitly — not an ad-hoc negative-quantity sale. Current protocol: **no manager approval needed**, stock is restocked immediately (see [[Core User Flows]] Flow 2).

Cashier flow: Returns tab → search by original Sale ID → select items → required reason (e.g. Wrong Size, Defective) → process return → stock increased for restocked items, refund calculated → audit log entry (Cashier ID, time, item, reason).

## Data model (spec only — no migration yet)
- **Returns** — ReturnID (UUID), TenantID, OriginalOrderID (FK → SalesOrders), StoreID, UserID, ReturnDateTime, RefundTotal, RefundMethodID (FK → PaymentMethods), Status
- **ReturnLines** — ReturnLineID (UUID), TenantID, ReturnID, OriginalLineID (FK → SalesOrderLines), VariantID, Quantity, RefundAmount, **Restock (bool)** — damaged/altered goods may be marked not-to-restock

## Transaction shape (when built)
One ACID transaction must cover: `Returns` + `ReturnLines` insert, refund via `Payments`/refund method, loyalty points reversal (`LoyaltyTransactions`, see [[CRM & Loyalty]]), and restock (`InventoryStock` update + `InventoryAuditLog` with `TransactionType = Return`, only for lines where `Restock = true`).

The `InventoryTransactionType` enum already defines a `Return` value in code, but nothing produces it yet — this module is what will.

## Business rules
- Reason is a **required field**, not optional
- `Restock` is per-line, not per-return — a return can restock some items and not others (e.g. one defective, one just wrong size)
- Fraud prevention / authorizations mentioned in the top-level feature list but not detailed anywhere — treat as out of scope until specced further

## Related
[[POS & Checkout]] · [[Inventory Management]] · [[CRM & Loyalty]] · [[Database Schema]] §5 · [[Implementation Status]]
