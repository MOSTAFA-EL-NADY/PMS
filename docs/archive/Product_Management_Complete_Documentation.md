# Product Management System — Complete Documentation

> **Archived — original specification, not the current system.** Written before or early in development (2023–2026). The code, `CLAUDE.md`, the `PMS_Memory/` vault and `docs/user-guide/` describe PMS as it is built; where this file disagrees with them, it is out of date.

> **Consolidated documentation** for the Product Management Web Application covering project description, user flows, tech stack, structure, schema, and styling guidelines. All data from source .md files is included in full.

---

## Section 1: Project Description

### Project Description

A comprehensive web application for product management with the following features:

---

### 1) Point of Sale (POS) & Checkout

- Fast, intuitive checkout interface for cashiers
- Scan barcodes for products, including size/color variants
- Accept multiple payment types (cash, cards, wallets)
- Digital receipt generation (email/SMS)
- Quick discount application & promo codes
- Return & exchange handling workflow
- Offline POS mode (works without internet)

---

### 2) Inventory Management

- Track **real-time stock levels** across stores
- Manage variants by **size, color, style, batch, MRP**
- Low-stock alerts & automated reorder recommendations
- Bulk import/export (CSV/Excel)
- Barcode/QR code generation for SKUs
- Multi-warehouse/branch stock distribution
- Unit conversion (cases, packs → pieces)

---

### 3) Product & Catalog Features

- Comprehensive product master with attributes
- Variant matrix (size × color × style)
- Product images & descriptions
- Category and collection management
- Seasonal product tagging and trend tagging
- Barcode SKU generator for each variant

---

### 4) Reports & Analytics

- Real-time dashboards (daily/weekly/monthly sales)
- Inventory reports (aging stock, slow-moving items)
- Profit & loss summaries
- Product performance tracking
- Sales trends & seasonality insights
- Exportable reports (PDF, Excel)

---

### 5) Customer Management (CRM)

- Customer profiles & purchase history
- Loyalty program (points, tiers, rewards)
- Targeted promotions & segmented offers
- Track customer preferences & buying patterns

---

### 6) Multi-Tenancy & Multi-Store Management

- **Multi-tenant SaaS** — multiple independent clients share one hosted platform; each client is a Tenant with isolated data
- **Self-service registration** — new clients register, creating a Tenant, admin user, and first store
- Central dashboard per tenant for multiple outlets
- User roles (admin, manager, cashier) with permissions
- Stock transfer between stores within a tenant
- Centralized pricing & discount rules per tenant

---

### 7) Pricing, Discounts & Promotions

- Custom promotions (seasonal sales, bundle deals)
- Auto discount application based on rules
- Coupon codes & membership discounts
- Price book management for consistent pricing

---

### 8) Purchase & Supplier Management

- Purchase orders creation & tracking
- Vendor catalog sync (import products/vendors)
- Receive goods & stock updates
- Supplier performance metrics

---

### 9) Returns & Exchanges

- Return workflows tied to original sale
- Reason tracking for returns/exchanges
- Fraud prevention (authorizations)
- Track condition (defective, altered, restock)

---

### 10) Integration & Extensions

- Accounting integration (transactions, tax/VAT)
- eCommerce platform sync (Shopify, WooCommerce)
- Payment terminals & gateway support
- Email/SMS marketing tools
- Analytics integration (Power BI, Looker)

---

### 11) Security & Permissions

- Role-based access control (admin/cashier/manager)
- Audit logs for critical actions
- Secure login & session management
- Data backup and recovery

---

### 12) Cloud, Mobile & Offline Support

- Cloud-based dashboard accessible anywhere
- Mobile app support for managers or onboard sales
- Offline mode for POS with auto sync later
- Real-time sync across devices/stores

---

### 13) Optional Advanced Features

*(If you plan to expand later)*

- Omni-channel (in-store + online) order sync
- Click & collect / reservation system
- Staff performance tracking & commissions
- Advanced predictive analytics & trend forecasting
- AI-driven restocking recommendations
- QR codes for customer self-checkout

---

### 14) Localization (English & Arabic)

- Every screen available in **English and Arabic**, with a full **right-to-left** layout for Arabic
- **Per-user language** — each user picks their language; it's saved on their profile and follows them to any device
- Instant switching from the topbar (and on the login/register screens) — no reload
- Messages and errors in the user's language (the API returns error codes; the app translates them)
- Dates, numbers, money (tenant currency) and percentages formatted for the user's language (Western digits in Arabic)
- **Data in any language** — product, category, store and customer names, attribute keys/values and SKUs are stored exactly as typed
- Printed receipts in English; reports in the user's language
- **Every new feature ships localized** (see `PMS Rules.md` → Localization Rules)

---

## Section 2: User Flow

### User Flow Documentation

**PROJECT:** Product Management Web Application (.NET/Angular/PostgreSQL)  
**VERSION:** 1.0  
**DATE:** 2024-05-29

This document details the primary user journeys for the Product Management System, focusing on the critical paths defined by the Target User Profiles (Cashier and Store Manager).

---

### 1. Core User Flows Overview

#### 1.1. Flow Map Legend

| Icon | Description | Primary User | Feature Area |
|:-----|:------------|:-------------|:-------------|
| 🛒 | POS Checkout Process | Cashier | POS & Checkout |
| 📦 | Inventory Adjustment/Receiving | Cashier/Manager | Inventory Management |
| 📊 | Daily Performance Review | Store Manager | Reporting & Analytics |
| 👤 | Customer Profile Lookup | Cashier | CRM |

---

### 2. Detailed User Flows

#### 2.1. Flow 1: Cashier — Fast Checkout Transaction (🛒)

**Goal:** Process a standard sale quickly and accurately, adhering to the UX focus (Minimalist, Large Inputs).  
**Primary User:** Cashier

| Step | Action/Interaction | System Response/State Change | Wireframe Notes / UX Focus |
|:-----|:-------------------|:----------------------------|:---------------------------|
| 1. Load POS Screen | System loads the dedicated POS interface. | Auto-focus applied to the Product Search/Barcode Input field. | **UX Focus:** Immediate readiness for scanning (Square/Clover inspiration). |
| 2. Scan Product (Variant) | Cashier scans the product barcode or types SKU. | System queries product master. If variants exist (Size/Color), a modal/overlay appears to select the correct variant (if not already embedded in the barcode data). | **UX Focus:** Large selection buttons for variants if required. Immediate success feedback (sound/visual flash). |
| 3. Add to Cart | Selected item/variant is added to the transaction line items. | Line item displays: Product Name, Variant details, Quantity (default 1), Unit Price. Total Cart Value updates instantly at the bottom. | **UX Focus:** Clear visual separation for each line item. Easy quantity adjustment (+/- buttons). |
| 4. Apply Discount (Optional) | Cashier clicks "Apply Discount/Promo." Enters a valid coupon code or selects a pre-approved manual discount percentage (if permissions allow). | System validates coupon/discount rules. Discount amount is clearly subtracted from the subtotal. | Manager override prompt IF the discount exceeds the cashier's threshold (future enhancement, current: basic discount application). |
| 5. Finalize Payment | Cashier clicks "Complete Sale." | System presents available payment options (Cash, Card, Wallet). | **UX Focus:** Large, distinct buttons for payment methods. |
| 6. Process Payment | Cashier selects payment type (e.g., Card) and finalizes terminal interaction. | Transaction marked as PAID. System generates a unique Sale ID. | If offline, transaction is marked as OFFLINE and stored locally (Local DB/Cache). |
| 7. Receipt Generation | Cashier selects Email/SMS/No Receipt. | Digital receipt is sent/generated. System prompts for next transaction. | **UX Focus:** Clear confirmation overlay before returning to Step 1. |

---

#### 2.2. Flow 2: Cashier — Handling Returns & Exchanges (🧾)

**Goal:** Process a return quickly, updating inventory immediately (as per current protocol: no manager approval needed).  
**Primary User:** Cashier

