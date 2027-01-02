---
tags: [database, schema, postgresql]
---

# Database Schema

Original spec: `docs/archive/product_management_schema.md` (archived 2026-12-21; the canonical schema is the EF Core model in `PMS.Infrastructure` and its migrations). This note restates it by domain and flags where actual EF Core code (migrations `InitialCatalog`, `AddIdentity`, `AddInventory`) has landed vs. where it's still spec-only. See [[Multi-Tenancy]] for the isolation rules that apply to every table here, and [[Backend Architecture]] for a note on the PK type deviation (code uses Guid everywhere, not just on sync tables).

## Conventions (apply to every table)
- Every tenant-scoped table has a **direct `TenantID`**; FKs between tenant-scoped tables are **composite** (include `TenantID`)
- Money: `numeric(18,2)`; cost/price needing sub-cent precision: `numeric(18,4)`
- All timestamps: `timestamptz` (UTC)
- Single currency per tenant (`Tenants.CurrencyCode`)
- Mutable entities: `CreatedAt`/`UpdatedAt` + concurrency token where contention-prone
- Master data uses `IsActive` for soft deactivation, not hard deletes
- Actual code: **all PKs are `Guid`**, not the bigint-identity/UUID split the doc originally specified. New ids are **UUIDv7** (`Guid.CreateVersion7()` in `AuditableEntity`; `uuidv7()` in `shared/utils/uuid.ts` for POS order ids) — time-ordered, so inserts append to the PK B-tree instead of splitting random pages. Rows created before this keep their v4 ids
- **Text is user data in any language** (UTF-8). Never store translated labels or display text — store **codes** for statuses/types/reasons and let the UI translate them. See [[Localization]]

