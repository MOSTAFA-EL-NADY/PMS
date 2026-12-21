# Product management - Schema Design

> **Archived — original specification, not the current system.** Written before or early in development (2023–2026). The code, `CLAUDE.md`, the `PMS_Memory/` vault and `docs/user-guide/` describe PMS as it is built; where this file disagrees with them, it is out of date.

## Schema Design
## SCHEMA DESIGN DOCUMENT: Product Management System

### 1. Overview & Architectural Constraints

This schema design is for a relational database (**PostgreSQL**) supporting a **multi-tenant** Product Management, POS, and Inventory system using .NET 10 Web API and Angular 20. The system is a shared SaaS platform where multiple independent clients (tenants) each manage their own stores, products, and operations within a single hosted deployment. The design prioritizes strong transactional consistency (ACID properties) required for POS operations, high performance for product lookups (indexing SKUs/Barcodes), robust structure for complex variant management, and strict tenant data isolation.

**Key Design Principles:**
1.  **Multi-Tenancy:** Shared database with a **direct `TenantID` on every tenant-scoped table** (including child tables). EF Core global query filters and middleware enforce strict tenant isolation. Each client registers as a Tenant, creates stores, and manages their data independently.
2.  **Normalization:** High normalization for master data (Products, Variants, Stores, Users). `TenantID` is deliberately denormalized onto child tables to enable query filtering and composite foreign keys (see §6).
3.  **Concurrency Control:** Use optimistic concurrency where appropriate (e.g., Inventory stock levels).
4.  **Offline Sync Preparation:** Transactions are finalized locally and synchronized, requiring complete, immutable records. Sync-affected tables use **UUID (GUID) primary keys** so offline devices can generate IDs locally without collision.
5.  **Auditability:** Critical tables (Sales, Inventory Adjustments) must track changes. Standard audit columns (`CreatedAt`, `UpdatedAt`) and a concurrency token are applied consistently across mutable entities.

#### 1.1. Conventions Applied Across the Schema

These conventions resolve ambiguities and apply globally; individual table definitions assume them rather than repeating them.

| Convention | Rule |
| :--- | :--- |
| **Tenant scoping** | Every tenant-scoped table carries a direct `TenantID` column (FK → `Tenants`). There is **no "inherited-only" scope** — child tables are denormalized with `TenantID` (see §6). |
| **Composite FKs** | Foreign keys between tenant-scoped tables are **composite and include `TenantID`** (e.g., `SalesOrderLines (TenantID, OrderID)` → `SalesOrders (TenantID, OrderID)`). This makes cross-tenant references impossible at the database level. |
| **Primary keys** | Sync-affected tables (`SalesOrders`, `SalesOrderLines`, `Payments`, `Returns`, `ReturnLines`, `InventoryAuditLog`) use **UUID** PKs generated client-side. All other tables use `bigint` identity PKs. |
| **Money types** | Monetary amounts are `numeric(18,2)`; unit costs/prices that may need sub-cent precision are `numeric(18,4)`. |
| **Currency** | Single currency per tenant: `Tenants.CurrencyCode` (ISO 4217, e.g., `USD`). All of a tenant's prices and transactions are in this currency. |
| **Timestamps** | All timestamps are `timestamptz` (UTC). |
| **Concurrency token** | Mutable, contention-prone tables (`InventoryStock`, and others as needed) use a concurrency token (PostgreSQL `xmin` mapped via EF Core, or an explicit `RowVersion` column). |
| **Audit columns** | Mutable entities include `CreatedAt`, `UpdatedAt`, and where relevant `CreatedByUserID`. Master data uses `IsActive` for soft deactivation rather than hard deletes. |

---

### 2. Core Entities and Relationships

#### 2.1. Multi-Tenancy & Organizational Structure