| Step | Action/Interaction | System Response/State Change | Wireframe Notes / UX Focus |
|:-----|:-------------------|:----------------------------|:---------------------------|
| 1. Initiate Return | Cashier navigates to the "Returns" tab within the POS interface. | Input field appears to search by Original Sale ID or scan the item being returned. | **UX Focus:** Separate view from standard checkout for clarity. |
| 2. Locate Original Sale | Cashier enters Sale ID and retrieves the original transaction details. | Original line items are displayed. Cashier selects the items being returned. | Easy selection checkboxes/toggles next to each item. |
| 3. Specify Return Details | Cashier selects the Return Reason (e.g., Wrong Size, Defective). | System logs the reason against the return record. | Required field: Reason Tracking. |
| 4. Finalize Return | Cashier clicks "Process Return." | System initiates a negative transaction entry. Stock level for the specific variant is increased by the returned quantity. Refund amount is calculated and processed (Cash/Credit/Exchange). | **System Constraint:** Inventory is updated immediately, supporting the "restock the item" protocol. |
| 5. Confirmation | System confirms the refund amount and inventory adjustment. | Audit log records the Cashier ID, Time, Item, and Reason. | — |

---

#### 2.3. Flow 3: Store Manager — Daily Performance Review (📊)

**Goal:** Review critical real-time sales performance metrics (Daily Sales Tally) remotely via the Mobile App or Desk Dashboard.  
**Primary User:** Store Manager (Mobile Context)

| Step | Action/Interaction | System Response/State Change | Wireframe Notes / UX Focus |
|:-----|:-------------------|:----------------------------|:---------------------------|
| 1. Access Dashboard | Manager logs into the Mobile App and lands on the default summary screen. | System fetches data from the central reporting database/cache layer. | **Mobile UX:** Prioritize high-contrast, summarized KPI cards at the top. |
| 2. View Daily Sales KPI Card | Manager views the top card labeled "Today's Performance." | Displays: Total Sales Amount, Number of Transactions, Average Order Value, Returns Total (all for the current calendar day). | **Reporting Priority:** This must load first and be visually dominant. |
| 3. Review Payment Breakdown | Manager taps the Daily Sales KPI Card. | Detailed view opens showing the breakdown: Cash %, Card %, Wallet %, etc. | Clean, easy-to-read pie/bar chart visualization. |
| 4. Check Stock Alerts | Manager navigates to the "Alerts/Notifications" section. | System displays prioritized alerts: Low Stock (Must Restock), High Return Rate on specific item, Unusually Low Sales Volume. | **Mobile UX:** Push notification integration for critical alerts (e.g., Stockout). |
| 5. Drill Down (Profit) | Manager navigates to the "Reports" section and selects "Profit Margin Summary (Top Sellers)." | Displays a list view sorted by Gross Margin %. Shows Cost Price vs. Selling Price. | **Reporting Priority:** Highlights Top Profitable Items and Low-Margin Items. |

---

#### 2.4. Flow 4: Cashier/Manager — Receiving New Stock (📦)

**Goal:** Accurately log incoming inventory against a Purchase Order (or manually) and update real-time stock levels.  
**Primary User:** Cashier (if delegated) or Store Manager

| Step | Action/Interaction | System Response/State Change | Wireframe Notes / UX Focus |
|:-----|:-------------------|:----------------------------|:---------------------------|
| 1. Initiate Receiving | User navigates to Inventory > Stock Receiving module. Selects the originating Purchase Order (if available) or chooses "Manual Receipt." | System prepares the receiving form, pre-populating expected quantities if a PO is linked. | Clear selection mechanism for PO lookup. |
| 2. Scan Received Items | User scans the barcode/SKU of the incoming product variant. | System prompts for the quantity received for that specific variant. | Barcode scanning workflow optimized for speed (similar to POS). |
| 3. Handle Discrepancies | If the quantity received differs from the PO (or if manually entering), the user inputs the actual count. | System flags the variance for review (if PO linked). Stock is updated based on the **actual received quantity**. | Mandatory comment field for variance explanation. |
| 4. Finalize Receipt | User confirms all received goods and clicks "Finalize Stock Update." | **Database Transaction Initiated:** 1. Inventory table updated (Stock Quantity increased). 2. Audit Log entry created detailing who received, when, and from where (PO/Supplier). 3. **Real-time stock synchronization triggers** for central inventory recalculation. | **Constraint Compliance:** Relies on ACID transaction integrity for accurate stock levels. |

---

#### 2.5. Flow 5: Manager — User Role Management (🔐)

**Goal:** Create a new user account and assign the appropriate permission set (e.g., creating a new Cashier).  
**Primary User:** Store Manager

| Step | Action/Interaction | System Response/State Change | Wireframe Notes / UX Focus |
|:-----|:-------------------|:----------------------------|:---------------------------|
| 1. Access Security Settings | Manager navigates to Settings > User Management. | Displays a list of existing users with their assigned roles. | Standard administrative table view. |
| 2. Create New User | Manager clicks "Add New User." | System presents a modal form. | Form fields: Name, Email, Password (initial setup). |
| 3. Assign Role | Manager selects the Role dropdown (Admin, Manager, Cashier). | System automatically maps the role to the predefined Role-Based Access Control (RBAC) permissions matrix. | **Security:** Must clearly state which permissions are being granted/denied based on the selection. |
| 4. Save User | Manager saves the new account. | User record created in the User table. Audit log records the Manager's action. | Immediate email notification to the new user with login instructions (optional). |

---

#### 2.6. Flow 6: New Client — Tenant Registration (🏢)

**Goal:** A new client registers on the platform, creating their organization (Tenant), admin account, and first store.  
**Primary User:** New Client (unauthenticated)

| Step | Action/Interaction | System Response/State Change | Notes |
|:-----|:-------------------|:----------------------------|:------|
| 1. Visit Registration | Client navigates to the registration page. | System displays the registration form. | Public endpoint; no authentication required. |
| 2. Fill Organization Info | Client enters organization name, contact email, contact phone. | Form validates inputs in real-time. | Organization name becomes the Tenant name. |
| 3. Create Admin Account | Client enters username, email, and password for the admin user. | Password strength validation. | This user becomes the tenant admin with full permissions. |
| 4. Add First Store | Client enters store name and address. | System validates inputs. | At least one store is required during registration. |
| 5. Submit Registration | Client clicks "Create Account." | **ACID Transaction:** System creates Tenant, admin User (with Admin role), and first Store in a single database transaction. JWT is generated with TenantID. | If any step fails, the entire operation is rolled back. |
| 6. Access Dashboard | Client is redirected to the Dashboard. | System loads tenant-scoped data (empty initially). | Client can now add products, more stores, users, etc. |

**Localization:** the language picked during registration becomes the admin's saved preference; names may be in any language.

#### 2.7. Flow 7: Any User — Choosing the Interface Language (🌐)

| Step | Action/Interaction | System Response/State Change | Notes |
|:-----|:-------------------|:-----------------------------|:------|
| 1. Open the app | User opens the login page. | Shown in the device's last-used language, else the browser language. | Arabic is right-to-left. |
| 2. Switch | User clicks the language switcher. | Labels, messages, dates and numbers change instantly; layout mirrors in Arabic. | Data is never translated. |
| 3. Save | (Signed in) choice saved to the user's profile. | `PUT /api/auth/me/preferences`. | Per user, not per tenant. |
| 4. Sign in elsewhere | User signs in on another device. | The user's saved language is applied. | |

---

### 3. Offline Sync Strategy Flow (POS)

This flow details how the system handles connectivity loss during a critical POS transaction.

**Assumption:** Offline strategy dictates that local sales are never deleted, and reconciliation happens centrally upon reconnection.

