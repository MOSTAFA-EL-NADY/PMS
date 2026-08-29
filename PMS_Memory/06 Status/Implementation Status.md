---
tags: [status, living-doc]
---

# Implementation Status

**This is the most important note in the vault — keep it current.** Source: `docs/PMS_Unimplemented_Features.md`, cross-checked directly against the code in `src/Backend` and `src/Frontend` (controllers read, migrations listed) as of the last update. Recent commits (`git log`): `f166295 upload unimplemented feature`, `4bbb57f inventory Stock feature`, `e36d42f adding catalog prodcuts`, `82082e0 updating DB schema and some design`, `d042d4f relate attributes to category` — consistent with the phase breakdown below.

**Legend:** 🟢 Done (implemented & verified) · 🟡 Partial (started, with gaps) · 🟠 Mock (UI exists but reads `StaticDataService`) · 🔴 Not started

## Delivered phases
- **Phase 0 — Foundations**: Clean Architecture skeleton, EF Core, DI, `ApiResponse`/`PagedResult`, CORS, centralized exception middleware
- **Phase 1 — Catalog**: Products + Categories/Attributes, full CRUD, seeded — see [[Product Catalog]]
- **Phase 2 — Auth & multi-tenancy**: register, login, `/me`, JWT, route guard, tenant isolation — see [[Multi-Tenancy]]
- **Phase 3 — Inventory**: stock list, KPIs, adjust, audit log, optimistic concurrency — see [[Inventory Management]]
- **Phase 3.5 — Stock transfers**: Adjust / Transfer / Add-Item modals

## Per-feature status
| Feature | Backend | Frontend | Note |
|---|---|---|---|
| [[Product Catalog]] | 🟢 | 🟢 | core CRUD done; variant matrix/media/barcode still gaps |
| [[Multi-Tenancy]] (auth/register/login) | 🟢 | 🟢 | |
| [[Inventory Management]] | 🟢 | 🟢 | reorder alerts, bulk import, transfer history still missing |
| [[POS & Checkout]] | 🔴 | 🟠 | `PosController` is an empty class |
| [[Pricing, Discounts & Promotions]] | 🔴 | 🟠 | |
| [[Returns & Refunds]] | 🔴 | 🟠 | |
| [[CRM & Loyalty]] | 🔴 | 🟠 | |
| [[Purchasing & Suppliers]] | 🔴 | 🟠 | both PO and Suppliers screens |
| [[Reports & Analytics]] | 🔴 | 🟠 | dashboard + reports both mock |
| [[Multi-Store & RBAC]] (user mgmt) | 🟡 | 🟠 | roles seeded, no CRUD/invite; stores read-only |
| Permissions / granular RBAC | 🔴 | 🔴 | `[Authorize]` only, no permission checks |
| Settings | 🔴 | 🟠 | |
| NgRx (cart/session/store context) | — | 🔴 | currently plain signals/services, per [[Frontend Architecture]] |
| [[Offline Sync]] | 🔴 | 🔴 | |

## Partial-implementation gaps within "done" modules
- Product variants: single primary variant only, no size×color matrix, no per-variant SKU/pricing UI
- Product media: entity exists, no upload endpoint/UI
- Product edit: no Barcode field in the modal, no multi-store initial stock on create
- Inventory: no transfer-history view, ReorderPoint not editable, `Reserved` always 0
- Stores: read-only list, no create/edit UI
- Schema hardening: composite tenant FKs described in the schema doc are **not enforced at the DB level yet** — isolation currently relies on EF Core query filters + per-tenant unique indexes only (see [[Multi-Tenancy]])
- `InventoryAuditLog` has Sale/Return/Receipt transaction types defined in the enum, but only Adjustment/Transfer entries are actually produced so far

## Cross-cutting / operational gaps
- Payment gateway integration — `PaymentGatewayAdapter` is a placeholder
- Receipt generation (print/email/SMS)
- Refresh tokens, password reset / forgot-password
- Secrets management — **DB password is currently plaintext in `appsettings.Development.json`** — flag this if touching config, don't commit real secrets alongside it
- CI/CD workflows — referenced in docs (`.github/workflows/`) but not present in the repo
- Frontend unit tests (Karma) — none written yet

## How to use this note
Before telling the user or writing code that assumes a feature "already exists," check this table. If you implement or discover a change to any row here, **update this file** — it's the one note in the vault meant to be edited frequently rather than treated as a stable reference.