| Table Name | Purpose | Key Fields | Relationships/Notes |
| :--- | :--- | :--- | :--- |
| **Tenants** | Top-level entity representing a client/organization. Each tenant has isolated data. | TenantID (PK), Name, Slug (Unique), **CurrencyCode (ISO 4217)**, ContactEmail, ContactPhone, IsActive, CreatedAt, UpdatedAt | Root entity for multi-tenancy. All tenant-scoped data chains back here. |
| **Stores** | Defines physical locations/warehouses within a tenant. | StoreID (PK), **TenantID (FK)**, Name, Address, IsActive, IsWarehouse, CreatedAt, UpdatedAt | Belongs to a Tenant. Parent entity for Inventory tracking. |
| **Users** | System login credentials and roles. | UserID (PK), **TenantID (FK)**, StoreID (FK, nullable for tenant-wide admin), Username, Email, HashedPassword, RoleID (FK), IsActive, **PreferredLanguage** (`varchar(5)`, `en`/`ar`, default `en`), CreatedAt, UpdatedAt | Belongs to a Tenant. `(TenantID, StoreID)` composite FK guarantees the store belongs to the same tenant. `PreferredLanguage` is the user's UI language — **per user, not per tenant**. |
| **Roles** | Defines permissions (Admin, Manager, Cashier). | RoleID (PK), **TenantID (FK, nullable for system-wide roles)**, RoleName, IsSystemRole | RBAC. Permissions are normalized via `RolePermissions` (see below) rather than a JSON blob, so permissions are queryable and auditable. |
| **Permissions** | Catalog of discrete permission keys (e.g., `pos.discount.override`). | PermissionID (PK), Key (Unique), Description | System-wide reference data (not tenant-scoped). |
| **RolePermissions** | Maps roles to granted permissions. | RoleID (FK), PermissionID (FK) | Composite PK (RoleID, PermissionID). |

**Multi-Tenancy Strategy:**
- **Shared Database, Shared Schema** — All tenants share one database. Tenant isolation is enforced via a **direct `TenantID`** on every tenant-scoped table and EF Core global query filters.
- **Tenant Resolution** — On login, the user's `TenantID` is embedded in the JWT. All subsequent API requests resolve the current tenant from the JWT claim.
- **Data Isolation** — Every query is automatically filtered by `TenantID` using EF Core `HasQueryFilter()`. Every insert automatically sets `TenantID` from the current tenant context via a `SaveChanges` interceptor.
- **Referential Tenant Integrity** — Foreign keys between tenant-scoped tables include `TenantID` (composite FKs), so the database itself rejects any row that references another tenant's data.
- **Registration Flow** — A new client registers on the platform, which creates a Tenant record, an admin User, and their first Store in a single ACID transaction.

**Localization & text data:**
- All text columns hold **user data in any language** (UTF-8) — names, categories, attribute keys/values, SKUs, store names. Slugs and attribute keys keep Unicode letters (an Arabic organization name yields an Arabic slug).
- **Never store translated or display text.** Statuses, types and reasons are stored as stable **codes** (e.g. `Completed`, `wrongSize`) and translated by the UI.
- The user's UI language lives in `Users.PreferredLanguage`; the tenant's single currency in `Tenants.CurrencyCode` drives money formatting.

#### 2.2. Product Catalog & Variants (The Master Data)

This section handles the complexity of product attributes, sizes, colors, and unique sellable units (SKUs).

| Table Name | Purpose | Key Fields | Relationships/Notes |
| :--- | :--- | :--- | :--- |
| **Products** | Base product definition (e.g., "T-Shirt"). | ProductID (PK), **TenantID (FK)**, Name, Description, **BaseCost**, **BasePrice (default/fallback price)**, CategoryID (FK), BrandID (FK), IsActive, CreatedAt, UpdatedAt | Belongs to a Tenant. Parent to ProductVariants. `BasePrice`/`BaseCost` are **defaults** inherited by variants; the **variant value is authoritative** when set (see pricing note below). |
| **Categories** | Product classification structure. | CategoryID (PK), **TenantID (FK)**, Name, ParentCategoryID (Self-Ref FK) | Belongs to a Tenant. Supports hierarchical categorization. |
| **Attributes** | Defines dimension types (e.g., Size, Color, Style). | AttributeID (PK), **TenantID (FK)**, **CategoryID (FK)**, Name (e.g., "Size") | Belongs to a Tenant and a Category. Each category defines its own attribute types. |
| **AttributeValues** | Specific values for attributes (e.g., S, M, L for Size). | ValueID (PK), **TenantID (FK)**, AttributeID (FK), ValueName (e.g., "Medium"), SortOrder | Tenant-scoped directly. Composite FK `(TenantID, AttributeID)`. |
| **ProductVariants** | The specific sellable SKU (e.g., T-Shirt, Blue, Medium). | VariantID (PK), **TenantID (FK)**, ProductID (FK), **SKU**, **Barcode (Optional)**, **CostPrice (authoritative)**, **SellingPrice (authoritative)**, IsActive, CreatedAt, UpdatedAt | Core sellable unit. **SKU and Barcode are unique _per tenant_** — see indexing (§5). `CostPrice`/`SellingPrice` are the source of truth, defaulting from the parent Product. |
| **VariantAttributeMap** | Links Variants to their specific attribute values. | **TenantID (FK)**, VariantID (FK), ValueID (FK) | Composite PK (VariantID, ValueID). Enables the Variant Matrix. The chosen `AttributeValue`s must belong to attributes of the variant's product category (enforced in the application layer; see §4.4). |
| **ProductMedia** | Images and associated metadata. | MediaID (PK), **TenantID (FK)**, VariantID (FK, Nullable), ProductID (FK, Nullable), Url, IsPrimary, MediaType | Linked to either a Product or a specific Variant. **CHECK constraint:** exactly one of `ProductID` / `VariantID` is non-null. |

