# PMS — Product Management System

A multi-tenant point-of-sale and retail back office: a cashier screen (that keeps selling when the internet drops), products with variants and barcodes, stock per branch, purchasing from suppliers, returns, customers and loyalty points, promotions, expenses and reports. Each business (tenant) shares one deployment with its data kept separate.

The whole app is **bilingual: English and Arabic (right-to-left)**. Each user picks their language; the data people type stays as typed, in any language.

**Stack:** .NET 10 Web API (Clean Architecture, CQRS with MediatR, EF Core) · Angular 20 (standalone components, `@ngrx/signals`) · PostgreSQL.

## What it does

| Area | Highlights |
|---|---|
| Point of sale | Barcode/SKU scan, split payment (cash, card, wallet, loyalty points), partial payment, manual discounts within a limit, promotions, printed receipt, offline selling with sync |
| Sales & returns | Sales history, void, collecting the rest of a partly paid sale, returns with refund and restock |
| Catalog | Products with variants (size, colour…), categories and attributes, internal EAN-13 barcodes, shelf labels |
| Inventory | Stock per branch, adjustments, transfers, reorder points, one low/out-of-stock rule everywhere |
| Purchasing | Suppliers, purchase orders and receiving, supplier invoices (also imported from Excel/CSV), supplier payments; cost is a weighted average |
| Customers | Customer register, purchase history, loyalty points and tiers |
| Reports | Dashboard, sales, products, cashiers, profit, suppliers, stock value, expenses and net profit; Excel/PDF export |
| Admin | Users with Admin / Manager / Cashier roles and permissions, branches with their own time zones, settings (taxes, payment methods, discounts, loyalty, receipts) |

How to use each screen: [`docs/user-guide/`](docs/user-guide/) (Arabic and English).

## Run it locally

You need the .NET 10 SDK, Node.js 24 and PostgreSQL.

Nothing secret is committed. In Development the API reads the database connection string and the JWT signing key from **user-secrets**, and refuses to start without them:

```bash
dotnet user-secrets set "ConnectionStrings:Postgres" "Host=localhost;Port=5432;Database=pms;Username=postgres;Password=<yours>" --project src/Backend/PMS.Api
dotnet user-secrets set "Jwt:Key" "<random, 32+ bytes — e.g. openssl rand -base64 48>" --project src/Backend/PMS.Api
```

Then start the API (migrations apply on startup in Development) and the web app:

```bash
dotnet run --project src/Backend/PMS.Api --launch-profile https   # https://localhost:5002, Swagger at /swagger
cd src/Frontend && npm install && npm start                        # http://localhost:4200
```

Open http://localhost:4200, choose **Register** and create your business; you're signed in as its Admin.

Optional settings (SMTP for password-reset email, Seq for logs, `App:PublicUrl` outside Development) are in [`CLAUDE.md`](CLAUDE.md#backend).

## Tests

```bash
dotnet test                              # unit, integration (Testcontainers PostgreSQL) and architecture tests
cd src/Frontend && npm run i18n:check    # English and Arabic translations match
cd src/Frontend && npm run e2e           # Playwright, every screen in en + ar (needs PostgreSQL)
```

CI (GitHub Actions) runs all of these on every pull request, plus a secret scan, Semgrep and a NuGet advisory check.

## Repository layout

```
src/Backend/    PMS.Domain · PMS.Application (Features/<Feature>/<UseCase>/) · PMS.Infrastructure · PMS.SharedKernel · PMS.Api
src/Frontend/   Angular app (core/, features/, shared/), translations in public/i18n/{en,ar}.json, e2e/ Playwright suite
tests/          PMS.Application.UnitTests · PMS.Api.IntegrationTests · PMS.ArchitectureTests
docs/           user guide, feature plans, what's left (PMS_Unimplemented_Features.md), archive/ (original specs)
PMS_Memory/     Obsidian vault: architecture, database, every feature and its implementation status
scripts/        CI checks and the project status workbook generator
```

## Documentation

- [`CLAUDE.md`](CLAUDE.md) — the project's rules: architecture, multi-tenancy, localization, permissions, numbers, quality gates
- [`PMS_Memory/Home.md`](PMS_Memory/Home.md) — the knowledge base; [`Implementation Status`](PMS_Memory/06%20Status/Implementation%20Status.md) says what is built
- [`docs/user-guide/`](docs/user-guide/) — how to use every screen, and the main user flows
- [`docs/PMS_Unimplemented_Features.md`](docs/PMS_Unimplemented_Features.md) — what is left
- [`SECURITY.md`](SECURITY.md) — how to report a vulnerability

PMS is a personal project with one maintainer; the code is public to read, and changes are not open to the public (see `SECURITY.md`).