## 1. Multi-tenancy & org — ✅ built
- **Tenants** — TenantID PK, Name (the business's name; editable in Settings → General since 2026-12-20, the slug never changes), Slug (unique), CurrencyCode, ContactEmail, ContactPhone (editable in Settings → General), IsActive, **TimeZone** (`varchar(64)`, IANA, the main zone; 2026-12-20)
- **Stores** — StoreID PK, TenantID FK, Name, Address, IsActive, IsWarehouse, **LastReceiptNumber** (per-store receipt counter), **TimeZone** (`varchar(64)`, IANA, the branch's calendar day; 2026-12-20)
- **Users** — UserID PK, TenantID FK, StoreID FK (nullable = tenant-wide admin), Username, Email, PasswordHash, RoleID FK, IsActive, PreferredLanguage (`varchar(5)`, default `'en'`; UI language is **per user**, not per tenant — migration `AddUserPreferredLanguage`), **MustChangePassword** (bool, default false — set for a new user and on a reset), **LastLoginAt** (UTC, null = never), **SessionVersion** (int, default 0 — goes up when the password changes; each token carries it in the `sv` claim and an older one gets 401 `AUTH.SESSION_CHANGED`) — migration `AddUserAccountFields` (2026-12-18) — `(TenantID, StoreID)` composite FK. Email is unique **across every tenant** in the database (`IX_Users_Email`, migration `UniqueUserEmail`, 2026-12-21; the migration stops with a count if two accounts already share an email) and checked first in code (`Common/Identity/UserEmails`, also against `PlatformAdmins.Email`), because sign-in finds the account by email
- **Roles** ✅ — Id PK, TenantID FK, Name, **Code** (`varchar(50)`, stable code `Admin`/`Manager`/`Cashier`, unique `(TenantID, Code)`), **IsSystem**. One set of three fixed roles per tenant (migration `AddRolePermissions` backfilled Code = Name for existing rows)
- **RolePermissions** ✅ — TenantID, RoleId, PermissionKey (`varchar(64)`, a key from `PMS.SharedKernel/Security/Permissions`); PK `(TenantID, RoleId, PermissionKey)`, composite FK `(TenantID, RoleId)` → Roles, cascade delete. Tenant-scoped (query filter). Keys are code constants, not a table — the `AddRolePermissions` migration granted the default keys to every existing tenant's system roles
- **Permissions** — PermissionID PK, Key (unique), Description — system-wide, not tenant-scoped
- **RolePermissions** — composite PK (RoleID, PermissionID) — **table/model described in docs; verify presence in code, RBAC enforcement is not wired into controllers yet (`[Authorize]` only, no permission checks)**

## 2. Product catalog & variants — ✅ built (core), 🟡 partial (variant matrix)
- **Products** — ProductID PK, TenantID FK, Name, Description, BaseCost, BasePrice, CategoryID FK, Status, IsActive. `Base*` are **defaults**; the variant's own value is authoritative when set.
- **Categories** — CategoryID PK, TenantID FK, ParentCategoryID (self-ref, hierarchical)
- **Attributes** (code: `ProductAttribute`) — AttributeID PK, TenantID FK, **CategoryID FK**, Name — each category defines its own attribute types (e.g. Shoes: Size/Color/Brand; Electronics: Type/Voltage)
- **AttributeValues** (code: `ProductAttributeValue`) — ValueID PK, TenantID FK, AttributeID FK, ValueName, SortOrder
- **ProductVariants** — VariantID PK, TenantID FK, ProductID FK, SKU, Barcode (optional), CostPrice (authoritative), SellingPrice (authoritative), IsActive — **SKU/Barcode unique per tenant**; `PriceChangedAt` (timestamptz, null) + `PreviousSellingPrice` (numeric 18,4, null), stamped on save when SellingPrice changes (2026-12-21, migration `VariantPriceChange`, index `(TenantID, PriceChangedAt)`) — the Products screen's "price changed since" filter for reprinting shelf labels
- **VariantAttributeMap** — composite PK (VariantID, ValueID) + TenantID — a variant's attribute values must belong to attributes of its product's category (app-layer rule, FluentValidation, not a DB constraint)
- **ProductMedia** — MediaID PK, TenantID FK, VariantID FK nullable, ProductID FK nullable, Url, IsPrimary, MediaType — CHECK: exactly one of Product/Variant set. Entity exists but **no upload endpoint/UI yet**.

**Pricing/cost source of truth:** `ProductVariants.SellingPrice`/`CostPrice` are authoritative for POS and valuation. `CostPrice` is a **weighted average** (2026-12-18): each receipt, restocked return and void blends its units into it against the stock on hand in all stores; the primary variant's value is copied to `Products.BaseCost`. `GoodsReceiptLines.UnitCost` / `SalesOrderLines.UnitCost` keep the cost of each delivery and each sale, never rewritten. No schema change.

**Gap vs. spec:** only a single primary variant per product is supported in the UI today — no size×color variant matrix, no per-variant SKU/pricing editing yet. Barcode field missing from the add/edit product modal. See [[Implementation Status]].

## 3. Inventory — ✅ built
- **InventoryStock** — StockID PK, TenantID FK, VariantID FK, StoreID FK, QuantityOnHand, Reserved, ReorderPoint, **concurrency token** (`xmin`) — unique `(TenantID, VariantID, StoreID)`. `Reserved` is always 0 today (will be set by future sales logic).
- **InventoryAuditLog** — LogID PK, TenantID FK, VariantID FK, StoreID FK, TransactionType enum, QuantityChange, BalanceAfter, ReferenceType, ReferenceID, Timestamp, UserID FK — immutable. `InventoryTransactionType` enum: Adjustment/Receipt/Sale/Return/TransferOut/TransferIn/**Void** (6, appended). Produced so far: Adjustment, Transfer, **Sale** (checkout), **Void** (stock put back when a sale is voided) and **Return** (restocked return lines, `ReferenceType = SalesReturn`). Receipt waits on Purchasing.
- **StockTransfers** — TransferID PK, TenantID FK, SourceStoreID FK, DestinationStoreID FK, TransferDate, Status
- **StockTransferLines** — TransferLineID PK, TenantID FK, TransferID FK, VariantID FK, QuantityRequested, QuantityReceived

## 4. Sales & POS — ✅ tables built and written by checkout (`AddSalesAndPos`, `AddDefaultTaxRate`)
- **SalesOrders** ✅ — Id (Guid), TenantID, StoreId (composite FK), CashierUserId (composite FK → Users), CustomerId (nullable, composite FK → Customers, Restrict), **ReceiptNumber `bigint` (sequential per store, unique `(TenantID, StoreId, ReceiptNumber)`)**, TransactionDateTime (device time for offline sales), **SyncedAt (nullable — set only for offline sales)**, SubTotal, DiscountTotal, TaxTotal, TotalAmount (`numeric(18,2)`), Status (`OrderStatus`: Completed/PendingSync/Returned/PartiallyReturned/Voided), **VoidedAt, VoidedByUserId (composite FK → Users, nullable), VoidReason `varchar(200)`**, **`xmin` concurrency token** (two tills voiding the same sale → one 409, stock never restored twice), **NeedsReview `bool`, ReviewReasons `text[]` (default `{}`), ReviewedAt, ReviewedByUserId (composite FK → Users, Restrict)** — an offline sale its cashier wasn't allowed to make (RBAC phase 4) — **PaidTotal, BalanceDue `numeric(18,2)`** (partial payments; CHECK `PaidTotal >= 0 AND BalanceDue >= 0 AND BalanceDue <= TotalAmount`, filtered index `(TenantID, TransactionDateTime DESC) WHERE BalanceDue > 0`) — **no payment method on the header**, see Payments. Indexes (TenantID, TransactionDateTime/StoreId/CustomerId/VoidedByUserId)
- **SalesOrderLines** ✅ — Id, TenantID, OrderId (cascade), VariantId (restrict), **snapshots** ProductName/Sku/TaxRatePercent, Quantity, UnitPrice `(18,4)`, LineDiscount, TaxRateId (nullable composite FK), TaxAmount, LineTotal, **UnitCost `(18,4)`** (cost price at the time of sale — snapshot for margins) and **IsCostEstimated** (true for lines back-filled by migration `SalesLineUnitCost`, 2026-11-21, from the then cost price)
- **Payments** ✅ — Id, TenantID, OrderId (cascade), **Method** (`PaymentMethod` enum: Cash/Card/Wallet), Amount, TenderedAmount (cash), Reference, PaidAt, **ReceivedByUserId** (composite FK → Users, Restrict; who took the money — the sale's cashier at the till, the collector for the rest of a sale paid in part; migration `AddPaymentReceivedBy` 2026-12-19 back-filled old rows with the sale's cashier; index `(TenantID, ReceivedByUserId, PaidAt)` for the cashier report) — **multiple payments per order** (split tender); the sole place payment method is recorded
- ~~PaymentMethods~~ — **not built by decision (2026-10-03)**: payment method is a fixed code enum, not a table
- **TaxRates** ✅ — Id, TenantID, Name (data, unique per tenant), RatePercent `(7,4)`, IsActive, **IsDefault** (filtered unique index: one default per tenant — the rate checkout applies). Managed via `/api/tax-rate/default`
- **SalesOrderDiscounts** ✅ (`AddPricingAndPromotions`, 2026-12-16) — Id, TenantID, OrderId (cascade), LineId (nullable, cascade — null = the sale discount), Source (`Promotion`/`ManualLine`/`ManualOrder`), PromotionId (nullable, restrict), Name (promotion name snapshot), Kind (`Percent`/`Amount`, manual only), Value `(18,4)`, Amount `(18,2)` CHECK ≥ 0, Reason `varchar(200)`. Indexes on OrderId, LineId, PromotionId. `SalesOrders.DiscountTotal` / `SalesOrderLines.LineDiscount` are their roll-ups (each line's includes its share of the sale discount). `SubTotal` is the sum **before** discounts; `TotalAmount = SubTotal − DiscountTotal + TaxTotal`
- **Promotions** ✅ — Id, TenantID, Name `varchar(200)`, Type (`Percentage`/`Fixed`/`BuyXGetY`), Value `(18,4)` CHECK ≥ 0, BuyQuantity, GetQuantity, Scope (`AllItems`/`Categories`/`Products`), StartsAt, EndsAt (nullable, exclusive; CHECK > StartsAt), IsActive; `(TenantID, Id)` alternate key; indexes `(TenantID, IsActive, EndsAt)`, `(TenantID, StartsAt)`
- **PromotionTargets** ✅ — Id, TenantID, PromotionId (cascade), CategoryId or ProductId (CHECK exactly one; cascade) — see [[Pricing, Discounts & Promotions]]

Written by `CheckoutCommand` in one transaction together with `InventoryStock` and `InventoryAuditLog` (`Sale` rows). `VoidSaleCommand` reverses it in one transaction (status Voided + restock + `Void` audit rows); the order row is kept. See [[POS & Checkout]]. `SaleTransactionDto` is still an empty scaffold (superseded by `SalesOrderDto`).

## 5. Returns & refunds — ✅ built (migration `AddSalesReturns`, 2026-10-31)
- **Returns** (`SalesReturn`) ✅ — Id (Guid, may come from the client), TenantID, OriginalOrderId (composite FK → SalesOrders, Restrict), StoreId (composite FK — where the items came back; may differ from the sale's store), UserId (composite FK → Users), **ReturnNumber `bigint` (sequential per store, unique `(TenantID, StoreId, ReturnNumber)`)**, ReturnDateTime, Reason (`ReturnReason` int), Note `varchar(500)` nullable, RefundMethod (`PaymentMethod` int — **no PaymentMethods table**, by decision), RefundTotal `numeric(18,2)` (CHECK ≥ 0). **No Status column** — returns are final (no approval step). Indexes `(TenantID, OriginalOrderId)`, `(TenantID, ReturnDateTime DESC)`, `(TenantID, UserId)`
- **ReturnLines** (`SalesReturnLine`) ✅ — Id, TenantID, ReturnId (composite FK, Cascade), OriginalLineId (composite FK → SalesOrderLines, Restrict — adds a `(TenantID, Id)` unique key on SalesOrderLines), VariantId (composite FK), ProductName / Sku (snapshots), Quantity (CHECK > 0), RefundAmount `numeric(18,2)` (CHECK ≥ 0, tax included), Condition (`ReturnCondition` int), Restock (bool). Indexes `(TenantID, ReturnId)`, `(TenantID, OriginalLineId)`, `(TenantID, VariantId)`
- **SalesOrders.RefundedTotal** `numeric(18,2)` — money refunded so far; changed by every return, so the order's `xmin` serializes returns against one sale. **Stores.LastReturnNumber** `bigint` — return counter (same atomic `UPDATE … RETURNING` as receipts)

Written by `CreateReturnCommand` in one transaction with `InventoryStock` and `InventoryAuditLog` (`Return` rows, `ReferenceType = SalesReturn`) for restocked lines. See [[Returns & Refunds]].

## 5b. Expenses — ✅ built (migration `AddExpenses`, 2026-11-21)
- **Expenses** ✅ — Id, TenantID, Date (`date`), Amount `numeric(18,2)` (CHECK > 0), Category `varchar(100)` (user text), StoreId (nullable composite FK; null = business-wide), Note `varchar(500)`, RecurringExpenseId (nullable composite FK, Restrict). Indexes `(TenantID, Date DESC)`, `(TenantID, StoreId)`, unique filtered `(TenantID, RecurringExpenseId, Date)` — one expense per due date
- **RecurringExpenses** ✅ — Id, TenantID, Category, Amount (CHECK > 0), StoreId?, Note, Frequency (`ExpenseFrequency` int: Weekly/Monthly/Quarterly/Yearly), StartDate, EndDate? (CHECK ≥ StartDate), IsActive, LastGeneratedOn? — see [[Expenses]]

## 6. CRM — ✅ built (migration `AddCustomersAndLoyalty`, 2026-12-16)
- **Customers** ✅ — Id, TenantID, Name (200; one field, any language), Phone (40), PhoneDigits (normalized digits, unique per tenant when set), Email (256; unique per tenant on `lower(Email)`), Notes (1000), IsActive, **LoyaltyPoints** / **LifetimePoints** (cached balances, updated atomically with each ledger row). Trigram GIN indexes on name, email, phone digits for search.
- **LoyaltyTransactions** ✅ — Id, TenantID, CustomerId, Type (Earn / ReturnReversal / VoidReversal / Adjustment), Points (signed, CHECK ≠ 0), SalesOrderId?, SalesReturnId?, UserId, Note (200), CreatedAt — **source of truth** for points. Composite Restrict FKs.
- **PasswordResetTokens** ✅ (`AddPasswordResetTokens`, 2026-12-19) — Id, TenantID, UserId (composite FK → Users, cascade), TokenHash `varchar(64)` (SHA-256 hex, **unique**: a link is found by its hash before sign-in), ExpiresAt, UsedAt, RevokedAt, CreatedAt, `xmin` concurrency token. Index `(TenantID, UserId, CreatedAt)` for the 3-an-hour limit. The token itself is never stored.
- **ReceiptSettings** ✅ (`ReceiptSettings`, 2026-12-21) — one row per tenant (unique TenantID, FK → Tenants cascade), created on first save: HeaderNote `varchar(200)` null, FooterMessage `varchar(300)` null (default "Thank you for your purchase!" until saved; blank saves null = none), ShowStoreAddress / ShowBusinessPhone / ShowPoints `boolean`. Settings → Receipts.
- **PosSettings** ✅ (`AddSaleReviewAndPosSettings`, 2026-12-19) — one row per tenant (unique TenantID), created on first save: MaxManualDiscountPercent `numeric(7,4)` default 10, CHECK > 0 and < 100. The cashier's manual discount limit. **CardEnabled**, **WalletEnabled** `boolean` (`PaymentMethodSwitches`, 2026-12-21; existing rows `true`): Settings → Payment methods; cash is always on.
- **LoyaltySettings** ✅ — one row per tenant: IsEnabled, AmountPerPoint, Silver/Gold/PlatinumThreshold (CHECK ascending). Replaces the planned `LoyaltyTiers` table: the four tiers are fixed codes and the tier is computed from lifetime points, not stored.
- No `CustomerPurchases` junction — a sale links to at most one customer via nullable `SalesOrders.CustomerID`; purchase history is a query over `SalesOrders` by `CustomerID`.

## 7. Purchasing — ✅ built (migration `AddPurchasing`, 2026-11-07)
- **Suppliers** ✅ — Id, TenantID (FK → Tenants, cascade), Name (200), ContactName (150), Email, Phone, Address, Notes (1000), IsActive. Unique **`(TenantID, lower(Name))`** — raw-SQL expression index `IX_Suppliers_TenantID_LowerName` in the migration (not in the model snapshot, like the trigram indexes); plus `(TenantID, Name)` for the name-sorted list
- **PurchaseOrders** ✅ — Id, TenantID, PoNumber `bigint` (sequential **per tenant**, unique `(TenantID, PoNumber)`), SupplierId / StoreId (delivery) / CreatedByUserId (composite FKs, Restrict), Status (`PurchaseOrderStatus` int: Draft/Ordered/PartiallyReceived/Received/Closed/Cancelled), OrderedAt, ExpectedDate (`date`), Notes, OrderedTotal / ReceivedTotal `numeric(18,2)` (CHECK ≥ 0), ClosedAt, CloseReason, **xmin** concurrency token. Indexes `(TenantID, CreatedAt DESC)`, `(TenantID, Status, CreatedAt DESC)`, `(TenantID, SupplierId)`, `(TenantID, StoreId)`, `(TenantID, CreatedByUserId)`
- **PurchaseOrderLines** ✅ — Id, TenantID, PurchaseOrderId (composite FK, Cascade), VariantId (composite FK, Restrict), ProductName / Sku (snapshots), QuantityOrdered (CHECK > 0), QuantityReceived (CHECK 0 ≤ received ≤ ordered), UnitCost `numeric(18,4)` (ordered cost, CHECK ≥ 0). Unique `(TenantID, PurchaseOrderId, VariantId)` — one line per item per order
- **GoodsReceipts** ✅ — one receiving session: Id (may come from the client — idempotent retries), TenantID, PurchaseOrderId / StoreId / UserId (composite FKs, Restrict), ReceivedAt, Note (500), Total `numeric(18,2)`
- **GoodsReceiptLines** ✅ — Id, TenantID, GoodsReceiptId (Cascade), PurchaseOrderLineId (Restrict), VariantId, Quantity (CHECK > 0), UnitCost `numeric(18,4)` — **the historical cost record**, LineTotal. Replaces the spec's single `CostPerUnitReceived` on the PO line, which couldn't hold two partial receipts at different costs
- **PurchaseOrderPayments** ✅ (migration `AddPurchaseOrderPayments`) — Id (may come from the client — idempotent), TenantID, PurchaseOrderId / UserId / RemovedByUserId (composite FKs, Restrict), Amount `numeric(18,2)` (CHECK > 0), PaidOn (`date`), Note (500), RemovedAt. Never deleted: a mistaken payment is *removed* (RemovedAt set) and leaves the paid total. Index `(TenantID, PurchaseOrderId)`
- **PurchaseOrders.SupplierInvoiceNumber** `varchar(50)` null (2026-12-17, migration `AddSupplierInvoiceNumber`): the number on the supplier's invoice when the order was recorded from it. Filtered unique index `(TenantID, SupplierId, SupplierInvoiceNumber) WHERE SupplierInvoiceNumber IS NOT NULL`, so it is unique per supplier.
- **PurchaseOrders.PaidTotal** `numeric(18,2)` (CHECK ≥ 0) — money paid so far, changed by each payment/removal under the order's xmin. "Amount to pay" (order total while receiving, received value once Received/Closed), remaining and payment status are derived, not stored
- **Tenants.LastPurchaseOrderNumber** `bigint` — PO counter (atomic `UPDATE … RETURNING`, see `ReceiptNumberAllocator.NextPurchaseOrderAsync`)
- **SupplierItemCodes** (2026-12-18, migration `AddSupplierItemCodes`): `Id` uuid, `TenantID`, `SupplierId`, `VariantId`, `Code` `varchar(50)`, `CreatedAt`, `UpdatedAt`. The code a supplier prints for an item, learned from invoice imports. Composite FKs `(TenantID, SupplierId)` → Suppliers and `(TenantID, VariantId)` → ProductVariants, both cascade (a lookup aid, not a record). Unique `(TenantID, SupplierId, lower(Code))` (raw SQL); indexes `(TenantID, SupplierId)`, `(TenantID, VariantId)`.
- **Tenants.LastInternalBarcodeNumber** `bigint` default 0 — internal EAN-13 counter (`200` + 9-digit sequence + check digit), atomic `UPDATE … RETURNING` in `ReceiptNumberAllocator.NextInternalBarcodeAsync` (migration `AddInternalBarcodeCounter`, 2026-12-18)
- A receipt raises `InventoryStock` at the order's store, writes one `InventoryAuditLog` row per item (`TransactionType = Receipt`, `ReferenceType = GoodsReceipt`) and sets `ProductVariants.CostPrice` to the received cost — all in one transaction

## 8. Platform admin — ✅ built (migrations `AddPlatformAdmins`, PR A1, and `AdminTenantManagement`, PR A2, 2027-01-02)
Not tenant-scoped (no `TenantID` filter): the people who run PMS, apart from every shop. Written only by `PMS.Admin.Api`.
- **PlatformAdmins** — `Id` uuid, `Email` `varchar(256)` unique (normalized like `Users.Email`; an email can't be both an admin's and a shop user's), `Name` `varchar(150)`, `PasswordHash`, `TotpSecret` / `PendingTotpSecret` `varchar(512)` (encrypted with ASP.NET Data Protection, null until two-step sign-in is set up), `LastTotpStep` bigint (the last code's time step: a code is never taken twice), `IsActive`, `SessionVersion` int, `FailedSignIns` int, `LockedUntil`, `LastLoginAt`, `CreatedAt`, `UpdatedAt`, xmin concurrency token.
- **PlatformAuditLog** — append-only: `Id` uuid, `AdminId` (nullable, no FK: the log outlives an admin), `Action` `varchar(64)` (`PlatformAuditActions`), `TenantId` / `TargetId` (nullable, no FK), `Details` `varchar(4000)`, `IpAddress` `varchar(45)`, `CreatedAt`. Indexes `(CreatedAt desc)`, `(TenantId, CreatedAt desc)`.
- **PlatformTenantNotes** (migration `AdminTenantManagement`, PR A2) — admins' notes on a shop: `Id` uuid, `TenantId` FK → Tenants, `AdminId` FK → PlatformAdmins (both Restrict), `Text` `varchar(1000)` (`FieldLengths.AdminNote`), `CreatedAt`, `UpdatedAt`. Index `(TenantId, CreatedAt desc)`. Not tenant-scoped: the shop never reads it.
- **Tenants.SuspendedAt** (nullable) and **Tenants.SuspendReasonCode** `varchar(32)` (`TenantSuspendReasons`: `nonPayment`, `ownerRequest`, `abuse`, `other`) — same migration; `Tenants.IsActive = false` means PMS suspended the shop. A shop's timeline is its `PlatformAuditLog` rows.
- **Subscriptions** (migration `AddPlansAndSubscriptions`, PR A3, web edition): **Plans** (platform-wide: `Code` unique `standard` / `internal`, `NameAr`, `NameEn`, `PriceMonthly` / `PriceYearly` nullable `numeric(18,2)`, `CurrencyCode` EGP, `IsPublic`, `IsActive`, `SortOrder`, xmin), **TenantSubscriptions** (tenant-scoped, unique `TenantID` → Tenants cascade, `PlanId` → Plans restrict, `Status` trial/active, `BillingCycle` monthly/yearly/none, `TrialEndsAt`, `CurrentPeriodEnd` null = no end, xmin), **PlatformSettings** (one row `00000000-0000-7000-8000-000000000001`: `TrialDays` 14, `GraceDays` 7, InstaPay account, Vodafone Cash number, account name, support phone / WhatsApp / email). The migration seeds both plans without prices, the settings row, and an `internal`, active, no-end subscription for every existing tenant. Where a shop stands is computed per request (`SubscriptionState.Effective`), never stored.
- **Database logins** (`scripts/db/roles.sql`): `pms_app` (shops) has no access to the admin's tables but `SELECT ("Email")` on `PlatformAdmins`; `pms_admin` reads every table, writes only its own (the log by INSERT only) and, of the shops' tables, only `Tenants(IsActive, SuspendedAt, SuspendReasonCode, UpdatedAt)`, `Users(IsActive, UpdatedAt)` and new `PasswordResetTokens` rows plus their `RevokedAt`.

## Indexing strategy (critical for POS performance)
| Table | Index | Why |
|---|---|---|
| Tenants | Slug (unique) | fast tenant resolution |
| ProductVariants | (TenantID, SKU) unique, (TenantID, Barcode) unique | POS scan lookup, per tenant |
| ProductVariants | GIN `(TenantID, lower(Sku) gin_trgm_ops)`, GIN `(TenantID, Barcode gin_trgm_ops)` | substring search (POS search, product list) |
| Products | (TenantID, Name); GIN `(TenantID, lower(Name) gin_trgm_ops)` | name-sorted lists; substring search |
| InventoryStock | (TenantID, VariantID, StoreID) unique | one row per variant/store |
| SalesOrders | (TenantID, TransactionDateTime DESC), (TenantID, StoreID, TransactionDateTime DESC), (TenantID, CustomerID) | sales history newest-first, all stores / one store (the latter also serves the Store FK) |
| SalesOrderLines | (TenantID, OrderID), (TenantID, VariantID) | order retrieval, product performance |
| Customers | unique (TenantID, PhoneDigits), unique (TenantID, lower(Email)), (TenantID, Name), trigram GIN on lower(Name) / lower(Email) / PhoneDigits | POS picker and list search |
| LoyaltyTransactions | (TenantID, CustomerId, CreatedAt DESC), (TenantID, SalesOrderId), (TenantID, SalesReturnId) | ledger page; reversals on void / return |
| Attributes | (TenantID, CategoryID) | attribute UI per category |
| Users | unique (Email), across tenants | login lookup; one account per email |
| InventoryAuditLog | (TenantID, ReferenceType, ReferenceID) | trace a document's stock impact |
| Returns | (TenantID, OriginalOrderID) | locate returns against an order |
| PurchaseOrders | (TenantID, PoNumber) unique, (TenantID, Status, CreatedAt DESC) | PO lookup by number; list by status, newest first |
| Suppliers | (TenantID, lower(Name)) unique | case-insensitive supplier names |

PostgreSQL uses B-tree indexes by default — there's no SQL-Server-style "clustered index" concept here.

**Trigram search indexes** (extensions `pg_trgm` + `btree_gin`, both declared in `ApplicationDbContext`): EF can't model expression indexes, so the three GIN indexes are raw SQL in the `SearchAndOrderingIndexes` migration — they don't appear in the model snapshot. Queries must use `lower(col) LIKE '%term%'` (what `x.ToLower().Contains(term)` translates to) to hit them. ⚠️ An `OR` spanning Products and ProductVariants (name OR sku) can use **none** of them — search goes through `VariantSearch.MatchingSearch` (`Application/Common`), which emits `Id IN (name-branch UNION sku/barcode-branch)`. Measured at 50k variants/tenant: 70 ms (parallel seq scans) → 7.8 ms (all three trigram indexes). No standalone `TenantID` indexes on tables whose other indexes / `(TenantID, Id)` alternate key already lead with it.

## Data consistency rules
- **POS transaction** = SalesOrders + SalesOrderLines + Payments + InventoryStock update, one ACID transaction (once built)
- **Inventory update** = optimistic concurrency via `xmin`; conflict → rollback + prompt cashier to re-scan. Stock is never negative **except** after offline sales (`RemoveAllowingShortfall`) — a negative balance is a discrepancy to count
- **Offline sync** = UUID PKs generated client-side, `OrderStatus = PendingSync`, no ID remapping needed on sync
- **Returns** = Returns + ReturnLines + refund + restock + sale status, one transaction (built; loyalty points reversed in the same transaction)
- **Reporting** = Daily Sales Summary view, Inventory Valuation table, Profitability view — via SQL views/stored procs, not yet built

## Migration history (actual)
1. `InitialCatalog` — Products, Categories, Attributes, AttributeValues, ProductVariants, VariantAttributeMap, ProductMedia
2. `AddIdentity` — Tenant, Store, User, Role
3. `AddInventory` — InventoryStock, InventoryAuditLog
4. `AddStockTransfers` — StockTransfers, StockTransferLines
5. `CompositeTenantForeignKeys` — 17 composite `(TenantID, Id)` FKs
6. `AddUserPreferredLanguage` — `Users.PreferredLanguage varchar(5) NOT NULL DEFAULT 'en'` (per-user UI language)
7. `AddSalesAndPos` — SalesOrders, SalesOrderLines, Payments, TaxRates (+ `(TenantID, Id)` unique key on Users for the cashier FK)
8. `AddDefaultTaxRate` — `TaxRates.IsDefault` + filtered unique index `(TenantID) WHERE IsDefault`
9. `AddSaleVoid` — `SalesOrders.VoidedAt/VoidedByUserId/VoidReason` + composite FK to Users; `xmin` concurrency token on SalesOrders (system column — the migration adds no DDL for it)
10. `SearchAndOrderingIndexes` — extensions `pg_trgm`, `btree_gin`; trigram GIN indexes on Products `lower(Name)`, ProductVariants `lower(Sku)` and `Barcode` (raw SQL); `Products(TenantID, Name)` replaces `Products(TenantID)`; SalesOrders `(TenantID, StoreId, TransactionDateTime DESC)` replaces `(TenantID, StoreId)`, `(TenantID, TransactionDateTime)` becomes DESC
11. `ReceiptNumbersAndOfflineSync` — `Stores.LastReceiptNumber bigint` (receipt counter), `SalesOrders.ReceiptNumber` (backfilled per store in date order) + unique index `(TenantID, StoreId, ReceiptNumber)`, `SalesOrders.SyncedAt`
12. `AddSalesReturns` — Returns, ReturnLines (composite tenant FKs, CHECK constraints), `SalesOrders.RefundedTotal`, `Stores.LastReturnNumber`, `(TenantID, Id)` unique key on SalesOrderLines

… later: `AddPricingAndPromotions` (2026-12-16) — Promotions, PromotionTargets, SalesOrderDiscounts (composite tenant FKs, CHECK constraints).
… later: `AddPointsRedemption` (2026-12-16) — `Payments.Points` / `PointValue (18,4)` (both null or both set, points > 0; the `Points` payment method = 3), `Returns.PointsRefunded` / `PointsRefundValue (18,2)` (CHECK ≤ RefundTotal), `LoyaltySettings.RedemptionEnabled` / `PointValue` (default 0.10) / `MinRedeemPoints` (default 100). New ledger types `Redeem` (4) and `RedeemReversal` (5).
… later: `AddRolePermissions` (2026-12-18) — `Roles.Code` (`varchar(50)`, backfilled from Name) + `IsSystem`, unique `(TenantID, Code)`; the `RolePermissions` table; default grants for every existing tenant's Admin / Manager / Cashier role.
… later: `AddUserAccountFields` (2026-12-18) — `Users.MustChangePassword`, `LastLoginAt`, `SessionVersion`.
… later: `AddPartialPayments` (2026-12-19) — `SalesOrders.PaidTotal` (backfilled from Payments) / `BalanceDue` (0 for existing sales) + CHECK + filtered index; `Returns.CreditedToBalance` (CHECK `PointsRefundValue + CreditedToBalance <= RefundTotal`); grants `sales.collect` to every existing Admin / Manager / Cashier role.
… later: `BranchTimeZones` (2026-12-20) — `Tenants.TimeZone` and `Stores.TimeZone` (`varchar(64)`, NOT NULL, existing rows and the column default `Africa/Cairo` = `TimeZones.Default`).
… later: `UniqueStoreAndCategoryNames` (2026-12-23, regression B09) — unique expression indexes `IX_Stores_TenantID_LowerName` and `IX_Categories_TenantID_LowerName` on `(TenantID, lower(Name))`; a branch or category that already shared a name with an older one gets " (2)", " (3)"… first.
… later: `GrantSystemManage` (2026-12-22, PR #75) — no schema change; grants the new `system.manage` permission (desktop backups, license, recovery key, log export) to every existing tenant's Admin role (`ON CONFLICT DO NOTHING`). The desktop edition adds no tables: its state is in files under `%ProgramData%\PMS` (see [[Desktop Offline]]).
… later: `AddPlatformAdmins` (2027-01-02, PR A1) — `PlatformAdmins`, `PlatformAuditLog` (see section 8).