**Pricing & cost resolution (source of truth):**
- `ProductVariants.SellingPrice` is the **authoritative selling price** used by POS. In most cases it equals the parent `Products.BasePrice`, but a variant may override it.
- `ProductVariants.CostPrice` is the **authoritative current cost** used for valuation/profitability, defaulting from `Products.BaseCost` and kept as a **weighted average**: each Purchase Order receipt or purchase invoice (and each restocked return or void, at the cost the units were sold at) blends its units into it against the stock on hand in all stores. The primary variant's average is copied to `Products.BaseCost`. `PurchaseOrderLines.CostPerUnitReceived` records the historical cost at receipt time for audit; each sale line keeps its own `UnitCost`, so past profit is never recalculated.

#### 2.3. Inventory Management

Inventory must track real-time stock levels per location and support complex movement auditing.

| Table Name | Purpose | Key Fields | Relationships/Notes |
| :--- | :--- | :--- | :--- |
| **InventoryStock** | **Real-time Stock Levels.** The most frequently updated table alongside Sales. | StockID (PK), **TenantID (FK)**, VariantID (FK), StoreID (FK), QuantityOnHand, **RowVersion / `xmin` concurrency token** | Critical unique index on (TenantID, VariantID, StoreID) for fast lookups and one row per variant/store. |
| **InventoryAuditLog** | Immutable log of all stock movements (In, Out, Adjustment). | LogID (PK, UUID), **TenantID (FK)**, VariantID (FK), StoreID (FK), **TransactionType (enum)**, QuantityChange, **BalanceAfter**, ReferenceType, ReferenceID, Timestamp, UserID (FK) | Essential for reconciliation/auditing. `TransactionType` is an enum (PO_Receipt, Sale, Return, TransferOut, TransferIn, Adjustment). `BalanceAfter` records the resulting on-hand for reconciliation. `ReferenceType`+`ReferenceID` identify the source document. |
| **StockTransfers** | Header for stock moving between stores/warehouses. | TransferID (PK), **TenantID (FK)**, SourceStoreID (FK), DestinationStoreID (FK), TransferDate, Status (Pending, Shipped, Received), CreatedAt, UpdatedAt | Both store FKs are composite with `TenantID`. |
| **StockTransferLines** | Line items of a transfer (which variants/quantities move). | TransferLineID (PK), **TenantID (FK)**, TransferID (FK), VariantID (FK), QuantityRequested, QuantityReceived | Without this table a transfer cannot move any items. Drives the source-depletion and destination-restock `InventoryAuditLog` entries. |

#### 2.4. Sales and POS Operations

This handles the transaction lifecycle, emphasizing ACID compliance via explicit transactions.

