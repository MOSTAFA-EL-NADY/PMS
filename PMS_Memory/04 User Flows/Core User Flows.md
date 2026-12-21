---
tags: [user-flows, ux]
---

# Core User Flows

Source: `docs/archive/product_management_user_flow.md`. All flows operate within a resolved tenant context (JWT → `TenantID`, see [[Multi-Tenancy]]). **These are the original design flows (2024) and are partly out of date** — every area below is built now, but some steps differ from the real screens (e.g. users live at `/users`, not under Settings; stock is received from Purchases). The flows as built are being written in `docs/user-guide/` (see `docs/documentation-plan.md`); cross-check [[Implementation Status]].

## Flow 1 — Cashier: Fast Checkout 🛒
Load POS (auto-focus barcode input) → scan product (variant-selection modal if needed) → add to cart (qty +/-, running total updates instantly) → optional discount/promo (validated against rules) → complete sale → choose payment (Cash/Card/Wallet, large distinct buttons) → transaction marked PAID with a Sale ID (or OFFLINE + local storage if disconnected) → receipt via Email/SMS/none → back to step 1.
See [[POS & Checkout]].

## Flow 2 — Cashier: Returns & Exchanges 🧾
Returns tab (separate view from checkout) → search by original Sale ID → select items to return → **required** reason (Wrong Size, Defective, etc.) → process return: negative stock adjustment reversed (stock **increased**), refund calculated and processed → confirmation + audit log (Cashier ID, time, item, reason). Current protocol: **no manager approval required** — inventory updates immediately.
See [[Returns & Refunds]].

## Flow 3 — Store Manager: Daily Performance Review 📊
Manager dashboard (mobile-first design intent) → "Today's Performance" KPI card loads first and is visually dominant (Total Sales, Transaction Count, Average Order Value, Returns Total) → tap for payment breakdown (Cash/Card/Wallet % as pie/bar chart) → Alerts/Notifications section (Low Stock, High Return Rate, Unusually Low Sales Volume — push notifications for critical alerts like stockouts) → Reports → Profit Margin Summary, sorted by Gross Margin %, highlighting top-profitable and low-margin items.
See [[Reports & Analytics]].

## Flow 4 — Cashier/Manager: Receiving New Stock 📦
Inventory → Stock Receiving → select a PO or "Manual Receipt" (PO pre-populates expected quantities) → scan barcode/SKU per variant, enter quantity received → if actual differs from expected, flag variance with a **mandatory comment** → finalize: one DB transaction updates `InventoryStock`, writes an `InventoryAuditLog` entry (who/when/source), triggers central stock recalculation.
See [[Purchasing & Suppliers]], [[Inventory Management]].

## Flow 5 — Manager: User Role Management 🔐
Settings → User Management (table of existing users + roles) → Add New User (Name, Email, initial Password) → assign Role from dropdown (Admin/Manager/Cashier — UI must clearly state what permissions that grants) → save → user record created, audit log entry, optional email notification with login instructions.
See [[Multi-Store & RBAC]].

## Flow 6 — New Client: Tenant Registration 🏢 (✅ implemented)
Public/unauthenticated registration page → organization info (name → becomes Tenant name, contact email, contact phone) → admin account (username, email, password with strength validation) → first store (name, address — at least one required) → submit → **single ACID transaction** creates Tenant + admin User (Admin role) + first Store, JWT issued with `TenantID` embedded → redirect to dashboard with empty tenant-scoped data. If any step fails, the whole operation rolls back.
Implemented as `RegisterTenantCommand`/`RegisterTenantCommandHandler`; see [[Multi-Tenancy]] and [[Backend Architecture]]. The language chosen on the register screen becomes the admin's saved preference, and an empty first-store name defaults to "Main Store" in that language. Organization/user/store names may be in any language (an Arabic organization gets an Arabic slug).

## Flow 7 — Any user: Choosing the language 🌐 (✅ implemented)
Language switcher (topbar, and on login/register) toggles English ⇄ Arabic instantly — the page flips to RTL, all labels, messages and number/date formats change; data stays exactly as entered. While signed in, the choice is saved to the user's profile (`PUT /api/auth/me/preferences`), so it follows the **user** to any device; signing in applies the user's saved language over the device's. Before sign-in the device remembers the last choice, falling back to the browser language. See [[Localization]].

## Offline Sync Flow (POS)
Connection lost → POS stays functional, sales flagged OFFLINE, written to local IndexedDB with a client-generated ID → connection restored → app syncs the queue in chronological order to the central API → central ACID reconciliation against current inventory → OFFLINE flags cleared, dashboards updated.
Full detail: [[Offline Sync]].
