---
tags: [overview, tech-stack]
---

# Tech Stack

Source: `CLAUDE.md` (original proposal: `docs/archive/product_management_tech_stack.md`).

## Backend — .NET 10 Web API (C#)
- **Entity Framework Core** (Npgsql provider) — ORM, ACID transactions against PostgreSQL
- **MediatR** — CQRS: commands/queries dispatched from controllers, handled in the Application layer (see [[Backend Architecture]])
- **AutoMapper** — DTO mapping (recommended; check current usage before relying on it everywhere)
- **FluentValidation** — validates all commands, wired via a MediatR `ValidationBehavior` pipeline
- **ASP.NET Core Identity / JWT** — authentication, RBAC, tenant resolution from JWT claim
- **Serilog** — structured logging, wired 2026-12-21: console + rolling JSON file (`App_Data/logs`, 30 days) + **Seq** (free for one user, self-hosted) when `Diagnostics:SeqUrl` is set; correlation id, tenant and user on every line; browser errors sent to the server (see [[Backend Architecture]] → Logging, `docs/logging-plan.md`)
- Generic Repository pattern + Unit of Work (`IGenericRepository`, `IUnitOfWork` in `PMS.Application`)
- Deployment target: IIS, Azure App Service, or Linux containers (AWS EC2) — cloud-agnostic by design

## Database — PostgreSQL
- Chosen for strong ACID compliance (POS/inventory correctness) and B-tree indexing at scale (20k+ SKUs)
- JSONB available for flexible metadata/rule storage where useful (e.g. `Promotions.RuleConditions`)
- Optimistic concurrency on `InventoryStock` via PostgreSQL `xmin` (mapped as an EF Core concurrency token) — confirmed in code, see [[Database Schema]]
- All monetary values `numeric(18,2)`; unit cost/price needing sub-cent precision `numeric(18,4)`; all timestamps `timestamptz` (UTC)
- Single currency per tenant (`Tenants.CurrencyCode`, ISO 4217)

## Frontend — Angular 20 (TypeScript)
- **Standalone components only** — no NgModules (see [[Frontend Architecture]])
- Lazy loading via `loadComponent()` per route — the POS module must load and become interactive first
- **NgRx** specified for cart/session/store-context state in the docs — **not actually implemented yet**; current code uses plain Angular signals/services (see [[Implementation Status]])
- UI approach: dark, minimalist, Square/Clover POS-inspired (see [[Dark Theme Design System]])
- **Transloco** (`@jsverse/transloco`) — runtime i18n, English + Arabic (RTL); `Intl` for dates/numbers/currency (see [[Localization]])
- Fonts: Inter + IBM Plex Sans Arabic
- Real HTTP API for auth, catalog (products/categories), inventory and stores; every screen now reads the real API (the mock `StaticDataService` was removed 2026-12-20)

## Testing
- Backend: xUnit — unit tests + integration tests via `CustomWebApplicationFactory` on **real PostgreSQL** (Testcontainers, or the server in `PMS_TEST_POSTGRES`); a fresh migrated DB per test class
- CI: `.github/workflows/ci.yml` — backend build + tests, frontend `i18n:check` + production build, then Playwright e2e against a Postgres service
- Repository: public on GitHub since 2026-12-19; only the owner pushes, `master` changes only through pull requests (ruleset), fork PR workflows wait for approval — see `SECURITY.md` and CLAUDE.md *Repository protection*
- Frontend: **Playwright** e2e (`npm run e2e`) against the real API + PostgreSQL — localization audit of every screen in en/ar and feature walkthroughs; `npm run i18n:check` for translation-key parity

## Offline strategy (POS)
- **IndexedDB** via an Angular service for local transactional storage of offline sales
- Batch sync to the .NET API on reconnect; server does ACID reconciliation; offline sales are never deleted locally
- Not implemented yet — see [[Offline Sync]] and [[Implementation Status]]

## Planned / future
- **Redis** (v2.0) — session management and caching (product catalog metadata, permissions, large price books)
- **React Native or .NET MAUI** — mobile manager app
- Message queues (Azure Service Bus / RabbitMQ) for async accounting/eCommerce sync, if integration complexity requires it
- Payment gateway integration — currently a placeholder adapter (`PaymentGatewayAdapter`) with no real gateway wired in

## Note on version drift
Build artifacts in the repo show both `net9.0` and `net10.0` output folders under `obj/`, consistent with a recent upgrade to .NET 10 — if something behaves unexpectedly on build, check the target framework in the `.csproj` files matches `net10.0` before assuming a code bug.
