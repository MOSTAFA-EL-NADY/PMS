# Product management - Project Structure

> **Archived — original specification, not the current system.** Written before or early in development (2023–2026). The code, `CLAUDE.md`, the `PMS_Memory/` vault and `docs/user-guide/` describe PMS as it is built; where this file disagrees with them, it is out of date.

## Project Structure

PROJECT STRUCTURE DOCUMENT: Product Management Web Application

1. PROJECT OVERVIEW
   1.1. Project Name: Product Management System (PMS)
   1.2. Description: A multi-tenant SaaS platform for retail Point of Sale (POS), inventory management, product catalog handling, reporting, and multi-store operations, built on a .NET 10 Web API backend, Angular 20 frontend, and PostgreSQL database. Multiple independent clients (tenants) share a single hosted deployment with strict data isolation via TenantID.
   1.3. Key Architectural Principles: Clean Architecture, Shared-database multi-tenancy (TenantID), Relational Database Schema (ACID compliance), Cloud-agnostic deployment (IIS, Azure, AWS).

2. DIRECTORY STRUCTURE (ROOT LEVEL)
   ├── .github/
   ├── docs/
   ├── src/
   ├── tests/
   ├── .gitignore
   ├── README.md
   ├── package.json (Frontend dependencies)
   └── PMS.sln (Solution file)

3. DETAILED DIRECTORY BREAKDOWN

3.1. src/ (Source Code Root)

This directory will house the backend (API) and frontend applications separately to enforce separation of concerns based on the preferred Clean Architecture.

3.1.1. src/Backend/ (API & Core Logic)
This layer implements the Business Logic, Domain Models, and Data Access, adhering to Clean Architecture separation (Core/Application/Infrastructure).

├── src/Backend/PMS.Api/ (Presentation Layer / Entry Point)
│ ├── Controllers/ (HTTP Endpoints)
│ │ ├── PosController.cs (Handles Sales, Offline Sync Processing)
│ │ ├── InventoryController.cs (Stock adjustments, transfers)
│ │ ├── ProductController.cs (CRUD for Catalogs/Variants)
│ │ ├── ReportController.cs (Data aggregation endpoints)
│ │ └── UserController.cs (Auth/Roles)
│ ├── Program.cs (Startup configuration)
│ └── appsettings.json
│
├── src/Backend/PMS.Application/ (Application Layer)
│ ├── Features/ (Feature-specific logic grouping)
│ │ ├── ProductManagement/
│ │ │ ├── Commands/ (e.g., CreateProductCommand, UpdateVariantCommand)
│ │ │ ├── Queries/ (e.g., GetProductDetailsQuery, GetLowStockQuery)
│ │ │ └── Handlers/
│ │ ├── InventoryControl/
│ │ │ ├── Commands/ (e.g., ProcessStockReceiveCommand)
│ │ │ └── Queries/
│ │ ├── SalesAndPos/
│ │ │ ├── Commands/ (e.g., ProcessOfflineSaleCommand, CheckoutCommand)
│ │ │ └── Queries/ (e.g., GetDailySalesReportQuery)
│ │ └── ... (Other feature modules: Reporting, CRM, Purchase)
│ ├── Common/ (Cross-cutting concerns: Mappers, Validators)
│ └── Interfaces/ (For abstractions needed by Application layer, e.g., IEmailService)
│
├── src/Backend/PMS.Domain/ (Core Business Logic/Entities)
│ ├── Entities/ (Core Models, heavily normalized)
│ │ ├── Tenant.cs (Multi-tenancy root entity)
│ │ ├── Product.cs (Base Product, TenantID)
│ │ ├── ProductVariant.cs (SKU, Size, Color, Barcode, MRP)
│ │ ├── InventoryRecord.cs (Stock Level, Location/Warehouse ID)
│ │ ├── SaleTransaction.cs (Header)
│ │ ├── SaleItem.cs (Line Items)
│ │ ├── User.cs (TenantID)
│ │ └── Customer.cs (TenantID)
│ ├── Interfaces/
│ │ └── ITenantScoped.cs (Marks entities with TenantID property)
│ ├── Enums/
│ └── ValueObjects/ (e.g., Money, DiscountRule)
│
├── src/Backend/PMS.Infrastructure/ (External Concerns/Persistence)
│ ├── Persistence/ (Database Access)
│ │ ├── ApplicationDbContext.cs (EF Core DbContext)
│ │ ├── Configurations/ (Fluent API mappings for entities)
│ │ └── Repositories/ (Implementation of IDbContext interfaces)
│ ├── Services/ (External integrations/Helpers)
│ │ ├── BarcodeGeneratorService.cs
│ │ └── PaymentGatewayAdapter.cs (Placeholder until integration is active)
│ └── DbScripts/
│ └── InitialSchema_v1.sql
│
├── src/Backend/PMS.SharedKernel/ (Shared Models between layers, DTOs)
├── Common/ (ApiResponse, ApiError, ErrorCodes — the translatable error-code catalogue, SupportedLanguages)
└── DTOs/
├── ProductVariantDTO.cs
└── SaleTransactionDTO.cs

