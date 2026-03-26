# Product management - Schema Design


## Schema Design
## SCHEMA DESIGN DOCUMENT: Product Management System

### 1. Overview & Architectural Constraints

This schema design is for a relational database (SQL Server) supporting a **multi-tenant** Product Management, POS, and Inventory system using .NET 10 Web API and Angular 20. The system is a shared SaaS platform where multiple independent clients (tenants) each manage their own stores, products, and operations within a single hosted deployment. The design prioritizes strong transactional consistency (ACID properties) required for POS operations, high performance for product lookups (indexing SKUs/Barcodes), robust structure for complex variant management, and strict tenant data isolation.

**Key Design Principles:**
1.  **Multi-Tenancy:** Shared database with `TenantID` on all tenant-scoped tables. EF Core global query filters and middleware enforce strict tenant isolation. Each client registers as a Tenant, creates stores, and manages their data independently.
2.  **Normalization:** High normalization for master data (Products, Variants, Stores, Users).
3.  **Concurrency Control:** Use optimistic concurrency where appropriate (e.g., Inventory stock levels).
4.  **Offline Sync Preparation:** Transactions are finalized locally and synchronized, requiring complete, immutable records.
5.  **Auditability:** Critical tables (Sales, Inventory Adjustments) must track changes.

---

### 2. Core Entities and Relationships

#### 2.1. Multi-Tenancy & Organizational Structure

| Table Name | Purpose | Key Fields | Relationships/Notes |
| :--- | :--- | :--- | :--- |
| **Tenants** | Top-level entity representing a client/organization. Each tenant has isolated data. | TenantID (PK), Name, Slug (Unique), ContactEmail, ContactPhone, IsActive, CreatedAt | Root entity for multi-tenancy. All tenant-scoped data chains back here. |
| **Stores** | Defines physical locations/warehouses within a tenant. | StoreID (PK), **TenantID (FK)**, Name, Address, IsActive, IsWarehouse | Belongs to a Tenant. Parent entity for Inventory tracking. |
| **Users** | System login credentials and roles. | UserID (PK), **TenantID (FK)**, StoreID (FK, nullable for tenant-wide admin), Username, Email, HashedPassword, RoleID (FK), IsActive | Belongs to a Tenant. Optionally scoped to a Store. |
| **Roles** | Defines permissions (Admin, Manager, Cashier). | RoleID (PK), **TenantID (FK, nullable for system-wide roles)**, RoleName, PermissionsJson (or linked via RolePermissions table) | RBAC implementation. TenantID nullable allows shared system roles or tenant-specific custom roles. |

**Multi-Tenancy Strategy:**
- **Shared Database, Shared Schema** — All tenants share one database. Tenant isolation is enforced via `TenantID` foreign keys and EF Core global query filters.
- **Tenant Resolution** — On login, the user's `TenantID` is embedded in the JWT. All subsequent API requests resolve the current tenant from the JWT claim.
- **Data Isolation** — Every query is automatically filtered by `TenantID` using EF Core `HasQueryFilter()`. Every insert automatically sets `TenantID` from the current tenant context.
- **Registration Flow** — A new client registers on the platform, which creates a Tenant record, an admin User, and their first Store in a single ACID transaction.

#### 2.2. Product Catalog & Variants (The Master Data)

This section handles the complexity of product attributes, sizes, colors, and unique sellable units (SKUs).

