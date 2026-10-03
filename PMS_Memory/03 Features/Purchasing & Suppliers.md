---
tags: [feature, purchasing, suppliers]
status: not-started
---

# Purchasing & Suppliers

**Status: 🔴 not started on the backend; `features/purchases/` and `features/suppliers/` are mock screens only.**

## Spec
PO creation & tracking, vendor catalog sync (import products/vendors), receive goods & stock updates, supplier performance metrics. See [[Core User Flows]] Flow 4 for the receiving workflow (applies whether or not a PO exists — "Manual Receipt" is also supported).

## Data model (spec only — no migration yet)
- **Suppliers** — SupplierID, TenantID, Name, ContactInfo, IsActive
- **PurchaseOrders** — POID, TenantID, SupplierID, StoreID (destination), OrderDate, ExpectedDate, Status (`Draft` → `Ordered` → `PartiallyReceived`/`Received` → `Closed`)
- **PurchaseOrderLines** — POLineID, TenantID, POID, VariantID, QuantityOrdered, **QuantityReceived** (supports partial receipts — this is what drives the `PartiallyReceived` status), CostPerUnitReceived

## Receiving flow (when built)
1. Select a PO (pre-populates expected quantities) or choose Manual Receipt
2. Scan/enter received quantity per variant
3. If actual ≠ expected, flag the variance — **mandatory comment field** for the explanation, stock updates based on **actual received quantity**, not the PO's expected quantity
4. Finalize in one DB transaction: `InventoryStock` increment + `InventoryAuditLog` entry (`TransactionType = PO_Receipt`) + PO status update
5. On receipt, `ProductVariants.CostPrice` is updated to the latest received cost (see [[Product Catalog]] pricing note) — `CostPerUnitReceived` on the line stays as a historical audit record and does **not** get overwritten later

## Business rules
- Partial receiving is a first-class case, not an edge case — a PO can sit in `PartiallyReceived` indefinitely across multiple receiving sessions
- Every receipt must produce an `InventoryAuditLog` row so stock changes are traceable back to the PO

## Localization
The mock screens are fully localized. When building them for real:
- PO status is a code (`Pending`/`Ordered`/`Partial`/`Received` → `purchases.status.*`); supplier status uses `common.active`/`inactive`.
- Supplier names, contacts and categories are data (any language); phone numbers render LTR (`dir="ltr"`).
- Totals via `money`, dates via `appDate`; receiving errors (over-receipt, closed PO…) as `ErrorCodes`.

## Related
[[Inventory Management]] · [[Product Catalog]] (cost/price resolution) · [[Database Schema]] §7 · [[Localization]] · [[Implementation Status]]
