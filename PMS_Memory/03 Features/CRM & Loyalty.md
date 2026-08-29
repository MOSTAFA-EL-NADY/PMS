---
tags: [feature, crm, loyalty]
status: not-started
---

# CRM & Loyalty

**Status: 🔴 not started on the backend; `features/customers/customers.component.ts` is a mock screen only.**

## Spec
Customer profiles & purchase history, loyalty program (points/tiers/rewards), targeted/segmented promotions, tracked preferences and buying patterns.

## Data model (spec only — no migration yet)
- **Customers** — CustomerID, TenantID, FirstName, LastName, Email, Phone, DateJoined, LoyaltyTierID (nullable FK), **CurrentLoyaltyPoints** (a *cached* balance, not the source of truth)
- **LoyaltyTransactions** — LoyaltyTxnID, TenantID, CustomerID, OrderID (nullable), ReturnID (nullable), PointsDelta, Reason, Timestamp — this ledger is the **source of truth** for points; `Customers.CurrentLoyaltyPoints` is maintained from it
- **LoyaltyTiers** — TierID, TenantID, Name, RequiredPointsThreshold — each tenant configures its own tiers

## Important schema decision: no CustomerPurchases junction
An earlier draft had a `CustomerPurchases` junction table. It was **removed** — a sale links to at most one customer via a nullable `SalesOrders.CustomerID`. Purchase history is just a query: `SELECT * FROM SalesOrders WHERE CustomerID = ...`. Don't reintroduce a junction table for this.

## How this plugs into other modules
- [[POS & Checkout]] — checkout can optionally attach a `CustomerID` to the order (customer lookup at checkout, e.g. by phone/email — indexed `(TenantID, Phone)`, `(TenantID, Email)`)
- [[Returns & Refunds]] — a return must write a reversing `LoyaltyTransactions` row (negative `PointsDelta`) if the original sale earned points
- Segmented/targeted promotions (mentioned in the top-level feature list) would key off `LoyaltyTierID` or purchase history, but no rule engine for this exists yet — treat as future scope beyond the base CRUD + ledger

## Related
[[POS & Checkout]] · [[Returns & Refunds]] · [[Database Schema]] §6 · [[Implementation Status]]