| Table Name | Purpose | Key Fields | Relationships/Notes |
| :--- | :--- | :--- | :--- |
| **SalesOrders** | Header record for a transaction. | OrderID (PK, **UUID**), **TenantID (FK)**, StoreID (FK), UserID (FK - Cashier), **CustomerID (FK, nullable)**, TransactionDateTime, SubTotal, DiscountTotal, **TaxTotal**, TotalAmount, OrderStatus (Completed, PendingSync, Returned, PartiallyReturned), CreatedAt | UUID PK supports offline generation. `CustomerID` links a sale to a customer directly (replaces the old `CustomerPurchases` junction). **Payment method is NOT on the header** — see `Payments`. |
| **SalesOrderLines** | Item details within the order. | LineID (PK, **UUID**), **TenantID (FK)**, OrderID (FK), VariantID (FK), **ProductName / SKU snapshots**, Quantity, UnitPrice, LineDiscount, **TaxRateID (FK, nullable)**, **TaxRatePercent snapshot**, TaxAmount, LineTotal | Composite FK `(TenantID, OrderID)` → `SalesOrders`. Snapshots keep receipts/history stable when products are renamed or rates change. |
| **Payments** | Details of how an order was paid. | PaymentID (PK, **UUID**), **TenantID (FK)**, OrderID (FK), **Method** (code: `Cash` / `Card` / `Wallet`), AmountPaid, TenderedAmount (cash), TransactionReference (Gateway ID), PaidAt | Supports **multiple payments per order** (cash + card split). This is the only place payment method is recorded. |
| ~~**PaymentMethods**~~ | *Not built — decision 2026-10-03.* | — | Payment method is a **fixed code enum** (Cash, Card, Wallet) on `Payments.Method`, translated by the UI; add values to the enum rather than a table. |
| **TaxRates** | Tax/VAT rates applicable to line items. | TaxRateID (PK), **TenantID (FK)**, Name, RatePercent, IsActive, **IsDefault** | Referenced by `SalesOrderLines`. **One default rate per tenant** (filtered unique index) is applied to every sale line; prices are tax-exclusive. |
| **Discounts** | Records applied discounts (promo codes or manual) against an order. | DiscountID (PK), **TenantID (FK)**, OrderID (FK), **PromotionID (FK, Nullable)**, Scope (Order/Line), LineID (FK, Nullable), DiscountAmount, Reason (e.g., "BOGO", "Manager Override") | `PromotionID` is nullable for manual discounts (previously mislabeled `DiscountRuleID`, which referenced a non-existent table). `Scope` + nullable `LineID` distinguish order-level vs line-level discounts. The order's `DiscountTotal` and a line's `LineDiscount` are the rolled-up totals derived from these rows. |
| **Promotions** | Definition of active sales/promo rules. | PromotionID (PK), **TenantID (FK)**, Name, Type, StartDate, EndDate, DiscountValue/Percentage, RuleConditions (JSON) | Belongs to a Tenant. Linked to `Discounts` upon application. |

#### 2.5. Returns & Refunds

Returns are a first-class POS flow (restock + refund) and must be modeled explicitly rather than as ad-hoc negative orders.

| Table Name | Purpose | Key Fields | Relationships/Notes |
| :--- | :--- | :--- | :--- |
| **Returns** | Header for a return against an original sale. | ReturnID (PK, **UUID**), **TenantID (FK)**, OriginalOrderID (FK), StoreID (FK), UserID (FK), ReturnDateTime, RefundTotal, RefundMethodID (FK → PaymentMethods), Status | Links back to the original `SalesOrders`. Drives restock via `InventoryAuditLog` (`TransactionType = Return`). |
| **ReturnLines** | Line items being returned. | ReturnLineID (PK, **UUID**), **TenantID (FK)**, ReturnID (FK), OriginalLineID (FK → SalesOrderLines), VariantID (FK), Quantity, RefundAmount, Restock (bool) | `Restock` controls whether stock is incremented (damaged goods may not restock). |

#### 2.6. Customer Management (CRM)