| Step | Action/Interaction | System State (Offline) | System State (Online Reconnection) |
|:-----|:-------------------|:-----------------------|:-----------------------------------|
| 1. Loss of Connection | POS device loses network connectivity mid-transaction or before starting. | POS UI remains fully functional. Local transactions are flagged as OFFLINE. Inventory levels are temporarily maintained locally for checkout validation. | N/A |
| 2. Offline Sale Completion | Cashier completes the transaction using accepted payment methods (assuming payment terminal can handle offline authorization or cash is taken). | Sale record is written to the local, isolated storage (e.g., Local DB cache). A temporary ID is assigned. | N/A |
| 3. Connection Restored | Network connectivity is re-established (e.g., Wi-Fi reconnects). | The POS application initiates the sync process automatically or prompts the user. | N/A |
| 4. Data Upload & Reconciliation | The application sends the queued OFFLINE transactions in chronological order to the central .NET API. | API validates each transaction against the current central database state (primarily inventory). | Central DB commits all queued transactions via database transactions (ensuring ACID compliance). Local inventory is synchronized based on the *final* central stock count after reconciliation. |
| 5. Final Status | Local system confirms successful upload. | Local OFFLINE flag is cleared for those records. | Central reporting dashboards immediately reflect the newly synchronized sales data. |

---

### User Flow Diagram

```mermaid
flowchart TB
    subgraph Registration["Tenant Registration"]
        T1[Visit Registration] --> T2[Org Info + Admin Account]
        T2 --> T3[First Store]
        T3 --> T4[Create Tenant - ACID]
        T4 --> T5[Login & Dashboard]
    end

    subgraph Cashier["Cashier Flows"]
        A[Load POS] --> B[Scan Product]
        B --> C[Add to Cart]
        C --> D[Apply Discount]
        D --> E[Complete Sale]
        E --> F[Process Payment]
        F --> G[Receipt]
        
        R1[Returns Tab] --> R2[Locate Sale]
        R2 --> R3[Specify Reason]
        R3 --> R4[Process Return]
    end
    
    subgraph Manager["Manager Flows"]
        M1[Dashboard] --> M2[Daily KPIs]
        M2 --> M3[Payment Breakdown]
        M3 --> M4[Stock Alerts]
        M4 --> M5[Profit Report]
        
        U1[User Management] --> U2[Create User]
        U2 --> U3[Assign Role]
        U3 --> U4[Save]
    end
    
    subgraph Stock["Stock Receiving"]
        S1[Select PO] --> S2[Scan Items]
        S2 --> S3[Handle Variance]
        S3 --> S4[Finalize]
    end
    
    subgraph Offline["Offline Sync"]
        O1[Connection Lost] --> O2[Offline Sale]
        O2 --> O3[Reconnect]
        O3 --> O4[Upload Batch]
        O4 --> O5[Central Reconciliation]
    end
```

---

## Section 3: Tech Stack

### Technology Stack Documentation

**VERSION:** 1.0  
**DATE:** 2023-10-27

---

### 1. Introduction

This document outlines the recommended technology stack for the Product Management System (POS, Inventory, and CRM application). The stack is chosen based on the project's requirements for:

- High transaction consistency (ACID compliance)
- Rapid cashier workflows
- Offline capability
- Deployment flexibility (Windows/Linux environments)

---

### 2. Architectural Guidelines

- **Clean Architecture** — separation of concerns, testability, maintainability
- **Multi-tenant SaaS** — shared database with TenantID isolation; EF Core global query filters; tenant resolved from JWT
- **Multi-store operations per tenant** — real-time inventory synchronization (eventual consistency model for offline sync)
- **Robust data integrity**

---

### 3. Backend Stack (Server-Side Logic & API)