3.1.2. src/Frontend/ (Angular 20 Application)
Focuses on UX principles: Minimalist, Large Touch Targets, Fast Scanning Workflow.

├── src/Frontend/src/app/
│ ├── core/
│ │ ├── services/ (Global services, Auth service, State Management)
│ │ ├── guards/ (Route access control)
│ │ ├── interceptors/ (API request handling)
│ │ └── i18n/ (LanguageService, ErrorMessageService, LocaleFormatService, Transloco loader)
│ │
│ ├── features/ (Modular organization based on primary user flows)
│ │ ├── pos/ (Primary focus for Cashier/Fast Transactions)
│ │ │ ├── components/ (CheckoutView, PaymentComponent, ScannerInput)
│ │ │ ├── pos.component.ts
│ │ │ └── pos.module.ts
│ │ │
│ │ ├── inventory/ (Stock Management, Transfers, Receiving)
│ │ │ ├── stock-adjustment/
│ │ │ └── stock-transfer/
│ │ │
│ │ ├── catalog/ (Product Master Data Management)
│ │ │ ├── product-editor/
│ │ │ └── variant-matrix/
│ │ │
│ │ ├── reports/ (Dashboard views for Managers)
│ │ │ ├── sales-summary/ (Prioritized Real-Time Sales Tally)
│ │ │ └── stock-status/ (Prioritized Current Stock Status Report)
│ │ │
│ │ └── management/ (Users, Stores, Global Settings)
│ │
│ ├── shared/ (Reusable UI components)
│ │ ├── ui-components/ (BigButtons, TouchKeypad, ScannerFeedback, LanguageSwitcher)
│ │ └── pipes-and-directives/ (locale pipes: appDate, appNumber, money, appPercent)
│ │
│ └── app.module.ts
│
├── src/Frontend/public/i18n/ (en.json, ar.json — every UI string, in both languages)
├── src/Frontend/e2e/ (Playwright: localization audit + feature tests)
├── src/Frontend/scripts/check-i18n.mjs (translation key parity check)
├── src/Frontend/src/environments/ (Config files)
├── src/Frontend/angular.json
└── src/Frontend/tsconfig.json

4. SUPPORT DIRECTORIES

4.1. docs/ (Project Documentation)
│
├── PROJECTSTRUCTURE.md (This file)
├── ArchitectureOverview.md (Diagrams and component interaction)
├── DeploymentGuide.md (IIS/Azure setup instructions)
└── API_Specification.md

4.2. tests/
│
├── tests/PMS.Api.IntegrationTests/
│ └── (Integration tests targeting Controllers)
│
├── tests/PMS.Application.UnitTests/
│ └── (Tests for Command/Query Handlers)
│
└── tests/PMS.Frontend.UnitTests/
└── (Component/Service testing)

4.3. .github/ (CI/CD & Workflow definitions)
│
├── workflows/
│ ├── build-backend.yml
│ └── deploy.yml

5. DATA MODEL CONSIDERATIONS (PostgreSQL Focus)

5.0. Multi-Tenancy:

- Shared database with a **direct TenantID on every tenant-scoped table**, including child tables (e.g. ProductVariants, SalesOrders, SalesOrderLines, Payments, InventoryStock). The earlier "inherited-only scope" model is not used.
- Foreign keys between tenant-scoped tables are **composite and include TenantID**, so the database itself rejects cross-tenant references.
- EF Core global query filters enforce tenant isolation (direct TenantID → no joins required).
- Tenant resolved from JWT on every authenticated request.
- Registration endpoint creates Tenant + admin User + first Store in single ACID transaction.

5.1. Critical Tables Requiring Indexing/Concurrency Control:

- Tenants (Slug - Unique)
- ProductVariants ((TenantID, SKU) Unique, (TenantID, Barcode) Unique) -> per-tenant uniqueness; fast POS scan lookups
- InventoryStock ((TenantID, VariantID, StoreID) Unique) -> Crucial for high-volume stock reads/writes
- SalesOrders ((TenantID, TransactionDateTime), (TenantID, StoreID))
- Users ((TenantID, Email))
- Customers ((TenantID, Phone), (TenantID, Email))

5.2. Concurrency Strategy:

- Inventory updates must use a PostgreSQL-compatible concurrency token (EF Core optimistic concurrency, e.g. `xmin` or `RowVersion` column) within database transactions to prevent overselling during high POS throughput (200 tx/hr/store).

5.3. Offline Synchronization Strategy:

- Offline POS sales are temporarily stored locally on the POS device/browser cache (if PWA supported) or sent to a dedicated sync endpoint.
- Sales/offline tables use **UUID primary keys** generated on-device, alongside StoreID and TenantID, so locally-created records never collide with central IDs on sync.
- Central reconciliation processes (likely a batch job or dedicated service running asynchronously against the Application Layer) will process these offline batches per tenant, ensuring ACID compliance at the central database level and recalculating tenant-scoped inventory based on the validated sales totals.