| Table Name | Purpose | Key Fields | Relationships/Notes |
| :--- | :--- | :--- | :--- |
| **Customers** | Central customer profiles. | CustomerID (PK), **TenantID (FK)**, FirstName, LastName, Email, Phone, DateJoined, **LoyaltyTierID (FK, nullable)**, **CurrentLoyaltyPoints** | Belongs to a Tenant. `CurrentLoyaltyPoints` is a cached balance maintained from the `LoyaltyTransactions` ledger. |
| **LoyaltyTransactions** | Immutable ledger of points earned/redeemed. | LoyaltyTxnID (PK), **TenantID (FK)**, CustomerID (FK), OrderID (FK, nullable), ReturnID (FK, nullable), PointsDelta, Reason, Timestamp | Source of truth for the points balance; enables auditing and reversal on returns. |
| **LoyaltyTiers** | Defines tiers (Bronze, Silver, Gold). | TierID (PK), **TenantID (FK)**, Name, RequiredPointsThreshold | Belongs to a Tenant. Each tenant configures their own loyalty tiers. |

> **Removed:** the previous `CustomerPurchases` junction table. A sale links to at most one customer, which is now a nullable `CustomerID` FK on `SalesOrders`. Purchase history is a simple query over `SalesOrders` by `CustomerID`.

#### 2.7. Purchasing and Suppliers

| Table Name | Purpose | Key Fields | Relationships/Notes |
| :--- | :--- | :--- | :--- |
| **Suppliers** | Vendor information. | SupplierID (PK), **TenantID (FK)**, Name, ContactInfo, IsActive | Belongs to a Tenant. |
| **PurchaseOrders** | Tracks orders placed to suppliers. | POID (PK), **TenantID (FK)**, SupplierID (FK), StoreID (FK, Destination), OrderDate, ExpectedDate, Status (Draft, Ordered, PartiallyReceived, Received, Closed) | Composite FKs include `TenantID`. |
| **PurchaseOrderLines** | Items included in the PO. | POLineID (PK), **TenantID (FK)**, POID (FK), VariantID (FK), QuantityOrdered, **QuantityReceived**, CostPerUnitReceived | `QuantityReceived` supports partial receipts and drives the `PartiallyReceived`/`Received` PO status. On receipt, averages the received cost into `ProductVariants.CostPrice` (weighted by quantity on hand) and writes `InventoryAuditLog`. |

---

### 3. Reporting & Analytics Schema Considerations

Reporting relies on materialized views or indexed summary tables, leveraging the transaction tables (`SalesOrders`, `SalesOrderLines`, `InventoryAuditLog`). All reporting queries remain tenant-filtered.

**Critical Reporting Aggregations (Implemented via Views/SP):**

1.  **Daily Sales Summary View:** Aggregates `SalesOrders` and `Payments` by Day/Store/PaymentMethod, net of `Returns`. (Directly addresses Real-Time Sales Tally requirement).
2.  **Inventory Valuation Table:** A scheduled process or trigger updates this table based on the latest `InventoryStock` levels multiplied by the authoritative `ProductVariants.CostPrice`. (Addresses Stock Value requirement).
3.  **Profitability View:** Joins `SalesOrderLines` (SellingPrice, net of `TaxAmount`/`LineDiscount`) with `ProductVariants.CostPrice` to calculate Gross Margin %.

---

### 4. Data Consistency and Concurrency Strategy

Given the high volume potential and the need for absolute accuracy in inventory:

1.  **POS Transactions:** All insertions into `SalesOrders`, `SalesOrderLines`, `Payments`, and corresponding updates to `InventoryStock` *must* occur within a single, isolated database transaction (ACID guarantees via PostgreSQL).
2.  **Inventory Updates:**
    *   When a sale is finalized, the system must attempt to decrement stock in `InventoryStock`.
    *   **Concurrency Control:** The update query on `InventoryStock` uses a PostgreSQL-compatible concurrency token (EF Core optimistic concurrency with `xmin` or a dedicated `RowVersion` column) to ensure two concurrent cashiers do not sell the last unit improperly. If concurrency fails, the transaction must be rolled back, and the cashier must be prompted to re-scan/reconfirm.
3.  **Offline Sync:** Offline transactions are created on the device with **UUID** primary keys and `OrderStatus = PendingSync`. Because IDs are globally unique, no remapping is needed on sync. Upon synchronization, a central service validates and finalizes the record and updates central inventory via the same ACID process. Inventory reconciliation occurs centrally based on totals sold from all stores.
4.  **Returns:** Creating a `Returns` + `ReturnLines` record, refunding via `Payments`/refund method, reversing loyalty points (`LoyaltyTransactions`), and restocking (`InventoryStock` + `InventoryAuditLog`) all occur in a single transaction.
5.  **Attribute/Category Integrity (§4.4):** A variant's `VariantAttributeMap` entries must reference `AttributeValues` whose `Attribute.CategoryID` matches the variant's `Product.CategoryID`. Enforced in the application layer (FluentValidation) since PostgreSQL cannot express this with a simple FK.

