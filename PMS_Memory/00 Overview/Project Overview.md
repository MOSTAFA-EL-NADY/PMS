---
tags: [overview, pms]
---

# Project Overview

**Product Management System (PMS)** is a multi-tenant SaaS platform for retail: Point of Sale, inventory management, product catalog, reporting, and multi-store operations. Multiple independent clients (**tenants**) share a single hosted deployment, each managing their own stores, products, and data in full isolation — see [[Multi-Tenancy]].

Stack: **.NET 10 Web API** (C#) backend, **Angular 20** (standalone components) frontend, **PostgreSQL** database. See [[Tech Stack]] and [[Backend Architecture]] / [[Frontend Architecture]].

**Bilingual: English and Arabic (RTL).** Every screen follows the signed-in user's language (a per-user preference); data is stored and shown exactly as entered, in any language. See [[Localization]].

## The 13 feature areas

1. **[[POS & Checkout]]** — cashier checkout, barcode scanning, multi-payment, receipts, offline mode
2. **[[Inventory Management]]** — real-time stock, variants, low-stock alerts, bulk import/export, multi-warehouse
3. **[[Product Catalog]]** — product master, category-scoped attributes, variant matrix, media, barcode SKU generation
4. **[[Reports & Analytics]]** — dashboards, inventory reports, P&L, product performance, exports
5. **[[CRM & Loyalty]]** — customer profiles, purchase history, loyalty points/tiers, segmented promotions
6. **[[Multi-Store & RBAC]]** — central dashboard per tenant, roles/permissions, stock transfers, centralized pricing
7. **[[Pricing, Discounts & Promotions]]** — seasonal/bundle promos, coupon codes, price books
8. **[[Purchasing & Suppliers]]** — purchase orders, vendor sync, goods receiving, supplier metrics
9. **[[Returns & Refunds]]** — return workflows tied to original sale, reason tracking, restock control
10. **Integrations** — accounting/tax, eCommerce sync (Shopify/WooCommerce), payment gateways, email/SMS, analytics (Power BI/Looker) — not started, see [[Implementation Status]]
11. **Security** — RBAC, audit logs, secure sessions, backup/recovery — see [[Multi-Store & RBAC]]
12. **Cloud, Mobile & [[Offline Sync]]** — cloud dashboard, mobile manager app (future), offline POS with auto-sync
13. **Optional/advanced** (future scope) — omni-channel order sync, click & collect, staff commissions, predictive analytics, AI restocking, self-checkout QR

## Who uses it

- **Cashier** — primary POS user; needs speed, large touch targets, barcode-first workflow (see [[Core User Flows]] Flow 1 & 2)
- **Store Manager** — dashboards, stock receiving, user management, reporting (Flow 3, 4, 5)
- **Tenant Admin** — created at registration, full permissions across the tenant
- **New Client** — self-service registration creates Tenant + admin User + first Store in one transaction (Flow 6)

## Reality check

This is a real, actively-developed codebase, not just a spec. A lot of the above is designed and documented but **not yet built** — always check [[Implementation Status]] before assuming a feature works end-to-end. As of 2026-12-16: catalog, auth/multi-tenancy, stores, inventory (stock/adjust/transfer), POS checkout (split tender, receipt, void, sales history), returns, purchasing + supplier payments, expenses, and reports + dashboard have real backend + frontend, offline POS sync works for an open POS, and the whole UI is localized (en/ar) with a Playwright suite enforcing it. Still mock or not started: pricing/discounts/promotions, CRM & loyalty, user management and permissions (RBAC), and most of Settings (only Taxes is real).
