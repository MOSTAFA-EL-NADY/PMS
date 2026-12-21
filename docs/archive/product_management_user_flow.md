# Product management - User Flow

> **Archived — original specification, not the current system.** Written before or early in development (2023–2026). The code, `CLAUDE.md`, the `PMS_Memory/` vault and `docs/user-guide/` describe PMS as it is built; where this file disagrees with them, it is out of date.

## User Flow
USERFLOW DOCUMENTATION: PRODUCT MANAGEMENT SYSTEM (POS, INVENTORY, REPORTING)
PROJECT: Multi-Tenant SaaS Product Management Web Application (.NET/Angular/PostgreSQL)
VERSION: 1.1
DATE: 2024-05-29

NOTE: All user flows operate within a tenant context. After login, the user's TenantID is resolved from their JWT, and all data (products, stores, customers, sales, etc.) is automatically scoped to their tenant.

---

## 1. CORE USER FLOWS OVERVIEW

This document details the primary user journeys for the Product Management System, focusing on the critical paths defined by the Target User Profiles (Cashier and Store Manager).

### 1.1. Flow Map Legend

| Icon | Description | Primary User | Feature Area |
| :--- | :--- | :--- | :--- |
| 🛒 | POS Checkout Process | Cashier | POS & Checkout |
| 📦 | Inventory Adjustment/Receiving | Cashier/Manager | Inventory Management |
| 📊 | Daily Performance Review | Store Manager | Reporting & Analytics |
| 👤 | Customer Profile Lookup | Cashier | CRM |

---

## 2. DETAILED USER FLOWS

### 2.1. Flow 1: Cashier - Fast Checkout Transaction (🛒)

**Goal:** Process a standard sale quickly and accurately, adhering to the UX focus (Minimalist, Large Inputs).

**Primary User:** Cashier

| Step | Action/Interaction | System Response/State Change | Wireframe Notes / UX Focus |
| :--- | :--- | :--- | :--- |
| 1. Load POS Screen | System loads the dedicated POS interface. | Auto-focus applied to the Product Search/Barcode Input field. | **UX Focus:** Immediate readiness for scanning (Square/Clover inspiration). |
| 2. Scan Product (Variant) | Cashier scans the product barcode or types SKU. | System queries product master. If variants exist (Size/Color), a modal/overlay appears to select the correct variant (if not already embedded in the barcode data). | **UX Focus:** Large selection buttons for variants if required. Immediate success feedback (sound/visual flash). |
| 3. Add to Cart | Selected item/variant is added to the transaction line items. | Line item displays: Product Name, Variant details, Quantity (default 1), Unit Price. Total Cart Value updates instantly at the bottom. | **UX Focus:** Clear visual separation for each line item. Easy quantity adjustment (+/- buttons). |
| 4. Apply Discount (Optional) | Cashier clicks \"Apply Discount/Promo.\" Enters a valid coupon code or selects a pre-approved manual discount percentage (if permissions allow). | System validates coupon/discount rules. Discount amount is clearly subtracted from the subtotal. | Manager override prompt IF the discount exceeds the cashier's threshold (future enhancement, current: basic discount application). |
| 5. Finalize Payment | Cashier clicks \"Complete Sale.\" | System presents available payment options (Cash, Card, Wallet). | **UX Focus:** Large, distinct buttons for payment methods. |
| 6. Process Payment | Cashier selects payment type (e.g., Card) and finalizes terminal interaction. | Transaction marked as PAID. System generates a unique Sale ID. | If offline, transaction is marked as OFFLINE and stored locally (Local DB/Cache). |
| 7. Receipt Generation | Cashier selects Email/SMS/No Receipt. | Digital receipt is sent/generated. System prompts for next transaction. | **UX Focus:** Clear confirmation overlay before returning to Step 1. |

---

### 2.2. Flow 2: Cashier - Handling Returns & Exchanges (🧾)

**Goal:** Process a return quickly, updating inventory immediately (as per current protocol: no manager approval needed).

**Primary User:** Cashier