---

### 5. Indexing Strategy (Critical for Performance)

The following indexes are essential, especially for the POS interface and high-volume reporting. (PostgreSQL uses B-tree indexes by default; there is no SQL-Server-style "clustered" index — the previous "Clustered" terminology has been removed.)

| Table | Indexed Columns | Type | Rationale |
| :--- | :--- | :--- | :--- |
| **Tenants** | Slug (Unique) | B-tree | Fast tenant resolution by subdomain/slug. |
| **Stores** | TenantID | B-tree | Fast store listing per tenant. |
| **Products** | TenantID | B-tree | Fast product listing per tenant. |
| **ProductVariants** | **(TenantID, SKU) Unique**, **(TenantID, Barcode) Unique** | B-tree | **Crucial for fast POS product lookup, scoped per tenant** so different tenants may reuse the same SKU/Barcode. |
| **InventoryStock** | (TenantID, VariantID, StoreID) Unique | B-tree | One row per variant/store; fast current-stock lookup. |
| **SalesOrders** | (TenantID, TransactionDateTime), (TenantID, StoreID), (TenantID, CustomerID) | B-tree | Dashboards, operational monitoring, customer history. |
| **SalesOrderLines** | (TenantID, OrderID), (TenantID, VariantID) | B-tree | Order retrieval and product-performance reporting. |
| **Customers** | (TenantID, Phone), (TenantID, Email) | B-tree | Quick customer lookup during checkout, scoped by tenant. |
| **Suppliers** | TenantID | B-tree | Supplier listing per tenant. |
| **Attributes** | (TenantID, CategoryID) | B-tree | Fast attribute lookups per category. |
| **InventoryAuditLog** | (TenantID, ReferenceType, ReferenceID) | B-tree | Tracing the impact of a specific sale/return/PO on stock. |
| **Returns** | (TenantID, OriginalOrderID) | B-tree | Locating returns against an order. |
| **Users** | (TenantID, Email) | B-tree | Fast user lookup per tenant. |

---

### 6. Multi-Tenancy Implementation Strategy

#### 6.1. Tenant Scoping Summary

**All tenant-scoped tables carry a direct `TenantID` column.** The earlier "inherited scope" model (where child tables had no `TenantID`) has been replaced, because it prevented (a) per-tenant unique constraints such as `(TenantID, SKU)`, (b) efficient EF Core global query filters without joins, and (c) database-level prevention of cross-tenant references.

| Table | TenantID | Notes |
| :--- | :--- | :--- |
| Tenants | PK (self) | Root entity |
| Stores | Direct FK | |
| Users | Direct FK | `(TenantID, StoreID)` composite FK |
| Roles | Direct FK (nullable) | Nullable for shared system roles |
| Products | Direct FK | |
| Categories | Direct FK | |
| Attributes | Direct FK | |
| AttributeValues | Direct FK | `(TenantID, AttributeID)` composite FK |
| ProductVariants | Direct FK | `(TenantID, SKU)` / `(TenantID, Barcode)` unique |
| VariantAttributeMap | Direct FK | |
| ProductMedia | Direct FK | CHECK: exactly one of Product/Variant set |
| InventoryStock | Direct FK | `(TenantID, VariantID, StoreID)` unique |
| InventoryAuditLog | Direct FK | |
| StockTransfers | Direct FK | |
| StockTransferLines | Direct FK | |
| SalesOrders | Direct FK | UUID PK; nullable CustomerID |
| SalesOrderLines | Direct FK | `(TenantID, OrderID)` composite FK |
| Payments | Direct FK | `(TenantID, OrderID)` composite FK |
| PaymentMethods | Direct FK (nullable) | Nullable for system defaults |
| TaxRates | Direct FK | |
| Discounts | Direct FK | |
| Promotions | Direct FK | |
| Returns | Direct FK | |
| ReturnLines | Direct FK | |
| Customers | Direct FK | |
| LoyaltyTransactions | Direct FK | |
| LoyaltyTiers | Direct FK | |
| Suppliers | Direct FK | |
| PurchaseOrders | Direct FK | |
| PurchaseOrderLines | Direct FK | |