| Table Name | Purpose | Key Fields | Relationships/Notes |
| :--- | :--- | :--- | :--- |
| **Products** | Base product definition (e.g., \"T-Shirt\"). | ProductID (PK), **TenantID (FK)**, Name, Description, BaseCost, BasePrice (if no price books), CategoryID (FK), BrandID (FK) | Belongs to a Tenant. Parent to ProductVariants. |
| **Categories** | Product classification structure. | CategoryID (PK), **TenantID (FK)**, Name, ParentCategoryID (Self-Ref FK) | Belongs to a Tenant. Supports hierarchical categorization. |
| **Attributes** | Defines dimension types (e.g., Size, Color, Style). | AttributeID (PK), **TenantID (FK)**, **CategoryID (FK)**, Name (e.g., \"Size\") | Belongs to a Tenant and a Category. Each category defines its own attribute types. |
| **AttributeValues** | Specific values for attributes (e.g., S, M, L for Size). | ValueID (PK), AttributeID (FK), ValueName (e.g., \"Medium\"), SortOrder | Inherits tenant scope from Attribute (and therefore from the Attribute's Category). |
| **ProductVariants** | The specific sellable SKU (e.g., T-Shirt, Blue, Medium). | VariantID (PK), ProductID (FK), SKU (Unique Index, Critical), Barcode (Unique Index, Optional), CostPrice, SuggestedRetailPrice, IsActive | Core linking table. **SKU is critical for POS/Inventory lookups.** |
| **VariantAttributeMap** | Links Variants to their specific attribute values. | VariantID (FK), ValueID (FK) | Composite PK (VariantID, ValueID). Enables the Variant Matrix. |
| **ProductMedia** | Images and associated metadata. | MediaID (PK), VariantID (FK, Nullable), ProductID (FK, Nullable), Url, IsPrimary, MediaType | Can link to Product or specific Variant. |

#### 2.3. Inventory Management

Inventory must track real-time stock levels per location and support complex movement auditing.

| Table Name | Purpose | Key Fields | Relationships/Notes |
| :--- | :--- | :--- | :--- |
| **InventoryStock** | **Real-time Stock Levels.** The most frequently updated table alongside Sales. | StockID (PK), VariantID (FK), StoreID (FK), QuantityOnHand, **RowVersion** (For optimistic concurrency) | Critical Index on (VariantID, StoreID) for fast lookups. |
| **InventoryAuditLog** | Immutable log of all stock movements (In, Out, Adjustment). | LogID (PK), VariantID (FK), StoreID (FK), TransactionType (PO Receipt, Sale, Return, Transfer), QuantityChange, ReferenceID (e.g., SaleID, POID), Timestamp, UserID (FK) | Essential for reconciliation and auditing. |
| **StockTransfers** | Record of stock moving between stores/warehouses. | TransferID (PK), SourceStoreID (FK), DestinationStoreID (FK), TransferDate, Status (Pending, Shipped, Received) | Linked to InventoryAuditLog entries for both source depletion and destination restock. |

#### 2.4. Sales and POS Operations

This handles the transaction lifecycle, emphasizing ACID compliance via explicit transactions.

| Table Name | Purpose | Key Fields | Relationships/Notes |
| :--- | :--- | :--- | :--- |
| **SalesOrders** | Header record for a transaction. | OrderID (PK), StoreID (FK), UserID (FK - Cashier), TransactionDateTime, TotalAmount, DiscountTotal, PaymentTypeID (FK), OrderStatus (Completed, Pending Sync, Returned) | Offline sales will initially be set to Pending Sync. |
| **SalesOrderLines** | Item details within the order. | LineID (PK), OrderID (FK), VariantID (FK), Quantity, UnitPrice, LineTotal, AppliedDiscount | |
| **Payments** | Details of how an order was paid. | PaymentID (PK), OrderID (FK), PaymentMethodID (FK), AmountPaid, TransactionReference (Gateway ID) | Supports multiple payments per order (cash + card). |
| **PaymentMethods** | Defines Cash, Card, Wallet, etc. | PaymentMethodID (PK), **TenantID (FK, nullable for system defaults)**, Name | TenantID nullable: system-wide defaults (Cash, Card) or tenant-specific custom methods. |
| **Discounts** | Records applied discounts (promo codes or manual). | DiscountID (PK), OrderID (FK, Nullable), DiscountRuleID (FK, Nullable), DiscountAmount, Reason (e.g., "BOGO", "Manager Override") | |
| **Promotions** | Definition of active sales/promo rules. | PromotionID (PK), **TenantID (FK)**, Name, Type, StartDate, EndDate, DiscountValue/Percentage, RuleConditions (JSON/Lookup) | Belongs to a Tenant. Linked to the Discount table upon application. |

#### 2.5. Customer Management (CRM)

| Table Name | Purpose | Key Fields | Relationships/Notes |
| :--- | :--- | :--- | :--- |
| **Customers** | Central customer profiles. | CustomerID (PK), **TenantID (FK)**, FirstName, LastName, Email, Phone, DateJoined, CurrentLoyaltyPoints | Belongs to a Tenant. |
| **CustomerPurchases** | Link to track history (optional denormalization or direct link via SalesOrders). | PurchaseID (PK), CustomerID (FK), OrderID (FK) | |
| **LoyaltyTiers** | Defines tiers (Bronze, Silver, Gold). | TierID (PK), **TenantID (FK)**, Name, RequiredPointsThreshold | Belongs to a Tenant. Each tenant configures their own loyalty tiers. |

#### 2.6. Purchasing and Suppliers

| Table Name | Purpose | Key Fields | Relationships/Notes |
| :--- | :--- | :--- | :--- |
| **Suppliers** | Vendor information. | SupplierID (PK), **TenantID (FK)**, Name, ContactInfo | Belongs to a Tenant. |
| **PurchaseOrders** | Tracks orders placed to suppliers. | POID (PK), SupplierID (FK), StoreID (FK, Destination), OrderDate, ExpectedDate, Status (Draft, Ordered, Received, Closed) | |
| **PurchaseOrderLines** | Items included in the PO. | POLineID (PK), POID (FK), VariantID (FK), QuantityOrdered, CostPerUnitReceived | Crucial link when inventory is received. |

---

### 3. Reporting & Analytics Schema Considerations

Reporting relies on materialized views or indexed summary tables, leveraging the transaction tables (`SalesOrders`, `SalesOrderLines`, `InventoryAuditLog`).

**Critical Reporting Aggregations (Implemented via Views/SP):**

1.  **Daily Sales Summary View:** Aggregates `SalesOrders` and `Payments` by Day/Store/PaymentMethod. (Directly addresses Real-Time Sales Tally requirement).
2.  **Inventory Valuation Table:** A scheduled process or trigger updates this table based on the latest `InventoryStock` levels multiplied by the current/average `CostPrice` pulled from the latest PO receipt or `ProductVariants` table. (Addresses Stock Value requirement).
3.  **Profitability View:** Joins `SalesOrderLines` (Selling Price) with the *last received* `CostPrice` from Purchase Orders to calculate Gross Margin %.

---

### 4. Data Consistency and Concurrency Strategy

Given the high volume potential and the need for absolute accuracy in inventory:

1.  **POS Transactions:** All insertions into `SalesOrders`, `SalesOrderLines`, and corresponding updates to `InventoryStock` *must* occur within a single, isolated database transaction (ACID guarantees via SQL Server).
2.  **Inventory Updates:**
    *   When a sale is finalized, the system must attempt to decrement stock in `InventoryStock`.
    *   **Concurrency Control:** The update query on `InventoryStock` should utilize the `RowVersion` column (or rely on EF Core optimistic concurrency implementation) to ensure two concurrent cashiers do not sell the last unit improperly. If concurrency fails, the transaction must be rolled back, and the cashier must be prompted to re-scan/reconfirm.
3.  **Offline Sync:** Transactions generated offline will have a temporary `OrderID` (or use a UUID) and `OrderStatus = Pending Sync`. Upon synchronization, a central service validates stock availability (if required, though requirements suggest local stock is sufficient), converts the local record into a finalized master `SalesOrder`, and updates central inventory via the same ACID process. Inventory reconciliation occurs centrally based on totals sold from all stores.

---

### 5. Indexing Strategy (Critical for Performance)

The following indexes are essential, especially for the POS interface and high-volume reporting:

| Table | Indexed Columns | Index Type | Rationale |
| :--- | :--- | :--- | :--- |
| **Tenants** | Slug (Unique) | Non-Clustered | Fast tenant resolution by subdomain/slug. |
| **Stores** | TenantID | Non-Clustered | Fast store listing per tenant. |
| **Products** | TenantID | Non-Clustered | Fast product listing per tenant. |
| **ProductVariants** | SKU (Unique), Barcode (Unique) | Clustered/Non-Clustered | **Crucial for fast POS product lookup.** |
| **InventoryStock** | (VariantID, StoreID) | Non-Clustered | Fast lookup of current stock for a specific item at a specific store. |
| **SalesOrders** | TransactionDateTime, StoreID | Non-Clustered | Daily/Hourly dashboard generation and operational monitoring. |
| **SalesOrderLines** | VariantID, OrderID | Non-Clustered | Essential for reporting product performance and tracing individual line items. |
| **Customers** | TenantID, Phone, Email | Non-Clustered | Quick customer lookup during checkout, scoped by tenant. |
| **Suppliers** | TenantID | Non-Clustered | Supplier listing per tenant. |
| **Attributes** | TenantID, CategoryID | Non-Clustered | Fast attribute lookups per category. |
| **InventoryAuditLog** | ReferenceID (OrderID/POID) | Non-Clustered | Tracing the impact of a specific sale or purchase on stock. |
| **Users** | TenantID, Email | Non-Clustered | Fast user lookup per tenant. |

---

### 6. Multi-Tenancy Implementation Strategy

#### 6.1. Tenant Scoping Summary

Tables with **direct TenantID** (filtered by global query filters):

| Table | TenantID | Notes |
| :--- | :--- | :--- |
| Tenants | PK (self) | Root entity |
| Stores | Direct FK | |
| Users | Direct FK | |
| Roles | Direct FK (nullable) | Nullable for shared system roles |
| Products | Direct FK | |
| Categories | Direct FK | |
| Attributes | Direct FK | |
| Customers | Direct FK | |
| Suppliers | Direct FK | |
| Promotions | Direct FK | |
| PaymentMethods | Direct FK (nullable) | Nullable for system defaults |
| LoyaltyTiers | Direct FK | |

Tables with **inherited tenant scope** (tenant derived through parent relationships):

| Table | Inherits From | Notes |
| :--- | :--- | :--- |
| AttributeValues | Attributes | |
| ProductVariants | Products | |
| VariantAttributeMap | ProductVariants | |
| ProductMedia | Products / ProductVariants | |
| InventoryStock | Stores | |
| InventoryAuditLog | Stores | |
| StockTransfers | Stores (Source/Dest) | |
| SalesOrders | Stores | |
| SalesOrderLines | SalesOrders | |
| Payments | SalesOrders | |
| Discounts | SalesOrders | |
| CustomerPurchases | Customers | |
| PurchaseOrders | Stores | |
| PurchaseOrderLines | PurchaseOrders | |

#### 6.2. Backend Implementation

1. **Tenant Context Middleware:** Resolves `TenantID` from the authenticated user's JWT on every request and sets it in a scoped `ITenantContext` service.
2. **EF Core Global Query Filters:** Applied to all entities with a direct `TenantID` column via `HasQueryFilter(e => e.TenantID == currentTenantId)`. This ensures no cross-tenant data leakage on reads.
3. **Automatic TenantID on Insert:** A `SaveChanges` interceptor automatically sets `TenantID` on all new entities that implement `ITenantScoped`, preventing accidental cross-tenant writes.
4. **Registration Endpoint:** Public (unauthenticated) endpoint that creates a Tenant, admin User, and first Store in a single ACID transaction.

#### 6.3. Security Considerations

- Global query filters are the primary defense against cross-tenant data leakage.
- All API endpoints (except registration/login) require authentication and the tenant context must be resolved before any data access.
- Admin-level operations (e.g., tenant management) are restricted to a separate system admin role, not tenant admins.