| Component | Technology | Justification / Details |
|:----------|:-----------|:------------------------|
| **Framework** | .NET 10 Web API (C#) | High performance, robust security, excellent tooling for enterprise-grade applications. Supports deployment across IIS, Azure App Service, Linux-based containers (AWS EC2). Strong typing aids reliable transactional systems. |
| **ORM** | Entity Framework Core | Object-Relational Mapping for PostgreSQL (Npgsql). Essential for ACID properties through database transactions. |
| **HTTP** | .NET HttpClientFactory | Reliable communication with external integrations (payment gateways, e-commerce platforms). |
| **Mapping** | AutoMapper | DTO (Data Transfer Object) mapping between domain models and API contracts. |
| **Security** | ASP.NET Core Identity or JWT | Role-Based Access Control (RBAC) as required by Security Feature #11. |

---

### 4. Database (Data Persistence)

| Component | Technology | Details |
|:----------|:-----------|:--------|
| **RDBMS** | PostgreSQL | Strong ACID compliance for accurate POS transactions and inventory updates. Advanced indexing for fast SKU/barcode lookups (up to 20,000+ SKUs). JSONB optional for flexible metadata. |
| **Schema** | Relational, normalized | Product Master, Variants, Sales Transactions, Inventory Logs, Customer Profiles. |
| **Concurrency** | Optimistic concurrency (PostgreSQL: EF Core `xmin` or version/timestamp column) | Implement on Inventory tables for concurrent stock updates during POS operations. |
| **Performance** | Heavy indexing | Common search fields: SKU, Barcode, Customer ID. Stored Procedures optional for complex reporting (e.g., Profit Margin). |
| **Transactions** | Explicit | All critical operations (Sales, Returns, Stock Adjustments) MUST be wrapped in explicit database transactions. |

---

### 5. Frontend Stack (Web Application & POS Interface)

| Component | Technology | Details |
|:----------|:-----------|:--------|
| **Framework** | Angular 20 (TypeScript) | Component-based structure. Strong typing integrates well with C# backend. |
| **UI** | Angular Material, PrimeNG, or Tailwind | Minimalist, high-contrast layout inspired by Square/Clover POS. |
| **Touch** | Large touch targets | Buttons, inputs, payment selectors suitable for cashier use. |
| **Performance** | Lazy loading | Load full Reporting module only when necessary; core POS loads extremely fast. |
| **State** | NgRx or similar | Manage shopping cart, user session, active store context. |
| **Localization** | Transloco + Intl | English & Arabic (RTL) translation JSON, instant switching, locale-aware dates/numbers/currency. |
| **E2E testing** | Playwright | Localization audit of every screen in both languages + feature walkthroughs. |

---

### 6. Offline & Synchronization Strategy

**Requirement:** Offline POS Mode with Auto Sync.

| Component | Technology | Details |
|:----------|:-----------|:--------|
| **Local Storage** | IndexedDB (Angular service) | Asynchronous, transactional storage. Superior to LocalStorage for complex POS sales data. |
| **Protocol** | 1. Offline Transactions | Sales recorded locally in IndexedDB. |
| | 2. Connection Restoration | Client sends batch of pending transactions to .NET API. |
| | 3. Central Reconciliation | Backend processes sales within single transaction scope per batch; updates PostgreSQL inventory based on total sold quantities. |
| | 4. Conflict Resolution | Offline sales never deleted. Conflicts (inventory quantity) managed server-side; ACID compliance for final state. |

---

### 7. Caching & Performance Optimization

| Component | Technology | Details |
|:----------|:-----------|:--------|
| **Redis** | Recommended Future Addition (v2.0) | Plan when scaling beyond initial store projections. Uses: Session Management (stateless API), Caching (Product Catalog, User Permissions, price books). |

---

### 8. External Integration Essentials

| Integration | Approach |
|:------------|:---------|
| **Payments** | Standardized REST/JSON API contracts. Backend architected to plug in gateway SDKs/APIs when available. |
| **Accounting/E-commerce Sync** | .NET async communication (e.g., Azure Service Bus, RabbitMQ) to sync transaction data without blocking main POS flow. |

---

### 9. Mobile Manager Application (Future Scope)

| Component | Technology | Details |
|:----------|:-----------|:--------|
| **Framework** | React Native or .NET MAUI (Xamarin) | React Native: mature ecosystem. .NET MAUI: leverages C#/.NET expertise, seamless .NET Web API communication. Primary focus remains Angular web application for POS. |

---

### Tech Stack Architecture Diagram

```mermaid
flowchart TB
    subgraph Client["Client Layer"]
        Angular[Angular 20]
        IndexedDB[(IndexedDB)]
    end
    
    subgraph API["API Layer"]
        NET[.NET 10 Web API]
        JWT[JWT / Identity]
    end
    
    subgraph Data["Data Layer"]
        SQL[(PostgreSQL)]
        Redis[(Redis - v2.0)]
    end
    
    subgraph External["External"]
        Payment[Payment Gateways]
        Accounting[Accounting]
        Ecommerce[Shopify/WooCommerce]
    end
    
    Angular --> NET
    Angular --> IndexedDB
    IndexedDB -.->|Offline Sync| NET
    NET --> JWT
    NET --> SQL
    NET --> Redis
    NET --> Payment
    NET --> Accounting
    NET --> Ecommerce
```

---

## Section 4: Project Structure

### Project Structure Document

**Project Name:** Product Management System (PMS)  
**Description:** A multi-tenant SaaS platform for retail Point of Sale (POS), inventory management, product catalog handling, reporting, and multi-store operations. Multiple independent clients (tenants) share a single hosted deployment with strict data isolation.  
**Stack:** .NET 10 Web API backend, Angular 20 frontend, PostgreSQL database.  
**Key Principles:** Clean Architecture, Shared-database multi-tenancy (TenantID), Relational Database (ACID compliance), Cloud-agnostic deployment (IIS, Azure, AWS).

---

### Architecture Overview Diagram

```mermaid
flowchart TB
    subgraph Presentation["Presentation Layer"]
        API[PMS.Api<br>Controllers]
    end
    
    subgraph Application["Application Layer"]
        App[PMS.Application<br>Features / CQRS]
    end
    
    subgraph Domain["Domain Layer"]
        Dom[PMS.Domain<br>Entities, Value Objects]
    end
    
    subgraph Infrastructure["Infrastructure Layer"]
        Infra[PMS.Infrastructure<br>Persistence, Services]
    end
    
    subgraph Shared["Shared"]
        DTO[PMS.SharedKernel<br>DTOs]
    end
    
    API --> App
    App --> Dom
    App --> Infra
    Infra --> Dom
    App --> DTO
```

---

### Root Directory Structure

```
├── .github/
├── docs/
├── src/
├── tests/
├── .gitignore
├── README.md
├── package.json (Frontend dependencies)
└── PMS.sln (Solution file)
```

---

### Detailed Directory Breakdown

#### 3.1. src/ (Source Code Root)

Houses backend and frontend separately to enforce Clean Architecture separation.

---

#### 3.1.1. Backend Structure — Full Tree

```
src/Backend/
│
├── PMS.Api/                          ← Presentation Layer / Entry Point
│   ├── Controllers/
│   │   ├── PosController.cs          Handles Sales, Offline Sync Processing
│   │   ├── InventoryController.cs    Stock adjustments, transfers
│   │   ├── ProductController.cs      CRUD for Catalogs/Variants
│   │   ├── ReportController.cs       Data aggregation endpoints
│   │   └── UserController.cs         Auth/Roles
│   ├── Program.cs                    Startup configuration
│   └── appsettings.json
│
├── PMS.Application/                  ← Application Layer (CQRS/Features)
│   ├── Features/
│   │   ├── ProductManagement/
│   │   │   ├── Commands/             e.g., CreateProductCommand, UpdateVariantCommand
│   │   │   ├── Queries/              e.g., GetProductDetailsQuery, GetLowStockQuery
│   │   │   └── Handlers/
│   │   ├── InventoryControl/
│   │   │   ├── Commands/             e.g., ProcessStockReceiveCommand
│   │   │   └── Queries/
│   │   ├── SalesAndPos/
│   │   │   ├── Commands/             e.g., ProcessOfflineSaleCommand, CheckoutCommand
│   │   │   └── Queries/              e.g., GetDailySalesReportQuery
│   │   └── ... (Reporting, CRM, Purchase)
│   ├── Common/                       Cross-cutting: Mappers, Validators
│   └── Interfaces/                   e.g., IEmailService
│
├── PMS.Domain/                       ← Core Business Logic / Entities
│   ├── Entities/
│   │   ├── Tenant.cs                 Multi-tenancy root entity
│   │   ├── Product.cs                Base Product (TenantID)
│   │   ├── ProductVariant.cs         SKU, Size, Color, Barcode, MRP
│   │   ├── InventoryRecord.cs        Stock Level, Location/Warehouse ID
│   │   ├── SaleTransaction.cs        Header
│   │   ├── SaleItem.cs               Line Items
│   │   ├── User.cs                   (TenantID)
│   │   └── Customer.cs              (TenantID)
│   ├── Interfaces/
│   │   └── ITenantScoped.cs          Marks entities with TenantID property
│   ├── Enums/
│   └── ValueObjects/                 e.g., Money, DiscountRule
│
├── PMS.Infrastructure/               ← External Concerns / Persistence
│   ├── Persistence/
│   │   ├── ApplicationDbContext.cs   EF Core DbContext
│   │   ├── Configurations/           Fluent API entity mappings
│   │   └── Repositories/             Implementation of repositories
│   ├── Services/
│   │   ├── BarcodeGeneratorService.cs
│   │   └── PaymentGatewayAdapter.cs  Placeholder until integration
│   └── DbScripts/
│       └── InitialSchema_v1.sql
│
└── PMS.SharedKernel/                 ← Shared Models / DTOs
    └── DTOs/
        ├── ProductVariantDTO.cs
        └── SaleTransactionDTO.cs
```

---

#### 3.1.2. Frontend Structure — Full Tree

*Focuses on UX: Minimalist, Large Touch Targets, Fast Scanning Workflow.*

```
src/Frontend/
│
├── src/app/
│   ├── core/
│   │   ├── services/                 Global services, Auth, State Management
│   │   ├── guards/                   Route access control
│   │   └── interceptors/             API request handling
│   │
│   ├── features/
│   │   ├── pos/                      Primary: Cashier / Fast Transactions
│   │   │   ├── components/
│   │   │   │   ├── CheckoutView
│   │   │   │   ├── PaymentComponent
│   │   │   │   └── ScannerInput
│   │   │   ├── pos.component.ts
│   │   │   └── pos.module.ts
│   │   │
│   │   ├── inventory/                Stock Management, Transfers, Receiving
│   │   │   ├── stock-adjustment/
│   │   │   └── stock-transfer/
│   │   │
│   │   ├── catalog/                  Product Master Data Management
│   │   │   ├── product-editor/
│   │   │   └── variant-matrix/
│   │   │
│   │   ├── reports/                  Dashboard views for Managers
│   │   │   ├── sales-summary/        Real-Time Sales Tally (Prioritized)
│   │   │   └── stock-status/         Current Stock Status Report (Prioritized)
│   │   │
│   │   └── management/               Users, Stores, Global Settings
│   │
│   ├── shared/
│   │   ├── ui-components/            BigButtons, TouchKeypad, ScannerFeedback
│   │   └── pipes-and-directives/
│   │
│   └── app.module.ts
│
├── src/environments/                 Config files
├── angular.json
└── tsconfig.json
```

---

#### Support Directories

**4.1. docs/**

| File | Purpose |
|:-----|:--------|
| PROJECTSTRUCTURE.md | This document |
| ArchitectureOverview.md | Diagrams and component interaction |
| DeploymentGuide.md | IIS/Azure setup instructions |
| API_Specification.md | API contracts |

**4.2. tests/**

| Directory | Purpose |
|:----------|:--------|
| PMS.Api.IntegrationTests/ | Integration tests targeting Controllers |
| PMS.Application.UnitTests/ | Tests for Command/Query Handlers |
| PMS.Frontend.UnitTests/ | Component/Service testing |

**4.3. .github/**

| File | Purpose |
|:-----|:--------|
| workflows/build-backend.yml | Backend CI build |
| workflows/deploy.yml | Deployment workflow |

---

### 5. Data Model Considerations (PostgreSQL Focus)

**5.1. Critical Tables Requiring Indexing/Concurrency Control**

| Table | Indexes / Notes |
|:------|:----------------|
| Tenants | Slug (Unique) |
| ProductVariants | (TenantID, SKU) Unique, (TenantID, Barcode) Unique — fast per-tenant POS scan lookups |
| InventoryStock | (TenantID, VariantID, StoreID) Unique — crucial for high-volume stock reads/writes |
| SalesOrders | (TenantID, TransactionDateTime), (TenantID, StoreID) |

**5.2. Concurrency Strategy**

- Inventory updates must use a PostgreSQL-compatible concurrency token (EF Core optimistic concurrency, e.g. `xmin` or `RowVersion` column) within database transactions.
- Prevents overselling during high POS throughput (200 tx/hr/store).

**5.3. Offline Synchronization Strategy**

- Offline POS sales stored locally (POS device/browser cache, PWA) or sent to dedicated sync endpoint.
- Transactions use **UUID primary keys** generated on-device plus StoreID/TenantID, so locally-created IDs never collide on sync.
- Central reconciliation processes offline batches asynchronously against Application Layer; ACID compliance at central DB; recalculates global inventory from validated sales totals.

---

## Section 5: Schema Design

### Schema Design Document

**Purpose:** Relational database (**PostgreSQL**) supporting a **multi-tenant** Product Management, POS, and Inventory system with .NET 10 Web API and Angular 20. Multiple independent clients (tenants) share a single database with strict data isolation via TenantID.

**Priorities:**
- Multi-tenant data isolation (shared database, TenantID filtering)
- Strong transactional consistency (ACID) for POS
- High performance for product lookups (SKU/Barcode indexing)
- Robust variant management

**Key Design Principles:**
1. **Multi-Tenancy** — Shared database with `TenantID` on all tenant-scoped tables. EF Core global query filters enforce isolation. Tenant resolved from JWT on every request.
2. **Normalization** — High normalization for master data (Products, Variants, Stores, Users)
3. **Concurrency Control** — Optimistic concurrency (e.g., Inventory stock levels)
4. **Offline Sync Preparation** — Complete, immutable records for synchronization
5. **Auditability** — Critical tables (Sales, Inventory Adjustments) track changes

---

### Entity Relationship Diagram

```mermaid
erDiagram
    Tenants ||--o{ Stores : "owns"
    Tenants ||--o{ Users : "has"
    Tenants ||--o{ Products : "has"
    Tenants ||--o{ Categories : "has"
    Tenants ||--o{ Attributes : "has"
    Tenants ||--o{ Customers : "has"
    Tenants ||--o{ Suppliers : "has"
    Tenants ||--o{ Promotions : "has"
    Tenants ||--o{ LoyaltyTiers : "has"
    
    Stores ||--o{ Users : "assigns"
    Stores ||--o{ InventoryStock : "holds"
    Roles ||--o{ Users : "assigns"
    
    Products ||--o{ ProductVariants : "has"
    Categories ||--o{ Products : "categorizes"
    Categories ||--o{ Attributes : "defines"
    Attributes ||--o{ AttributeValues : "has"
    ProductVariants }o--o{ AttributeValues : "VariantAttributeMap"
    Products ||--o{ ProductMedia : "has"
    
    ProductVariants ||--o{ InventoryStock : "tracked in"
    ProductVariants ||--o{ SalesOrderLines : "sold as"
    ProductVariants ||--o{ PurchaseOrderLines : "ordered"
    
    Users ||--o{ SalesOrders : "processes"
    Stores ||--o{ SalesOrders : "at"
    Customers ||--o{ SalesOrders : "buys"
    SalesOrders ||--o{ SalesOrderLines : "contains"
    SalesOrders ||--o{ Payments : "paid by"
    SalesOrders ||--o{ Discounts : "has"
    PaymentMethods ||--o{ Payments : "via"
    TaxRates ||--o{ SalesOrderLines : "taxed by"
    
    SalesOrders ||--o{ Returns : "returned via"
    Returns ||--o{ ReturnLines : "contains"
    SalesOrderLines ||--o{ ReturnLines : "returned as"
    
    LoyaltyTiers ||--o{ Customers : "tier"
    Customers ||--o{ LoyaltyTransactions : "earns/redeems"
    
    Suppliers ||--o{ PurchaseOrders : "supplies"
    Stores ||--o{ PurchaseOrders : "destined for"
    PurchaseOrders ||--o{ PurchaseOrderLines : "contains"
    
    Stores ||--o{ StockTransfers : "source"
    Stores ||--o{ StockTransfers : "destination"
    StockTransfers ||--o{ StockTransferLines : "contains"
    Roles ||--o{ RolePermissions : "grants"
    Permissions ||--o{ RolePermissions : "in"
```

---

### Schema Overview by Domain

```mermaid
flowchart LR
    subgraph Tenant["Multi-Tenancy"]
        Tenants
    end

    subgraph Org["Org & Users"]
        Stores
        Users
        Roles
        Permissions
        RolePermissions
    end
    
    subgraph Catalog["Catalog"]
        Products
        Categories
        Attributes
        AttributeValues
        ProductVariants
        VariantAttributeMap
        ProductMedia
    end
    
    subgraph Inventory["Inventory"]
        InventoryStock
        InventoryAuditLog
        StockTransfers
        StockTransferLines
    end
    
    subgraph Sales["Sales & POS"]
        SalesOrders
        SalesOrderLines
        Payments
        PaymentMethods
        TaxRates
        Discounts
        Promotions
        Returns
        ReturnLines
    end
    
    subgraph CRM["CRM"]
        Customers
        LoyaltyTransactions
        LoyaltyTiers
    end
    
    subgraph Purchasing["Purchasing"]
        Suppliers
        PurchaseOrders
        PurchaseOrderLines
    end
    
    Tenant --> Org
    Tenant --> Catalog
    Tenant --> CRM
    Tenant --> Purchasing
    Catalog --> Inventory
    Catalog --> Sales
    Org --> Sales
    Org --> Inventory
```

---

> **Schema conventions** (apply throughout): every tenant-scoped table has a **direct `TenantID`** column; FKs between tenant-scoped tables are **composite and include `TenantID`** (DB-level cross-tenant protection); sales/offline tables use **UUID PKs**; money is `numeric(18,2)` and cost/price `numeric(18,4)`; currency is **single per tenant** (`Tenants.CurrencyCode`); timestamps are `timestamptz`; mutable entities carry `CreatedAt`/`UpdatedAt` + a concurrency token. See the canonical [product_management_schema.md](product_management_schema.md) for full detail.

### 2.1. Multi-Tenancy & Organizational Structure

| Table Name | Purpose | Key Fields | Relationships/Notes |
|:-----------|:--------|:-----------|:--------------------|
| **Tenants** | Top-level entity representing a client/organization | TenantID (PK), Name, Slug (Unique), **CurrencyCode (ISO 4217)**, ContactEmail, ContactPhone, IsActive, CreatedAt, UpdatedAt | Root entity for multi-tenancy. All tenant-scoped data chains back here. |
| **Stores** | Defines physical locations/warehouses within a tenant | StoreID (PK), **TenantID (FK)**, Name, Address, IsActive, IsWarehouse | Belongs to a Tenant. Parent entity for Inventory tracking. |
| **Users** | System login credentials and roles | UserID (PK), **TenantID (FK)**, StoreID (FK, nullable for tenant-wide admin), Username, Email, HashedPassword, RoleID (FK), IsActive, **PreferredLanguage** (`en`/`ar`) | `(TenantID, StoreID)` composite FK ensures same-tenant store. UI language is per user. |
| **Roles** | Defines permissions (Admin, Manager, Cashier) | RoleID (PK), **TenantID (FK, nullable)**, RoleName, IsSystemRole | RBAC. Permissions normalized via RolePermissions (not a JSON blob). |
| **Permissions** | Catalog of discrete permission keys | PermissionID (PK), Key (Unique), Description | System-wide reference data (not tenant-scoped). |
| **RolePermissions** | Maps roles → granted permissions | RoleID (FK), PermissionID (FK) | Composite PK. |

**Multi-Tenancy Notes:**
- Tenant resolved from JWT on every authenticated request.
- EF Core global query filters enforce `TenantID` isolation on reads (direct `TenantID` on every table → no joins needed).
- `SaveChanges` interceptor auto-sets `TenantID` on inserts.
- Composite tenant FKs make cross-tenant references impossible at the DB level.
- Registration creates Tenant + admin User + first Store in single ACID transaction.

---

### 2.2. Product Catalog & Variants (Master Data)

*Handles product attributes, sizes, colors, and unique sellable units (SKUs).*

| Table Name | Purpose | Key Fields | Relationships/Notes |
|:-----------|:--------|:-----------|:--------------------|
| **Products** | Base product definition (e.g., "T-Shirt") | ProductID (PK), **TenantID (FK)**, Name, Description, BaseCost, BasePrice, CategoryID (FK), BrandID (FK), IsActive | `BaseCost`/`BasePrice` are **defaults**; the variant value is authoritative when set. |
| **Categories** | Product classification structure | CategoryID (PK), **TenantID (FK)**, Name, ParentCategoryID (Self-Ref FK) | Belongs to a Tenant. Hierarchical categorization. |
| **Attributes** | Dimension types (e.g., Size, Color, Style) | AttributeID (PK), **TenantID (FK)**, **CategoryID (FK)**, Name | Belongs to a Tenant and a Category. |
| **AttributeValues** | Specific values (e.g., S, M, L for Size) | ValueID (PK), **TenantID (FK)**, AttributeID (FK), ValueName, SortOrder | Direct tenant scope; composite FK `(TenantID, AttributeID)`. |
| **ProductVariants** | Specific sellable SKU (e.g., T-Shirt Blue Medium) | VariantID (PK), **TenantID (FK)**, ProductID (FK), SKU, Barcode (Optional), **CostPrice (authoritative)**, **SellingPrice (authoritative)**, IsActive | **SKU/Barcode unique _per tenant_** — `(TenantID, SKU)` / `(TenantID, Barcode)`. |
| **VariantAttributeMap** | Links Variants to attribute values | **TenantID (FK)**, VariantID (FK), ValueID (FK) | Composite PK; chosen values must belong to the product's category (app-layer rule). |
| **ProductMedia** | Images and metadata | MediaID (PK), **TenantID (FK)**, VariantID (FK, Nullable), ProductID (FK, Nullable), Url, IsPrimary, MediaType | CHECK: exactly one of Product/Variant set. |

**Pricing/cost source of truth:** `ProductVariants.SellingPrice` (selling) and `ProductVariants.CostPrice` (cost, a weighted average updated on PO receipt, restocked return and void) are authoritative; `Products.Base*` are defaults. `PurchaseOrderLines.CostPerUnitReceived` is the historical receipt cost (audit only).

---

### 2.3. Inventory Management

*Real-time stock levels per location; movement auditing.*

| Table Name | Purpose | Key Fields | Relationships/Notes |
|:-----------|:--------|:-----------|:--------------------|
| **InventoryStock** | **Real-time Stock Levels** (most frequently updated) | StockID (PK), **TenantID (FK)**, VariantID (FK), StoreID (FK), QuantityOnHand, **concurrency token** (`xmin`/RowVersion) | Unique index on (TenantID, VariantID, StoreID) |
| **InventoryAuditLog** | Immutable log of stock movements | LogID (PK, UUID), **TenantID (FK)**, VariantID (FK), StoreID (FK), **TransactionType (enum)**, QuantityChange, **BalanceAfter**, ReferenceType, ReferenceID, Timestamp, UserID (FK) | Enum types: PO_Receipt, Sale, Return, TransferOut/In, Adjustment |
| **StockTransfers** | Header: stock moving between stores | TransferID (PK), **TenantID (FK)**, SourceStoreID (FK), DestinationStoreID (FK), TransferDate, Status (Pending, Shipped, Received) | Both store FKs composite with TenantID |
| **StockTransferLines** | Which variants/quantities move | TransferLineID (PK), **TenantID (FK)**, TransferID (FK), VariantID (FK), QuantityRequested, QuantityReceived | Required — transfers move nothing without lines |

---

### 2.4. Sales and POS Operations

*Transaction lifecycle; ACID via explicit transactions.*

| Table Name | Purpose | Key Fields | Relationships/Notes |
|:-----------|:--------|:-----------|:--------------------|
| **SalesOrders** | Header record for transaction | OrderID (PK, **UUID**), **TenantID (FK)**, StoreID (FK), UserID (FK - Cashier), **CustomerID (FK, nullable)**, TransactionDateTime, SubTotal, DiscountTotal, **TaxTotal**, TotalAmount, OrderStatus (Completed, PendingSync, Returned, PartiallyReturned) | UUID PK for offline gen. **No payment method on header** (see Payments). |
| **SalesOrderLines** | Item details within order | LineID (PK, **UUID**), **TenantID (FK)**, OrderID (FK), VariantID (FK), Quantity, UnitPrice, LineDiscount, **TaxRateID (FK)**, TaxAmount, LineTotal | Composite FK `(TenantID, OrderID)` |
| **Payments** | How order was paid | PaymentID (PK, **UUID**), **TenantID (FK)**, OrderID (FK), PaymentMethodID (FK), AmountPaid, TransactionReference | Multiple payments per order (cash + card split) — sole payment record |
| **PaymentMethods** | Cash, Card, Wallet, etc. | PaymentMethodID (PK), **TenantID (FK, nullable)**, Name, IsActive | Nullable TenantID for system defaults. |
| **TaxRates** | Tax/VAT rates for line items | TaxRateID (PK), **TenantID (FK)**, Name, RatePercent, IsActive | Referenced by SalesOrderLines |
| **Discounts** | Applied discounts (promo/manual) | DiscountID (PK), **TenantID (FK)**, OrderID (FK), **PromotionID (FK, Nullable)**, Scope (Order/Line), LineID (FK, Nullable), DiscountAmount, Reason | `PromotionID` nullable for manual; `Scope`+`LineID` distinguish order/line discounts |
| **Promotions** | Active sales/promo rules | PromotionID (PK), **TenantID (FK)**, Name, Type, StartDate, EndDate, DiscountValue/Percentage, RuleConditions | Linked to Discounts on application. |

---

### 2.5. Returns & Refunds

| Table Name | Purpose | Key Fields | Relationships/Notes |
|:-----------|:--------|:-----------|:--------------------|
| **Returns** | Header for a return against an original sale | ReturnID (PK, **UUID**), **TenantID (FK)**, OriginalOrderID (FK), StoreID (FK), UserID (FK), ReturnDateTime, RefundTotal, RefundMethodID (FK), Status | Drives restock via InventoryAuditLog (Return type) |
| **ReturnLines** | Line items being returned | ReturnLineID (PK, **UUID**), **TenantID (FK)**, ReturnID (FK), OriginalLineID (FK), VariantID (FK), Quantity, RefundAmount, Restock (bool) | `Restock` controls stock increment (damaged goods may not restock) |

---

### 2.6. Customer Management (CRM)

| Table Name | Purpose | Key Fields | Relationships/Notes |
|:-----------|:--------|:-----------|:--------------------|
| **Customers** | Central customer profiles | CustomerID (PK), **TenantID (FK)**, FirstName, LastName, Email, Phone, DateJoined, **LoyaltyTierID (FK, nullable)**, CurrentLoyaltyPoints | `CurrentLoyaltyPoints` is a cached balance from the ledger. |
| **LoyaltyTransactions** | Immutable points ledger | LoyaltyTxnID (PK), **TenantID (FK)**, CustomerID (FK), OrderID (FK, nullable), ReturnID (FK, nullable), PointsDelta, Reason, Timestamp | Source of truth for points; enables audit + reversal on returns |
| **LoyaltyTiers** | Tiers (Bronze, Silver, Gold) | TierID (PK), **TenantID (FK)**, Name, RequiredPointsThreshold | Belongs to a Tenant. |

> **Removed** the `CustomerPurchases` junction — a sale links to a customer via the nullable `SalesOrders.CustomerID`; purchase history is a query over `SalesOrders`.

---

### 2.7. Purchasing and Suppliers

| Table Name | Purpose | Key Fields | Relationships/Notes |
|:-----------|:--------|:-----------|:--------------------|
| **Suppliers** | Vendor information | SupplierID (PK), **TenantID (FK)**, Name, ContactInfo, IsActive | Belongs to a Tenant. |
| **PurchaseOrders** | Orders to suppliers | POID (PK), **TenantID (FK)**, SupplierID (FK), StoreID (FK - Destination), OrderDate, ExpectedDate, Status (Draft, Ordered, PartiallyReceived, Received, Closed) | Composite FKs include TenantID. |
| **PurchaseOrderLines** | Items in PO | POLineID (PK), **TenantID (FK)**, POID (FK), VariantID (FK), QuantityOrdered, **QuantityReceived**, CostPerUnitReceived | `QuantityReceived` supports partial receipts; on receipt averages the cost into the variant cost (weighted by stock on hand) + audit log |

---

### 3. Reporting & Analytics Schema

*Uses materialized views or indexed summary tables from SalesOrders, SalesOrderLines, InventoryAuditLog. All queries remain tenant-filtered.*

| View / Process | Purpose |
|:---------------|:--------|
| **Daily Sales Summary View** | Aggregates SalesOrders + Payments by Day/Store/PaymentMethod, net of Returns (Real-Time Sales Tally) |
| **Inventory Valuation Table** | Scheduled process: InventoryStock × authoritative `ProductVariants.CostPrice` for Stock Value |
| **Profitability View** | SalesOrderLines (SellingPrice, net of tax/discount) with each line's own `UnitCost` (the cost at the time of sale) → Gross Margin % |

---

### 4. Data Consistency and Concurrency Strategy

| Scenario | Strategy |
|:---------|:---------|
| **POS Transactions** | All inserts into SalesOrders, SalesOrderLines, Payments, and updates to InventoryStock within **single, isolated** database transaction (ACID) |
| **Inventory Updates** | Decrement InventoryStock on sale. Use **PostgreSQL-compatible concurrency token** (`xmin`/RowVersion). If conflict → rollback, prompt cashier to re-scan/reconfirm |
| **Offline Sync** | Offline transactions use **UUID PKs** and OrderStatus = PendingSync. IDs are globally unique → no remapping on sync. On sync: validate + finalize, update central inventory via ACID |
| **Returns** | Returns + ReturnLines, refund (Payments/refund method), loyalty reversal (LoyaltyTransactions), and restock (InventoryStock + AuditLog) in one transaction |
| **Attribute/Category integrity** | VariantAttributeMap values must match the product's category attributes (FluentValidation in app layer) |

---

### 5. Indexing Strategy (Critical for Performance)

*PostgreSQL uses B-tree indexes; there is no SQL-Server "clustered" index (terminology removed).*

| Table | Indexed Columns | Rationale |
|:------|:----------------|:----------|
| **Tenants** | Slug (Unique) | Fast tenant resolution |
| **Stores** | TenantID | Store listing per tenant |
| **Products** | TenantID | Product listing per tenant |
| **ProductVariants** | **(TenantID, SKU) Unique**, **(TenantID, Barcode) Unique** | **Fast POS lookup, per-tenant uniqueness** |
| **InventoryStock** | (TenantID, VariantID, StoreID) Unique | Fast stock lookup per item per store |
| **SalesOrders** | (TenantID, TransactionDateTime), (TenantID, StoreID), (TenantID, CustomerID) | Dashboards, customer history |
| **SalesOrderLines** | (TenantID, OrderID), (TenantID, VariantID) | Product performance, line tracing |
| **Customers** | (TenantID, Phone), (TenantID, Email) | Quick customer lookup at checkout |
| **Suppliers** | TenantID | Supplier listing per tenant |
| **Attributes** | (TenantID, CategoryID) | Fast attribute lookups per category |
| **Users** | (TenantID, Email) | User lookup per tenant |
| **InventoryAuditLog** | (TenantID, ReferenceType, ReferenceID) | Trace sale/return/PO impact on stock |
| **Returns** | (TenantID, OriginalOrderID) | Locating returns against an order |

---

## Section 6: Styling Guidelines

### Styling Guidelines Document

**Clothing Store Admin Dashboard & POS**

---

### 1. Introduction & Philosophy

Styling standards for the Clothing Store Admin Dashboard and POS web application: design principles, color palette, typography, dynamic backgrounds, and UI components. The goal is an interface that is **Minimalist, Functional, and optimized for speed**, especially for Cashier POS use.

**Core UX Focus Areas:**
1. **Minimalist & Functional** — Clean, high-contrast dark theme; limited visual noise; focus on actionable elements
2. **Large Touch Targets** — Essential controls (Add to Cart, Payment, Quantity, Search) large and easily tappable
3. **Speed & Clarity** — Immediate, unambiguous feedback (successful scan, transaction complete)

---

### 2. Color Palette (Dark Theme)

Dark theme for reduced glare during long shifts.

| Role | Token | Hex / RGBA | Usage |
|:-----|:------|:-----------|:------|
| **Page Background** | Background | `#0a0a0f` | Main canvas background |
| **Sidebar** | Sidebar BG | `rgba(20, 20, 30, 0.95)` | Sidebar, navigation |
| **Panel** | Panel BG | `rgba(25, 25, 40, 0.6)` | Main content panels |
| **Card/Surface** | Card BG | `rgba(35, 35, 50, 0.8)` | Cards, tables, modals |
| **Primary** | Primary | `#8b5cf6` | CTAs, buttons, links, accents, selected states |
| **Primary Hover** | Primary Hover | `#7c3aed` | Button hover state |
| **Primary Light** | Primary Light | `#a78bfa` | Highlights, active nav states |
| **Text Primary** | Text Primary | `#fff` / `rgba(255,255,255,0.9)` | Headings, primary text |
| **Text Secondary** | Text Secondary | `rgba(255,255,255,0.8)` | Body, descriptions |
| **Text Muted** | Text Muted | `rgba(255,255,255,0.6)` | Labels, captions, disabled |
| **Border** | Border | `rgba(255,255,255,0.06)` | Card borders, dividers |
| **Success** | Success | `#22c55e` | In-stock, success, positive feedback |
| **Warning/Alert** | Warning | `#eab308` | Low-stock, pending |
| **Danger/Negative** | Error | `#ef4444` | Out-of-stock, errors, delete, returns |
| **Info** | Info | `#3b82f6` | Neutral info, links |
| **Accent Teal** | Accent Teal | `#14b8a6` | Card accent, loyalty |
| **Accent Green** | Accent Green | `#22c55e` | Card accent |
| **Accent Orange** | Accent Orange | `#f97316` | Revenue, expenses, card accent |
| **Accent Yellow** | Accent Yellow | `#eab308` | Card accent |
| **Accent Pink** | Accent Pink | `#ec4899` | Card accent |
| **Accent Blue** | Accent Blue | `#3b82f6` | Card accent |

**POS Specific Color Rules:**
- Transaction totals: **Text Primary**, highly visible (32px, bold)
- Error messages (e.g., invalid barcode): **Danger** prominently
- Status badges: In stock = Success, Low = Warning, Out = Danger

---

### 3. Typography

**Font Family:** **Inter** (Google Fonts: `Inter:wght@400;500;600;700`) + **IBM Plex Sans Arabic** for Arabic text

```html
<link href="https://fonts.googleapis.com/css2?family=Inter:wght@400;500;600;700&display=swap" rel="stylesheet">
```

| Usage Context | Size (px) | Weight | Color | Notes |
|:--------------|:----------|:-------|:------|:------|
| **Page title** | 24px | Bold (700) | Text Primary | Main screen titles |
| **Section headers** | 18px | Semi-Bold (600) | Text Primary | Section headings |
| **Card title** | 16px | Semi-Bold (600) | Text Primary | Card headings |
| **Body text** | 14px | Regular (400) | Text Primary | Standard text |
| **Data table** | 14px | Regular (400) | Text Primary | Dense data display |
| **POS item list** | 14px | Regular (400) | Text Primary | Checkout items |
| **POS totals** | 32px | Bold (700) | Text Primary | **Critical:** Must be very large |
| **Labels/Captions** | 12px | Regular (400) | Text Muted | Labels, table headers |
| **Nav / Button** | 14px | Medium (500) | Text Primary | Navigation, buttons |

---

### 4. Spacing Scale

| Token | Value | Usage |
|:------|:------|:------|
| xs | 8px | Icon gaps, tight spacing |
| sm | 16px | Nav gaps, small padding |
| md | 24px | Section spacing, card padding |
| lg | 32px | Page padding, major gaps |
| xl | 48px | Hero, large sections |
| sidebar | 260px | Sidebar width |

---

### 5. Radius & Shadows

| Token | Value | Usage |
|:------|:------|:------|
| Radius sm | 8px | Buttons, inputs |
| Radius md | 12px | Cards, panels |
| Radius lg | 16px | Sidebar, modals |
| Card shadow | `0 0 60px rgba(139, 92, 246, 0.06)` | Main panels |
| Elevation | `0 2px 8px rgba(0,0,0,0.2)` | Elevated elements |

---

### 6. Iconography

- **Style:** Clean, line-based, recognizable (e.g., Lucide, Feather)
- **Size:** 18px or 24px standard
- **Color:** Text Muted (inactive); Primary (active/selected)
- **Consistency:** Same stroke weight and style

---

### 7. UI Component Guidelines

#### 7.1. Buttons

| Type | Background | Border | Text | Size |
|:-----|:-----------|:------|:----|:----|
| **Primary** | `#8b5cf6` | none | white | Min 40px height (56px for POS) |
| **Primary Hover** | `#7c3aed` | none | white | — |
| **Secondary** | transparent | 1px `rgba(255,255,255,0.2)` | white | Medium/Large |
| **Ghost** | transparent | none | Text Primary | Small, table actions |
| **Danger** | `#ef4444` | none | white | Medium/Large |
| **Premium** | `linear-gradient(135deg, #8b5cf6, #7c3aed)` | none | white | Optional accent |

**POS Checkout Rule:** "Pay" button must be the largest and most prominent during payment.

#### 7.2. Input Fields & Forms

- **Borders:** 1px `rgba(255,255,255,0.06)` default
- **Focus:** Border → Primary; optional subtle glow
- **Height:** 40px
- **Radius:** 8px
- **Labels:** Above field, 12px caption, Text Muted
- **Search (POS):** Large input, auto-focus on load

#### 7.3. Cards

- **Base:** `rgba(35, 35, 50, 0.8)`, 14px radius, 24px padding
- **Border:** 1px `rgba(255,255,255,0.06)`
- **Accent:** Optional 3px left border — Teal, Green, Orange, Blue
- **Hover:** `translateY(-2px)`, stronger shadow
- **Featured card:** Purple gradient, larger, spans 2 cols × 2 rows

#### 7.4. Main Panel

- **Background:** `rgba(25, 25, 40, 0.6)`
- **Border:** 1px `rgba(255,255,255,0.06)`
- **Radius:** 16px
- **Padding:** 32px
- **Shadow:** `0 0 60px rgba(139, 92, 246, 0.06)`

#### 7.5. Sidebar

- **Width:** 260px
- **Background:** `rgba(20, 20, 30, 0.95)`
- **Border:** 1px `rgba(255,255,255,0.06)`
- **Radius:** 16px
- **Nav item:** 12px padding, 10px radius; active = purple tint + left accent

#### 7.6. Data Tables

- **Headers:** 12px, 600 weight, Text Muted
- **Rows:** 14px body; zebra or hover highlight optional
- **Actions:** Icon buttons in last column, compact
- **Empty state:** Centered message + primary CTA
- **Avoid striping in live POS transaction list**

#### 7.7. Modals

- **Overlay:** Dark, 60% opacity
- **Panel:** Centered, 16px radius, max-width 480px (form) or 600px (confirm)
- **Header:** Title + close; optional subtitle
- **Footer:** Primary + Secondary buttons right-aligned

#### 7.8. Badges

- **Status:** Pill shape — Success (green), Warning (yellow), Error (red)
- **Count:** Small circle or pill for nav (e.g., low-stock count)

---

### 8. Dynamic Background (Optional)

For landing, hero, or marketing sections.

#### 8.1. Particle Canvas

| Property | Value |
|:---------|:------|
| **Element** | `<canvas id="particle-canvas">` |
| **Position** | `fixed`, full viewport |
| **z-index** | 0 |
| **Particles** | ~180 dots |
| **Colors** | Purple, blue, white |
| **Motion** | Drift with velocity, bounce on edges |
| **Glow** | Radial gradient on larger particles |

#### 8.2. Glow Overlay

| Property | Value |
|:---------|:------|
| **Position** | `fixed`, full viewport |
| **z-index** | 1 |
| **pointer-events** | none |
| **Effect** | Radial gradients for purple/blue haze |
| **Example** | `radial-gradient(ellipse 80% 50% at 50% -20%, rgba(120, 80, 200, 0.2), transparent)` |

#### 8.3. Floating Cards (Hero)

| Property | Value |
|:---------|:------|
| **Background** | `rgba(30, 30, 45, 0.8)` |
| **backdrop-filter** | `blur(8px)` |
| **Radius** | 12px |
| **Border** | 1px `rgba(255,255,255,0.08)` |
| **Position** | Absolute, around hero |

#### 8.4. Layer Stack (Z-Index)

| Layer | z-index |
|:------|:--------|
| Particle canvas | 0 |
| Glow overlay | 1 |
| Page content | 2+ |

**Note:** Use solid `#0a0a0f` for dashboard/POS. Use particle + glow for hero/landing only.

---

### 9. UI/UX Principles by Use Case

#### 9.1. Point of Sale (POS)

- **Item Entry:** Instant appearance; quick green flash on scan confirmation
- **Totals Area:** Fixed, high contrast; Subtotal, Tax, Discounts, Grand Total (32px bold)
- **Payment Selection:** Large buttons (Cash, Card, Wallet) — Primary or Secondary
- **Barcode Input:** Dedicated, auto-focus; resolves to product variant

#### 9.2. Inventory Management

- **Variant Matrix:** Tabbed or expandable; color swatches + text (S, M, L)
- **Low Stock:** Highlight in Warning color in lists and dashboard

#### 9.3. Mobile Manager View

- **Navigation:** Bottom nav (Dashboard, Inventory, Approvals)
- **Data:** Summaries first; drill-down for details
- **Approvals:** Large notification banners (Danger or Primary)

---

### 10. Accessibility & Conformance

1. **Contrast:** All text meets WCAG AA (4.5:1) against backgrounds
2. **Keyboard:** Critical functions (especially POS) fully operable via keyboard
3. **ARIA:** Labels for icons and dynamic status updates (e.g., "Sale completed") — translated like all other text
4. **Bilingual / RTL:** in Arabic the layout mirrors — use CSS logical properties (`margin-inline-start`, `inset-inline-end`, `text-align: start`), flip directional icons, keep emails/phones LTR, format numbers via locale pipes

---

### 11. Quick Reference — Design Tokens

| Category | Tokens |
|:---------|:-------|
| **Backgrounds** | `#0a0a0f`, `rgba(20,20,30,0.95)`, `rgba(25,25,40,0.6)`, `rgba(35,35,50,0.8)` |
| **Primary** | `#8b5cf6`, `#7c3aed`, `#a78bfa` |
| **Semantic** | Success `#22c55e`, Warning `#eab308`, Error `#ef4444` |
| **Accents** | Teal `#14b8a6`, Orange `#f97316`, Blue `#3b82f6` |
| **Text** | `#fff`, `rgba(255,255,255,0.9)`, `rgba(255,255,255,0.8)`, `rgba(255,255,255,0.6)` |
| **Spacing** | 8, 16, 24, 32, 48px |
| **Radius** | 8, 12, 16px |
| **Sidebar** | 260px |

---

*Document version: Consolidated from product_management_* source files. Use for consistent implementation across the Product Management / POS web application.*
