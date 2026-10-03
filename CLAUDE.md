# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

**Product Management System (PMS)** — Multi-tenant SaaS platform for retail POS, inventory, product catalog, reporting, and multi-store operations. Each tenant (client) shares a single deployment with full data isolation via TenantID.

**Stack:** .NET 10 Web API + Angular 20 + PostgreSQL  
**Architecture:** Clean Architecture (backend), Standalone Components with lazy loading (frontend)

---

## Commands

### Frontend

```bash
cd src/Frontend
npm install          # Install dependencies
npm start            # Dev server (ng serve, default http://localhost:4200)
npm run build        # Production build
npm test             # Unit tests (Karma)
npm run watch        # Build in watch mode
npm run i18n:check   # Fails if en/ar keys differ or a backend ErrorCodes value has no translation
npm run e2e          # Playwright: localization audit of every screen (en+ar) + feature tests; needs Postgres
```

### Backend

```bash
dotnet restore                          # Restore NuGet packages
dotnet build                            # Build entire solution
dotnet test                             # Run all tests
dotnet run --project src/Backend/PMS.Api  # Start API (Kestrel)
```

---

## Architecture

### Backend — Clean Architecture (5 Projects)

```
PMS.Domain          → Entities, ValueObjects (Money), Enums (OrderStatus), ITenantScoped interface
PMS.Application     → CQRS with MediatR: Features/{ProductManagement,InventoryControl,SalesAndPos}/{Commands,Queries,Handlers}
PMS.Infrastructure  → ApplicationDbContext (EF Core/Npgsql), Generic Repositories, BarcodeGeneratorService, PaymentGatewayAdapter
PMS.SharedKernel    → Shared DTOs (ProductVariantDTO, SaleTransactionDTO) — no business logic
PMS.Api             → Controllers (Pos, Inventory, Product, Report, User), Program.cs
```

**Dependency flow:** Api → Application → Domain ← Infrastructure → Domain  
Controllers dispatch MediatR commands/queries only — no business logic in controllers.  
Never access `ApplicationDbContext` directly from Application layer (use repository interfaces).

### Frontend — Angular 20 Standalone

```
src/app/
├── core/services/           Global singletons (StaticDataService — mock data for dev)
├── features/                Lazy-loaded route components
│   ├── pos/                 Primary cashier interface (loads first)
│   ├── catalog/products/
│   ├── inventory/
│   ├── dashboard/
│   ├── reports/, customers/, purchases/, suppliers/, pricing/, returns/
│   └── management/          users, settings, categories
└── shared/components/       Shell (layout), Sidebar, Topbar, ParticleCanvas
```

Routing is in `app.routes.ts`. All authenticated routes are children of `ShellComponent` (sidebar + topbar layout). Routes use `loadComponent()` for lazy loading. Default route → `/dashboard`.

**Current state:** The frontend uses `StaticDataService` (mock/static data) — real HTTP integration to the backend is not wired up yet.

---

## Multi-Tenancy

**Strategy:** Shared database, isolated by `TenantID`.

- All tenant-scoped entities implement `ITenantScoped` (have a **direct `TenantID` FK**) — including child tables (ProductVariants, SalesOrders, SalesOrderLines, Payments, InventoryStock, etc.). No "inherited-only" scope.
- FKs between tenant-scoped tables are **composite, including `TenantID`** — the DB rejects cross-tenant references
- EF Core global query filters auto-apply `WHERE TenantID = currentTenantId` on every query
- `SaveChanges` interceptor auto-sets `TenantID` on insert from the JWT claim
- Registration creates Tenant + admin User + first Store in one ACID transaction
- `Tenants.Slug` is unique-indexed for fast tenant resolution
- Single currency per tenant (`Tenants.CurrencyCode`, ISO 4217)
- Sales/offline tables use **UUID PKs** (offline devices generate IDs without collision)

---

## Key Architectural Rules

**Backend:**
- All APIs must be `async`
- All queries must support pagination
- Use `Select` projections — never return full entities from queries
- Use `AsNoTracking()` for read-only queries
- Use `AsNoTracking()` for read-only queries; avoid N+1 queries
- Explicit transactions required for Sales, Returns, and Stock Adjustments
- Optimistic concurrency on `InventoryStock` (EF Core concurrency token)
- Centralized exception middleware — never expose stack traces; return unified `ApiResponse<T>`
- FluentValidation for all commands; Serilog + Seq for structured logging

**Frontend:**
- Standalone components only (no NgModules)
- NgRx for cart, session, and store context state
- POS module must load and be interactive first — prioritize its performance
- Offline mode: IndexedDB via Angular service → batch sync to API on reconnect

---

## Database Indexes (Critical for POS Performance)

- `ProductVariants(TenantID, SKU)` (Unique) — primary POS lookup; SKU is unique **per tenant**, not globally
- `ProductVariants(TenantID, Barcode)` (Unique) — barcode scan lookup, per tenant
- `Tenants.Slug` (Unique)
- `InventoryStock(TenantID, VariantID, StoreID)` (Unique) — composite, one row per variant/store
- `Products.TenantID`, `Stores.TenantID`, `Customers.TenantID`

---

## Design System (Dark Theme)

All UI follows a dark, minimalist POS-inspired design (Square/Clover style):

| Token | Value |
|---|---|
| Background | `#0a0a0f` |
| Primary | `#8b5cf6` (purple) |
| Success | `#22c55e` (green) |
| Sidebar | `rgba(20,20,30,0.95)`, 260px wide |
| Cards | `rgba(35,35,50,0.8)`, 3px purple left border |
| Font | Inter, 14–32px |

POS screens: large totals (32px bold), auto-focus barcode input, fast tap feedback.

---

## Module Documentation Convention

Each backend module should include a README covering: endpoints, database tables used, and business rules enforced.

---

## Knowledge Base Sync (PMS_Memory / Obsidian vault)

`PMS_Memory/` is an Obsidian vault holding a linked knowledge base of this project (start at `PMS_Memory/Home.md`). It restates the docs and, critically, tracks **what's actually implemented vs. mocked vs. not started** — a job the static docs in `docs/` don't do.

**After completing a task that changes reality on the ground, update the matching vault note(s) as part of finishing the task — don't wait to be asked separately.** Specifically:

| You just... | Update this note |
|---|---|
| Implemented/started a backend endpoint or handler for a feature | `PMS_Memory/03 Features/<Feature>.md` (flip its status, move it off "not started" in `06 Status/Implementation Status.md`) |
| Wired a frontend feature to the real API (replaced `StaticDataService`) | Same as above, plus `01 Architecture/Frontend Architecture.md` "Real vs. mock data" section |
| Added/changed an entity, table, or migration | `02 Database/Database Schema.md` |
| Changed multi-tenancy behavior (query filters, interceptor, composite FKs) | `01 Architecture/Multi-Tenancy.md` |
| Added a controller, changed the Clean Architecture layout, added a feature folder | `01 Architecture/Backend Architecture.md` |
| Changed routing, added a real NgRx store, restructured `features/` | `01 Architecture/Frontend Architecture.md` |
| Any of the above | Always check off / correct the row in `06 Status/Implementation Status.md` — it's the single source of truth for "is this actually done" |

Keep edits small and factual (status flips, new endpoints/tables, corrected gaps) — don't rewrite a note's structure unless it's actually stale. If a change doesn't fit any existing note, it's fine to leave the vault alone rather than force a new file for something minor.