Tables **not** tenant-scoped (system-wide reference data): `Permissions`, `RolePermissions` (and `Roles` rows where `TenantID IS NULL`).

#### 6.2. Backend Implementation

1. **Tenant Context Middleware:** Resolves `TenantID` from the authenticated user's JWT on every request and sets it in a scoped `ITenantContext` service.
2. **EF Core Global Query Filters:** Applied to all entities with a `TenantID` column via `HasQueryFilter(e => e.TenantID == currentTenantId)`. Because every tenant-scoped table now has a direct `TenantID`, no joins are required for filtering.
3. **Automatic TenantID on Insert:** A `SaveChanges` interceptor automatically sets `TenantID` on all new entities that implement `ITenantScoped`, preventing accidental cross-tenant writes.
4. **Composite Foreign Keys:** FKs between tenant-scoped tables include `TenantID`, so the database rejects cross-tenant references even if application code has a bug.
5. **Registration Endpoint:** Public (unauthenticated) endpoint that creates a Tenant, admin User, and first Store in a single ACID transaction.

#### 6.3. Security Considerations

- Global query filters + composite tenant FKs are the layered defense against cross-tenant data leakage.
- All API endpoints (except registration/login) require authentication and the tenant context must be resolved before any data access.
- Admin-level operations (e.g., tenant management) are restricted to a separate system admin role, not tenant admins.

---

### 7. Revision Notes (Schema Review Fixes)

This revision resolves the following design issues identified in review:

| # | Issue | Resolution |
| :--- | :--- | :--- |
| 1 | Global SKU/Barcode uniqueness collides across tenants | Per-tenant composite unique indexes `(TenantID, SKU)` / `(TenantID, Barcode)` |
| 2 | "Inherited-only" tenant scope blocked filtering & integrity | Direct `TenantID` on all child tables + composite tenant FKs |
| 3 | Payment method duplicated on order header vs `Payments` | Removed `PaymentTypeID` from `SalesOrders`; `Payments` is sole record (supports splits) |
| 4 | `Discounts.DiscountRuleID` referenced a non-existent table; muddled discount model | Renamed to nullable `PromotionID`; added `Scope` + optional `LineID`; clarified totals |
| 5 | Returns/refunds unmodeled | Added `Returns` + `ReturnLines` |
| 6 | `StockTransfers` had no line items | Added `StockTransferLines` |
| 7 | No tax modeling | Added `TaxRates` + line tax fields + `SalesOrders.TaxTotal` |
| 8 | No partial PO receiving | Added `PurchaseOrderLines.QuantityReceived` + PO `PartiallyReceived` status |
| 9 | Loyalty points balance with no history | Added `LoyaltyTransactions` ledger; `Customers.LoyaltyTierID` |
| 10 | Three cost/price sources, ambiguous truth | `ProductVariants.SellingPrice`/`CostPrice` authoritative; `Products.Base*` are defaults |
| 11 | No currency / decimal precision | `Tenants.CurrencyCode` (single per tenant); money `numeric(18,2)`, cost/price `numeric(18,4)` |
| 12 | Redundant `CustomerPurchases` junction | Replaced with nullable `SalesOrders.CustomerID` |
| 13 | Offline-sync PK collisions | UUID PKs on sales/offline tables |
| 14 | Variant attributes not constrained to product category | Application-layer rule (§4.5) |
| 15 | `ProductMedia` dual nullable FK | CHECK: exactly one of Product/Variant set |
| 16 | Roles permissions undecided (JSON) | Normalized `Permissions` + `RolePermissions` |
| 17 | Inconsistent audit columns | Standard `CreatedAt`/`UpdatedAt` + concurrency token convention |
| 18 | `InventoryAuditLog` lacked balance & typed movement | Added `BalanceAfter`; `TransactionType` enum; `ReferenceType`+`ReferenceID` |
| 19 | "Clustered" index terminology invalid in PostgreSQL | Removed; use B-tree |
| 20 | Naive timestamps | `timestamptz` (UTC) convention |