| Step | Action/Interaction | System Response/State Change | Wireframe Notes / UX Focus |
| :--- | :--- | :--- | :--- |
| 1. Initiate Return | Cashier navigates to the \"Returns\" tab within the POS interface. | Input field appears to search by Original Sale ID or scan the item being returned. | **UX Focus:** Separate view from standard checkout for clarity. |
| 2. Locate Original Sale | Cashier enters Sale ID and retrieves the original transaction details. | Original line items are displayed. Cashier selects the items being returned. | Easy selection checkboxes/toggles next to each item. |
| 3. Specify Return Details | Cashier selects the Return Reason (e.g., Wrong Size, Defective). | System logs the reason against the return record. | Required field: Reason Tracking. |
| 4. Finalize Return | Cashier clicks \"Process Return.\" | System initiates a negative transaction entry. Stock level for the specific variant is increased by the returned quantity. Refund amount is calculated and processed (Cash/Credit/Exchange). | **System Constraint:** Inventory is updated immediately, supporting the \"restock the item\" protocol. |
| 5. Confirmation | System confirms the refund amount and inventory adjustment. | Audit log records the Cashier ID, Time, Item, and Reason. |

---

### 2.3. Flow 3: Store Manager - Daily Performance Review (📊)

**Goal:** Review critical real-time sales performance metrics (Daily Sales Tally) remotely via the Mobile App or Desk Dashboard.

**Primary User:** Store Manager (Mobile Context)

| Step | Action/Interaction | System Response/State Change | Wireframe Notes / UX Focus |
| :--- | :--- | :--- | :--- |
| 1. Access Dashboard | Manager logs into the Mobile App and lands on the default summary screen. | System fetches data from the central reporting database/cache layer. | **Mobile UX:** Prioritize high-contrast, summarized KPI cards at the top. |
| 2. View Daily Sales KPI Card | Manager views the top card labeled \"Today's Performance.\" | Displays: Total Sales Amount, Number of Transactions, Average Order Value, Returns Total (all for the current calendar day). | **Reporting Priority:** This must load first and be visually dominant. |
| 3. Review Payment Breakdown | Manager taps the Daily Sales KPI Card. | Detailed view opens showing the breakdown: Cash %, Card %, Wallet %, etc. | Clean, easy-to-read pie/bar chart visualization. |
| 4. Check Stock Alerts | Manager navigates to the \"Alerts/Notifications\" section. | System displays prioritized alerts: Low Stock (Must Restock), High Return Rate on specific item, Unusually Low Sales Volume. | **Mobile UX:** Push notification integration for critical alerts (e.g., Stockout). |
| 5. Drill Down (Profit) | Manager navigates to the \"Reports\" section and selects \"Profit Margin Summary (Top Sellers).\" | Displays a list view sorted by Gross Margin %. Shows Cost Price vs. Selling Price. | **Reporting Priority:** Highlights Top Profitable Items and Low-Margin Items. |

---

### 2.4. Flow 4: Cashier/Manager - Receiving New Stock (📦)

**Goal:** Accurately log incoming inventory against a Purchase Order (or manually) and update real-time stock levels.

**Primary User:** Cashier (if delegated) or Store Manager

| Step | Action/Interaction | System Response/State Change | Wireframe Notes / UX Focus |
| :--- | :--- | :--- | :--- |
| 1. Initiate Receiving | User navigates to Inventory > Stock Receiving module. Selects the originating Purchase Order (if available) or chooses \"Manual Receipt.\" | System prepares the receiving form, pre-populating expected quantities if a PO is linked. | Clear selection mechanism for PO lookup. |
| 2. Scan Received Items | User scans the barcode/SKU of the incoming product variant. | System prompts for the quantity received for that specific variant. | Barcode scanning workflow optimized for speed (similar to POS). |
| 3. Handle Discrepancies | If the quantity received differs from the PO (or if manually entering), the user inputs the actual count. | System flags the variance for review (if PO linked). Stock is updated based on the **actual received quantity**. | Mandatory comment field for variance explanation. |
| 4. Finalize Receipt | User confirms all received goods and clicks \"Finalize Stock Update.\" | **Database Transaction Initiated:** 1. Inventory table updated (Stock Quantity increased). 2. Audit Log entry created detailing who received, when, and from where (PO/Supplier). 3. **Real-time stock synchronization triggers** for central inventory recalculation. | **Constraint Compliance:** Relies on ACID transaction integrity for accurate stock levels. |

---

### 2.5. Flow 5: Manager - User Role Management (🔐)

**Goal:** Create a new user account and assign the appropriate permission set (e.g., creating a new Cashier).

**Primary User:** Store Manager

