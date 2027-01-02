---
tags: [architecture, multi-tenancy, core-constraint]
---

# Multi-Tenancy

This is the **single most important architectural constraint** in PMS — every entity, query, and feature must respect it. Strategy: **shared database, shared schema**, isolated by a **direct `TenantID`** column on every tenant-scoped table.

## The rules

1. **Every tenant-scoped table has a direct `TenantID` FK** — including child tables (`ProductVariants`, `InventoryStock`, and, once built, `SalesOrders`/`SalesOrderLines`/`Payments`). There is deliberately **no "inherited-only" scope** where a child table relies on a join through its parent to determine tenant ownership.
2. **Composite FKs include TenantID** — ✅ **enforced at the DB level** since migration `CompositeTenantForeignKeys` (2026-08-29). A FK between two tenant-scoped tables is `(TenantID, ForeignId)` referencing `(TenantID, Id)`, not just `ForeignId`. 17 such FKs, backed by 8 `(TenantID, Id)` unique constraints on the principal tables. PostgreSQL itself now rejects a row referencing another tenant's data — raw SQL, `IgnoreQueryFilters()`, and jobs running without tenant context all hit it.
   - **When adding a tenant-scoped relationship, make it composite the same way** — `HasForeignKey(x => new { x.TenantID, x.FkId }).HasPrincipalKey(p => new { p.TenantID, p.Id })`. See the header comment in `CatalogConfigurations.cs`.
   - `DeleteBehavior.SetNull` is **not usable** on these FKs: `ON DELETE SET NULL` nulls every column in the FK, and `TenantID` is non-nullable. `User.Store` was changed from `SetNull` to `Restrict` for this reason (stores are deactivated, not deleted, so nothing depended on the old behaviour).
   - `InventoryAuditLog` is deliberately **excluded** — it has no FKs at all, by design: it's append-only history that should outlive whatever it references. That means its `VariantId`/`StoreId` are *not* tenant-guarded by the database. Nothing reads it yet; revisit when an audit-log query is built.
3. **EF Core global query filters** — `TenantID == CurrentTenantId`, applied in `ApplicationDbContext.OnModelCreating` by **looping over every `ITenantScoped` entity type** (built with expression trees), so a new entity can't be forgotten; `DatabaseIntegrityTests` also asserts every one has a filter. Because `TenantID` is direct (not inherited), no joins are needed to filter.
4. **Auto TenantID on insert** — a `SaveChanges` interceptor (`PMS.Infrastructure/Persistence/Interceptors/TenantSaveChangesInterceptor.cs`) sets `TenantID` automatically from the current tenant context, so application code can't forget it or get it wrong. It **fails closed**: inserting a tenant-scoped row with no TenantID and no tenant context throws; a signed-in request inserting another tenant's row throws; changing a row's TenantID throws (EF already refuses that where `(TenantID, Id)` is an alternate key). Anonymous flows (registration, seeder) set TenantID explicitly.
5. **Tenant resolution from JWT** — `TenantID` is embedded in the JWT at login; every authenticated request resolves the current tenant from that claim (`HttpTenantContext` in `PMS.Api/Services/`). Local dev has a `DevTenantContext` shortcut in `PMS.Infrastructure/Services/`.
6. **Registration is one ACID transaction** — a new client's self-service registration creates a `Tenant` + admin `User` + first `Store` together; if any part fails, the whole thing rolls back. Implemented as `RegisterTenantCommand`/`RegisterTenantCommandHandler` in `PMS.Application/Features/Identity/`.
7. **Single currency per tenant** — `Tenants.CurrencyCode` (ISO 4217). All of a tenant's prices/transactions are in that one currency; there's no per-transaction currency conversion. It's returned to the UI as `user.currencyCode` (login/register/`/me`) and drives the `money` pipe. Picked on the register screen (default EGP, list `REGISTRATION_CURRENCIES` in the frontend's `app-constants.ts`; the API accepts any 3-letter code) and fixed afterwards — there is no endpoint to change it.
   - **Time zones (2026-12-20):** `Tenants.TimeZone` is the main zone (Settings → General, `PUT /api/settings/general/time-zone`, `settings.manage`; a sign-up takes the browser's zone, an unknown one falls back to `Africa/Cairo`), and each branch has `Stores.TimeZone` (starts in the main zone, changed on the branch form). They decide calendar days on the server (`Common/Time/IBusinessTimeZones`); changing the main zone doesn't move existing branches. Returned to the UI as `user.timeZone` and `StoreDto.timeZone`.
   - **Language is NOT a tenant setting** — it's per user (`Users.PreferredLanguage`); two cashiers of the same tenant can work in different languages. See [[Localization]].
   - **Tenant slugs keep Unicode letters** — an Arabic organization name produces an Arabic slug (`متجر-النخبة`), not a generic `tenant`.
8. **Per-tenant uniqueness, not global** — e.g. `ProductVariants.SKU` and `.Barcode` are unique **per tenant** (`(TenantID, SKU)`, `(TenantID, Barcode)`), not globally. Two different tenants can legitimately use the same SKU.

## Why direct TenantID (not inherited-only)

An earlier schema iteration used an "inherited-only" model where child tables had no `TenantID` of their own and relied on joining up to a tenant-scoped parent. That was replaced (see `product_management_schema.md` §7, revision #2) because it:
- blocked per-tenant unique constraints like `(TenantID, SKU)`,
- required joins for every EF Core query filter, hurting performance at POS scale,
- couldn't prevent cross-tenant references at the database level.

If you ever see a table proposed without its own `TenantID`, that's a regression back to the rejected model — flag it.

## Not-tenant-scoped (system-wide reference data)
`Permissions`, `RolePermissions`, and `Roles` rows where `TenantID IS NULL` (shared system roles). Everything else in the schema is tenant-scoped — see [[Database Schema]].

## Security layering
Global query filters + composite tenant FKs are **layered defenses**, not either/or — a bug in one shouldn't be able to leak data past the other. Admin-level platform operations (e.g. managing tenants themselves) are restricted to a separate system-admin role, distinct from a tenant's own admin: the platform admin (`PMS.Admin.Api`, its own JWT key and DB login). It has no tenant, so it reads across shops only through `PMS.Admin.Application/Common/CrossTenantReads.AcrossTenants()` (the one `IgnoreQueryFilters` Semgrep allows there), and an insert it makes into a tenant table (a password-reset token) sets `TenantID` explicitly. A suspended tenant (`Tenants.IsActive = false`, PR A2) can't sign in and its users get 401 `AUTH.TENANT_SUSPENDED` on their next request, checked in `CurrentUserPermissions` from the database.

## Verifying isolation

`dotnet test` covers this against **real PostgreSQL** (each test class gets its own migrated database — see [[Backend Architecture]]). `DatabaseIntegrityTests` asserts that every `ITenantScoped` entity has a tenant query filter and that PostgreSQL rejects a cross-tenant FK (`23503`).

To audit an existing database (e.g. the dev DB) use `PMS.Infrastructure/DbScripts/VerifyTenantIsolation.sql`:
1. lists the composite FKs (expect 17),
2. counts existing cross-tenant rows (expect 0 everywhere),
3. attempts a cross-tenant insert — **the foreign-key violation is the pass.**

Run it after any migration that touches relationships. Last run 2026-08-29: 17 FKs, 0 violations, insert rejected by `FK_ProductVariants_Products_TenantID_ProductId`.
