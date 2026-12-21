# Product Management System (PMS) — Project Rule

## Project Overview

Multi-tenant SaaS platform for retail POS, inventory management, product catalog, reporting, and multi-store operations. Multiple independent clients (tenants) share a single hosted deployment; each tenant manages their own stores, products, and data in isolation.
Stack: .NET 10 Web API (C#) backend, Angular 20 (TypeScript) frontend, PostgreSQL database.
Architecture: Clean Architecture, ACID compliance, cloud-agnostic (IIS, Azure, AWS), shared-database multi-tenancy with TenantID isolation.
Languages: **bilingual UI — English and Arabic (RTL)**, per-user language preference; user data accepted in any language.

## Working Agreement — plan before code

Every feature, behaviour change, refactor or bug fix starts with a written proposal: scope, approach and alternatives, code details per layer (files, types, signatures, endpoint contracts, schema changes), edge cases, localization, tests, docs, and open questions. Implementation starts only after the user explicitly approves it, and any material change to the plan mid-way is confirmed again. Read-only work, questions, test runs, requested git actions and exactly-dictated trivial edits are exempt. Full text: `CLAUDE.md` → "Working Agreement".

## Features

0. **Multi-Tenancy** — Self-service registration (creates Tenant + admin User + first Store), shared-database isolation via TenantID, EF Core global query filters, JWT-based tenant resolution, tenant-scoped data for all modules
1. **POS & Checkout** — Fast cashier interface, barcode scanning (size/color variants), multi-payment (cash/card/wallet), digital receipts, discounts/promos, returns/exchanges, offline mode
2. **Inventory** — Real-time stock across stores, variant management (size/color/style/batch/MRP), low-stock alerts, bulk import/export, barcode/QR generation, multi-warehouse, unit conversion
3. **Product Catalog** — Product master with **category-scoped attributes** (each category defines its own attribute types, e.g. Shoes: size/color/brand; Electronics: type/voltage), variant matrix, images, categories/collections, seasonal/trend tagging, barcode SKU generator
4. **Reports** — Real-time dashboards (daily/weekly/monthly), inventory reports, P&L, product performance, sales trends, exportable (PDF/Excel)
5. **CRM** — Customer profiles, purchase history, loyalty (points/tiers/rewards), targeted promotions
6. **Multi-Store** — Central dashboard per tenant, user roles (admin/manager/cashier) with RBAC, stock transfers, centralized pricing
7. **Pricing** — Promotions (seasonal/bundle), auto discount rules, coupon codes, price books
8. **Purchasing** — PO creation/tracking, vendor sync, goods receiving, supplier metrics
9. **Returns** — Return workflows tied to original sale, reason tracking, fraud prevention, condition tracking
10. **Integrations** — Accounting (tax/VAT), eCommerce sync (Shopify/WooCommerce), payment gateways, email/SMS, analytics (Power BI/Looker)
11. **Security** — RBAC, audit logs, secure login/sessions, backup/recovery, tenant data isolation
12. **Cloud/Mobile/Offline** — Cloud dashboard, mobile app for managers, offline POS with auto-sync
13. **Localization** — English + Arabic (RTL) across every screen; per-user language (saved on the user, switchable anytime); API returns error codes the UI translates; locale-aware dates/numbers/currency (Western digits in Arabic); user data stored as entered in any language. **Mandatory for every feature — see "Localization Rules" below.**

## Tech Stack

### Backend
- .NET 10 Web API (C#) — enterprise-grade, IIS/Azure/Linux deployment
- Entity Framework Core — ORM, ACID transactions (Npgsql provider for PostgreSQL)
- AutoMapper — DTO mapping
- ASP.NET Core Identity / JWT — RBAC authentication
- fluent validation 
- Serilog - Seq for structured logging (wired 2026-12-21: console + JSON file + Seq when configured; see docs/logging-plan.md).
- Follow SOLID principles strictly -clean readable simple code 
- Generic Repository pattern.
- Use Global Exception Handling Middleware
- All APIs must be async
- Never access DbContext directly from Controllers.
- All queries must support pagination.
- Use projection (Select) instead of returning full entities.
- Avoid N+1 queries.
- Use AsNoTracking() for read queries.
- Use database indexes.
- Optimize product search (by name, SKU, barcode).
- Use Unified API Response pattren

### Code Quality Rules
- No duplicate logic.
- No business logic inside Controllers.
- No database logic inside Application layer.
- Keep methods small.
- Write clean, readable code.
- Use meaningful naming.

### Documentation Requirements
For each module:
Create README explaining:
Endpoints
Database tables
Business rules

### Error Handling Strategy
- Use centralized exception middleware.
- Return consistent error response: `{ success: false, errors: [{ code, devMessage, field?, params? }] }`.
- Errors carry a **code** from `ErrorCodes` (e.g. `PRODUCT.SKU_TAKEN`) that the UI translates; `devMessage` is English for logs only and is never shown to users.
- Business rules throw `BusinessRuleException` (400) / `NotFoundException` (404); unknown failures return `COMMON.UNEXPECTED` (500).
- Never expose stack trace in production.
- Log all unhandled exceptions.

### Localization Rules (mandatory for every feature)
PMS is bilingual (English + Arabic RTL). A feature is **not done** until it is fully localized:
- **API:** no user-facing text — every failure is an `ErrorCodes` code (+ params); statuses/types/reasons are stable codes; amounts are numbers and dates ISO/UTC.
- **Data:** never translated; accept **any script** (no `a-z`-only validation — use Unicode classes `\p{L}\p{M}\p{N}`).
- **UI text:** every label, button, placeholder, tooltip, aria-label and message is a translation key present in both `en.json` and `ar.json`.
- **Formatting:** dates/numbers/money/percents only through the locale pipes (`appDate`, `appNumber`, `money`, `appPercent`) — tenant currency, Western digits in Arabic.
- **RTL:** CSS logical properties only (`*-inline-start/end`), directional icons flip (`flip-rtl`), emails/phones stay LTR.
- **Data in any script:** names and other user data carry `class="data"` (or `<bdi>` inline, `isolate()` inside a translation), so an English name reads in its own order and lines up with its column on an Arabic page, and vice versa.
- **Language:** per user (`Users.PreferredLanguage`), not per tenant. Printed receipts are English-only; reports follow the user's language.
- **Tests:** `npm run i18n:check`, plus the Playwright suite — add new screens/dialogs to the localization audit and the feature flow (with Arabic data) to the feature tests.
- Full checklist: `PMS_Memory/01 Architecture/Localization.md`.

### Database
- PostgreSQL — ACID, 20k+ SKUs, heavy indexing (SKU, Barcode, CustomerID); JSONB where useful for flexible metadata
- Optimistic Concurrency — concurrency token on InventoryStock (PostgreSQL: EF Core with `xmin` or a dedicated version/`updated_at` column)
- Explicit transactions for all Sales, Returns, Stock Adjustments
- use indexes properly 

### Frontend
- Angular 20 (TypeScript) — component-based, strong typing
- UI: Angular Material / PrimeNG / Tailwind CSS — dark theme, minimalist, Square/Clover POS inspired
- NgRx — state management (cart, session, store context)
- Lazy loading — POS module loads first and fast
- Transloco — i18n (English + Arabic), RTL via CSS logical properties, `Intl`-based formatting
- Playwright — end-to-end tests, including a localization audit of every screen in both languages

### Offline Strategy
- IndexedDB (Angular service) — local transactional storage
- Batch sync to .NET API on reconnect
- Server-side ACID reconciliation; offline sales never deleted

### Future
- Redis (v2.0) — session management, caching
- React Native or .NET MAUI — mobile manager app

## Project Structure

```
PMS.sln
├── .github/workflows/ (CI/CD)
├── docs/
├── src/
│   ├── Backend/
│   │   ├── PMS.Api/              Controllers (Pos, Inventory, Product, Report, User)
│   │   ├── PMS.Application/      Features with CQRS (Commands/Queries/Handlers)
│   │   ├── PMS.Domain/           Entities, Enums, ValueObjects
│   │   ├── PMS.Infrastructure/   Persistence (DbContext, Repos), Services
│   │   └── PMS.SharedKernel/     DTOs
│   └── Frontend/
│       └── src/app/
│           ├── core/             services, guards, interceptors
│           ├── features/         pos, inventory, catalog, reports, management
│           └── shared/           ui-components, pipes-and-directives
└── tests/
    ├── PMS.Api.IntegrationTests/
    ├── PMS.Application.UnitTests/
    └── PMS.Frontend.UnitTests/
```

### Backend Layers (Clean Architecture)
- **PMS.Api** — Controllers: PosController, InventoryController, ProductController, ReportController, UserController
- **PMS.Application** — Feature folders: ProductManagement, InventoryControl, SalesAndPos (each with Commands/, Queries/, Handlers/). Common/ for mappers/validators. Interfaces/ for abstractions.
- **PMS.Domain** — Entities: Tenant, Product, ProductVariant (SKU/Size/Color/Barcode/MRP), Category, Attribute (**CategoryID** FK), AttributeValue, InventoryRecord, SaleTransaction, SaleItem, User, Customer. Interfaces: ITenantScoped (marks entities with TenantID). ValueObjects: Money, DiscountRule.
- **PMS.Infrastructure** — ApplicationDbContext, Fluent API Configurations, Repositories, BarcodeGeneratorService, PaymentGatewayAdapter, DbScripts/
- **PMS.SharedKernel** — ProductVariantDTO, SaleTransactionDTO

### Frontend Modules
- **pos/** — CheckoutView, PaymentComponent, ScannerInput (primary cashier flow)
- **inventory/** — stock-adjustment, stock-transfer
- **catalog/** — product-editor, variant-matrix
- **reports/** — sales-summary, stock-status
- **management/** — users, stores, settings, categories & attributes (category-scoped attribute definitions)
- **shared/** — BigButtons, TouchKeypad, ScannerFeedback

## Database Schema

> **Conventions:** every tenant-scoped table has a **direct `TenantID`**; FKs between tenant-scoped tables are **composite (include TenantID)**; sales/offline tables use **UUID PKs**; money `numeric(18,2)`, cost/price `numeric(18,4)`; single currency per tenant; `timestamptz`; mutable entities have `CreatedAt`/`UpdatedAt` + concurrency token. Canonical: `product_management_schema.md`.

### Multi-Tenancy (Root)
- **Tenants** (TenantID PK, Name, Slug Unique, **CurrencyCode ISO 4217**, ContactEmail, ContactPhone, IsActive, CreatedAt, UpdatedAt) — root entity for multi-tenancy; each client is a Tenant

### Org & Users (Tenant-Scoped)
- **Stores** (StoreID PK, **TenantID FK**, Name, Address, IsActive, IsWarehouse) — belongs to Tenant
- **Users** (UserID PK, **TenantID FK**, StoreID FK nullable, Username, Email, HashedPassword, RoleID FK, IsActive, **PreferredLanguage** `en`/`ar`) — `(TenantID, StoreID)` composite FK; language is per user
- **Roles** (RoleID PK, **TenantID FK nullable**, RoleName, IsSystemRole) — RBAC; permissions normalized (not JSON)
- **Permissions** (PermissionID PK, Key Unique, Description) — system-wide reference data
- **RolePermissions** (RoleID FK, PermissionID FK) — composite PK

### Product Catalog (Tenant-Scoped)
- **Products** (ProductID PK, **TenantID FK**, Name, Description, BaseCost, BasePrice, CategoryID FK, BrandID FK, IsActive) — Base* are **defaults**; variant value authoritative
- **Categories** (CategoryID PK, **TenantID FK**, Name, ParentCategoryID self-ref FK) — hierarchical
- **Attributes** (AttributeID PK, **TenantID FK**, **CategoryID FK**, Name) — dimension types **per category** (e.g. Shoes: Size, Color, Brand; Electronics: Type, Voltage)
- **AttributeValues** (ValueID PK, **TenantID FK**, AttributeID FK, ValueName, SortOrder) — composite FK `(TenantID, AttributeID)`
- **ProductVariants** (VariantID PK, **TenantID FK**, ProductID FK, SKU, Barcode, **CostPrice authoritative**, **SellingPrice authoritative**, IsActive) — **SKU/Barcode unique _per tenant_**
- **VariantAttributeMap** (**TenantID FK**, VariantID FK, ValueID FK) — composite PK; values must match product's category (app-layer rule)
- **ProductMedia** (MediaID PK, **TenantID FK**, VariantID FK nullable, ProductID FK nullable, Url, IsPrimary, MediaType) — CHECK: exactly one of Product/Variant set

### Inventory (Tenant-Scoped)
- **InventoryStock** (StockID PK, **TenantID FK**, VariantID FK, StoreID FK, QuantityOnHand, **concurrency token**) — unique (TenantID, VariantID, StoreID)
- **InventoryAuditLog** (LogID PK UUID, **TenantID FK**, VariantID FK, StoreID FK, **TransactionType enum**, QuantityChange, **BalanceAfter**, ReferenceType, ReferenceID, Timestamp, UserID FK) — immutable
- **StockTransfers** (TransferID PK, **TenantID FK**, SourceStoreID FK, DestinationStoreID FK, TransferDate, Status)
- **StockTransferLines** (TransferLineID PK, **TenantID FK**, TransferID FK, VariantID FK, QuantityRequested, QuantityReceived)

### Sales & POS (Tenant-Scoped)
- **SalesOrders** (OrderID PK **UUID**, **TenantID FK**, StoreID FK, UserID FK, **CustomerID FK nullable**, TransactionDateTime, SubTotal, DiscountTotal, **TaxTotal**, TotalAmount, OrderStatus: Completed/PendingSync/Returned/PartiallyReturned) — no payment method on header
- **SalesOrderLines** (LineID PK **UUID**, **TenantID FK**, OrderID FK, VariantID FK, Quantity, UnitPrice, LineDiscount, **TaxRateID FK**, TaxAmount, LineTotal)
- **Payments** (PaymentID PK **UUID**, **TenantID FK**, OrderID FK, PaymentMethodID FK, AmountPaid, TransactionReference) — multi-payment per order; sole payment record
- **PaymentMethods** (PaymentMethodID PK, **TenantID FK nullable**, Name, IsActive) — nullable for system defaults
- **TaxRates** (TaxRateID PK, **TenantID FK**, Name, RatePercent, IsActive)
- **Discounts** (DiscountID PK, **TenantID FK**, OrderID FK, **PromotionID FK nullable**, Scope Order/Line, LineID FK nullable, DiscountAmount, Reason)
- **Promotions** (PromotionID PK, **TenantID FK**, Name, Type, StartDate, EndDate, DiscountValue, RuleConditions) — linked to Discounts on application

### Returns & Refunds (Tenant-Scoped)
- **Returns** (ReturnID PK **UUID**, **TenantID FK**, OriginalOrderID FK, StoreID FK, UserID FK, ReturnDateTime, RefundTotal, RefundMethodID FK, Status)
- **ReturnLines** (ReturnLineID PK **UUID**, **TenantID FK**, ReturnID FK, OriginalLineID FK, VariantID FK, Quantity, RefundAmount, Restock bool)

### CRM (Tenant-Scoped)
- **Customers** (CustomerID PK, **TenantID FK**, FirstName, LastName, Email, Phone, DateJoined, **LoyaltyTierID FK nullable**, CurrentLoyaltyPoints) — points is a cached balance from the ledger
- **LoyaltyTransactions** (LoyaltyTxnID PK, **TenantID FK**, CustomerID FK, OrderID FK nullable, ReturnID FK nullable, PointsDelta, Reason, Timestamp) — source of truth for points
- **LoyaltyTiers** (TierID PK, **TenantID FK**, Name, RequiredPointsThreshold)

*(`CustomerPurchases` removed — sale→customer is the nullable `SalesOrders.CustomerID`.)*

### Purchasing (Tenant-Scoped)
- **Suppliers** (SupplierID PK, **TenantID FK**, Name, ContactInfo, IsActive)
- **PurchaseOrders** (POID PK, **TenantID FK**, SupplierID FK, StoreID FK, OrderDate, ExpectedDate, Status: Draft/Ordered/PartiallyReceived/Received/Closed)
- **PurchaseOrderLines** (POLineID PK, **TenantID FK**, POID FK, VariantID FK, QuantityOrdered, **QuantityReceived**, CostPerUnitReceived) — supports partial receipts

### Indexing Strategy
- Tenants: Slug (Unique) — fast tenant resolution
- Stores: TenantID — store listing per tenant
- Products: TenantID — product listing per tenant
- ProductVariants: **(TenantID, SKU) Unique, (TenantID, Barcode) Unique** — per-tenant fast POS lookup
- Attributes: (TenantID, CategoryID) — attribute listing and variant UI per category
- InventoryStock: (TenantID, VariantID, StoreID) Unique — stock per store
- SalesOrders: (TenantID, TransactionDateTime), (TenantID, StoreID), (TenantID, CustomerID) — dashboards, history
- SalesOrderLines: (TenantID, OrderID), (TenantID, VariantID) — product performance
- Customers: (TenantID, Phone), (TenantID, Email) — checkout lookup
- Suppliers: TenantID — supplier listing per tenant
- Users: (TenantID, Email) — user lookup per tenant
- InventoryAuditLog: (TenantID, ReferenceType, ReferenceID) — trace impact
- Returns: (TenantID, OriginalOrderID)

### Multi-Tenancy Strategy
- **Shared Database, Shared Schema** — all tenants in one DB, isolated by a **direct TenantID** on every tenant-scoped table (including child tables)
- **Composite Tenant FKs** — FKs include TenantID; DB rejects cross-tenant references
- **Tenant Resolution** — TenantID from JWT claim on every authenticated request
- **EF Core Global Query Filters** — `HasQueryFilter(e => e.TenantID == currentTenantId)` on all tenant-scoped entities (no joins needed)
- **Auto TenantID on Insert** — SaveChanges interceptor sets TenantID automatically
- **Registration** — public endpoint creates Tenant + admin User + first Store in single ACID transaction

### Data Consistency
- POS: SalesOrders + SalesOrderLines + Payments + InventoryStock in single ACID transaction
- Inventory: optimistic concurrency (PostgreSQL concurrency token); conflict = rollback + prompt re-scan
- Offline: **UUID PKs** generated on-device, Status=PendingSync; no ID remapping needed; ACID reconciliation on sync
- Returns: Returns + ReturnLines + refund + loyalty reversal + restock in one transaction
- Reporting: Daily Sales Summary View, Inventory Valuation Table, Profitability View (via Views/SP)

## User Flows

### Cashier — Fast Checkout
Load POS (auto-focus barcode) → Scan Product (variant modal if needed) → Add to Cart (qty +/-) → Apply Discount (validate rules) → Complete Sale (Cash/Card/Wallet) → Process Payment (PAID, Sale ID) → Receipt (Email/SMS)

### Cashier — Returns
Returns tab → Search by Sale ID → Select items → Specify reason (required) → Process Return (negative transaction, stock increased, refund) → Audit log

### Manager — Dashboard
KPI cards (Total Sales, Transactions, AOV, Returns) → Payment breakdown (Cash/Card/Wallet %) → Stock alerts (Low Stock, High Returns) → Profit drill down (Gross Margin %)

### Stock Receiving
Select PO or Manual → Scan items (qty per variant) → Handle discrepancies (flag variance, mandatory comment) → Finalize (DB transaction: Inventory + Audit Log + Sync)

### User Management
Settings > Users → Add New User (Name, Email, Password) → Assign Role (RBAC matrix) → Save (audit log, optional email)

### Offline Sync
Connection lost → POS functional, transactions flagged OFFLINE → Sale written to local IndexedDB → Connection restored → Batch upload to .NET API → Central ACID reconciliation → OFFLINE flag cleared → Dashboards updated

### Language Selection
Language switcher (topbar, login, register) → UI flips English ⇄ Arabic (RTL) instantly, data unchanged → while signed in, saved to the user's profile → signing in on any device applies the user's saved language; before sign-in the device remembers the last choice (fallback: browser language)

## Styling Guidelines

### Dark Theme Color Palette
- Background: `#0a0a0f` | Sidebar: `rgba(20,20,30,0.95)` | Panel: `rgba(25,25,40,0.6)` | Card: `rgba(35,35,50,0.8)`
- Primary: `#8b5cf6` | Hover: `#7c3aed` | Light: `#a78bfa`
- Text: `#fff` / `rgba(255,255,255,0.9)` / `0.8` / `0.6` (muted)
- Border: `rgba(255,255,255,0.06)`
- Success: `#22c55e` | Warning: `#eab308` | Error: `#ef4444` | Info: `#3b82f6`
- Accents: Teal `#14b8a6`, Orange `#f97316`, Pink `#ec4899`, Blue `#3b82f6`

### Typography
- Font: Inter (400, 500, 600, 700) + IBM Plex Sans Arabic for Arabic glyphs
- Page title: 24px/700 | Section: 18px/600 | Card: 16px/600 | Body: 14px/400
- **POS totals: 32px/700** (critical) | Labels: 12px/400 Muted | Nav/Button: 14px/500

### Spacing & Radius
- xs=8, sm=16, md=24, lg=32, xl=48px | Sidebar=260px
- Radius: sm=8 (buttons/inputs), md=12 (cards), lg=16 (sidebar/modals)
- Shadow: `0 0 60px rgba(139,92,246,0.06)`

### UI Components
- **Buttons:** Primary `#8b5cf6` min 40px (56px POS), Secondary transparent+border, Ghost, Danger `#ef4444`. Pay button = largest.
- **Inputs:** 40px height, 8px radius, Primary focus border. POS search: large, auto-focus.
- **Cards:** rgba(35,35,50,0.8), 14px radius, 24px padding, optional 3px left accent (Teal/Green/Orange/Blue). Hover: translateY(-2px).
- **Sidebar:** 260px, rgba(20,20,30,0.95), 16px radius, purple active nav + left accent.
- **Tables:** 12px/600 headers (Muted), 14px body, icon actions. No striping in POS list.
- **Modals:** Dark 60% overlay, centered, 16px radius, max 480-600px.
- **Badges:** Pill — Success green, Warning yellow, Error red.
- **Icons:** Lucide/Feather, 18-24px, Muted inactive / Primary active.

### POS-Specific Rules
- Totals: 32px bold, fixed, high contrast (Subtotal, Tax, Discounts, Grand Total)
- Scan: instant appearance + green flash feedback
- Payment: large Cash/Card/Wallet buttons
- Barcode input: dedicated, auto-focus, resolves to variant
- Status badges: In stock=Success, Low=Warning, Out=Danger

### RTL (Arabic)
- Whole layout mirrors under `dir="rtl"`: sidebar on the right, accent borders on the inline-start side
- CSS logical properties only — never `left`/`right`; directional icons flip
- Leave room for longer labels in either language

### Accessibility
- WCAG AA (4.5:1 contrast)
- Keyboard-operable POS
- `aria-label`s are translated like any other text
- ARIA labels for icons and status updates