| Step | Action/Interaction | System Response/State Change | Wireframe Notes / UX Focus |
| :--- | :--- | :--- | :--- |
| 1. Access Security Settings | Manager navigates to Settings > User Management. | Displays a list of existing users with their assigned roles. | Standard administrative table view. |
| 2. Create New User | Manager clicks \"Add New User.\" | System presents a modal form. | Form fields: Name, Email, Password (initial setup). |
| 3. Assign Role | Manager selects the Role dropdown (Admin, Manager, Cashier). | System automatically maps the role to the predefined Role-Based Access Control (RBAC) permissions matrix. | **Security:** Must clearly state which permissions are being granted/denied based on the selection. |
| 4. Save User | Manager saves the new account. | User record created in the User table. Audit log records the Manager's action. | Immediate email notification to the new user with login instructions (optional). |

---

### 2.6. Flow 6: New Client - Tenant Registration (🏢)

**Goal:** A new client registers on the platform, creating their organization (Tenant), admin account, and first store.

**Primary User:** New Client (unauthenticated)

| Step | Action/Interaction | System Response/State Change | Notes |
| :--- | :--- | :--- | :--- |
| 1. Visit Registration | Client navigates to the registration page. | System displays the registration form. | Public endpoint; no authentication required. |
| 2. Fill Organization Info | Client enters organization name, contact email, contact phone. | Form validates inputs in real-time. | Organization name becomes the Tenant name. |
| 3. Create Admin Account | Client enters username, email, and password for the admin user. | Password strength validation. | This user becomes the tenant admin with full permissions. |
| 4. Add First Store | Client enters store name and address. | System validates inputs. | At least one store is required during registration. |
| 5. Submit Registration | Client clicks "Create Account." | **ACID Transaction:** System creates Tenant, admin User (with Admin role), and first Store in a single database transaction. JWT is generated with TenantID. | If any step fails, the entire operation is rolled back. |
| 6. Access Dashboard | Client is redirected to the Dashboard. | System loads tenant-scoped data (empty initially). | Client can now add products, more stores, users, etc. |

**Localization:** the language chosen on the registration screen becomes the admin's saved preference; names may be entered in any language (an Arabic organization name gets an Arabic slug); an empty first-store name defaults to "Main Store" in the chosen language.

### 2.7. Flow 7: Any User - Choosing the Interface Language (🌐)

**Goal:** Use the system in English or Arabic.

**Primary User:** Any user (signed in or not)

| Step | Action/Interaction | System Response/State Change | Notes |
| :--- | :--- | :--- | :--- |
| 1. Open the app | User opens the login page. | Page shows in the language last used on this device, or the browser's language. | Arabic renders right-to-left. |
| 2. Switch language | User clicks the language switcher (login, register, or topbar). | All labels, messages, dates and numbers change instantly; layout mirrors for Arabic. | User data (names, SKUs) is never translated. |
| 3. Save preference | (Signed in) the choice is saved to the user's profile. | `PUT /api/auth/me/preferences`. | Language is per user, not per tenant. |
| 4. Sign in elsewhere | User signs in on another device. | The user's saved language is applied over the device's. | Errors (e.g. wrong password) appear in the active language. |

---

## 3. OFFLINE SYNC STRATEGY FLOW (POS)

This flow details how the system handles connectivity loss during a critical POS transaction.

**Assumption:** Offline strategy dictates that local sales are never deleted, and reconciliation happens centrally upon reconnection.

| Step | Action/Interaction | System State (Offline) | System State (Online Reconnection) |
| :--- | :--- | :--- | :--- |
| 1. Loss of Connection | POS device loses network connectivity mid-transaction or before starting. | POS UI remains fully functional. Local transactions are flagged as OFFLINE. Inventory levels are temporarily maintained locally for checkout validation. | N/A |
| 2. Offline Sale Completion | Cashier completes the transaction using accepted payment methods (assuming payment terminal can handle offline authorization or cash is taken). | Sale record is written to the local, isolated storage (e.g., Local DB cache). A temporary ID is assigned. | N/A |
| 3. Connection Restored | Network connectivity is re-established (e.g., Wi-Fi reconnects). | The POS application initiates the sync process automatically or prompts the user. | N/A |
| 4. Data Upload & Reconciliation | The application sends the queued OFFLINE transactions in chronological order to the central .NET API. | API validates each transaction against the current central database state (primarily inventory). | Central DB commits all queued transactions via database transactions (ensuring ACID compliance). Local inventory is synchronized based on the *final* central stock count after reconciliation. |
| 5. Final Status | Local system confirms successful upload. | Local OFFLINE flag is cleared for those records. | Central reporting dashboards immediately reflect the newly synchronized sales data. |
