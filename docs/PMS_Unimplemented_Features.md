# PMS — Feature Implementation Status

_Product Management System (.NET 10 + Angular 20 + PostgreSQL). Snapshot of unimplemented work._

## Implemented so far
- **Phase 0 — Foundations**: Clean Architecture, EF Core, DI, `ApiResponse`, CORS, exception middleware
- **Phase 1 — Catalog**: Products + Categories/Attributes (full CRUD, seeded)
- **Phase 2 — Auth & multi-tenancy**: register, login, `/me`, JWT, route guard, tenant isolation
- **Phase 3 — Inventory**: stock list, KPIs, adjust, audit log, optimistic concurrency
- **Phase 3.5 — Stock transfers** + Adjust / Transfer / Add-Item modals

**Legend:** `Done` = implemented & verified · `Partial` = started, with gaps · `Mock` = UI exists but uses static data · `Not started` = no backend or frontend yet

---

## 1. Not-Implemented Features (core)

| # | Feature / Module | Backend | Frontend | Target Phase | Notes |
|---|---|---|---|---|---|
| 1 | POS / Checkout (cart, scan, pay, complete sale) | Not started | Mock | Phase 4 | SalesOrders, SalesOrderLines, Payments, PaymentMethods tables + checkout (ACID stock decrement). `pos` screen uses StaticDataService. |
| 2 | Tax (VAT) | Not started | Not started | Phase 4 | TaxRates table; per-line tax + SalesOrders.TaxTotal. |
| 3 | Discounts & Promotions | Not started | Mock | Phase 5 | Discounts, Promotions tables; `pricing` screen is mock. |
| 4 | Returns & Refunds | Not started | Mock | Phase 4/5 | Returns, ReturnLines; restock + refund flow. `returns` screen is mock. |
| 5 | Customers / CRM | Not started | Mock | Phase 5 | Customers table + CRUD; `customers` screen is mock. |
| 6 | Loyalty (points & tiers) | Not started | Not started | Phase 5 | LoyaltyTiers + LoyaltyTransactions ledger. |
| 7 | Suppliers | Not started | Mock | Phase 5 | Suppliers table + CRUD; `suppliers` screen is mock. |
| 8 | Purchase Orders / Receiving | Not started | Mock | Phase 5 | PurchaseOrders, PurchaseOrderLines (+QuantityReceived). PO receipt updates stock + cost. `purchases` screen is mock. |
| 9 | Reports & Dashboard | Not started | Mock | Phase 5 | Daily sales summary, profitability, inventory valuation views; `dashboard`/`reports` are mock KPIs. |
| 10 | User management | Partial | Mock | Phase 5 | Roles seeded; no user CRUD/invite. `users` screen is mock. |
| 11 | Permissions / RBAC granularity | Not started | Not started | Phase 5 | Permissions, RolePermissions tables; endpoints only check `[Authorize]`, not role/permission. |
| 12 | Settings | Not started | Mock | Phase 5 | Tenant/store settings, currency, etc.; `settings` screen is mock. |
| 13 | NgRx state (cart/session/store context) | — | Not started | Phase 4 | Specified in CLAUDE.md; currently plain signals/services. |
| 14 | Offline mode (IndexedDB + batch sync) | Not started | Not started | Phase 4 | Offline POS queue + `/pos/sync` reconciliation. |

---

## 2. Partial Implementations (gaps within delivered modules)

| # | Area | Gap |
|---|---|---|
| 15 | Product variants | Only a single primary variant per product. No variant matrix (size × color), no per-variant SKUs/pricing in UI. |
| 16 | Product media | ProductMedia entity exists but no upload/endpoints/UI. |
| 17 | Product edit | Barcode field not in add/edit modal; no multi-store initial stock on create. |
| 18 | Inventory | No stock-transfer history view; reorder point not editable in UI; reserved qty always 0 (set by future sales). |
| 19 | Stores | Read-only list; no create/edit store UI. |
| 20 | Schema hardening | Composite tenant FKs not enforced at DB level (isolation via query filters + per-tenant unique indexes). |
| 21 | Returns/loyalty wiring | InventoryAuditLog has Sale/Return/Receipt types defined, but only Adjustment/Transfer entries are produced so far. |

---

## 3. Cross-Cutting / Operational (not started)

| # | Item | Category |
|---|---|---|
| 22 | Payment gateway integration (PaymentGatewayAdapter is a placeholder) | Integrations |
| 23 | Receipt generation (print / email / SMS) | POS |
| 24 | Refresh tokens / password reset / forgot-password | Security |
| 25 | Secrets management (DB password is plaintext in appsettings.Development.json) | Security |
| 26 | CI/CD workflows (.github/workflows referenced in docs, not present) | DevOps |
| 27 | Frontend unit tests (Karma) — none written yet | Testing |

---

### Summary counts
- Not-implemented features (core): **14**
- Backend not started: **12**
- Frontend mock / not started: **14**
- Partial gaps in done modules: **7**
- Cross-cutting / ops items: **6**
