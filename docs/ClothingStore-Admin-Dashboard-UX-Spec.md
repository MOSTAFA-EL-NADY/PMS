# Clothing Store Admin Dashboard — UX/UI Design Specification

**Type:** Multi-tenant SaaS admin system with POS (web app)  
**Users:** Tenant admin, Store manager, Cashier (each tenant manages their own stores independently)  
**Focus:** Desktop-first, clean SaaS, speed-optimized (especially POS), cloud-based, tenant-scoped data

---

# 1. Global Layout Structure

## 1.1 Shell Architecture

```
┌─────────────────────────────────────────────────────────────────────┐
│  Top Bar (multi-store: store switcher | Search | User | Notifications)│
├──────────────┬──────────────────────────────────────────────────────┤
│              │                                                        │
│   SIDEBAR    │   MAIN CONTENT AREA                                   │
│   (260px)    │   - Page header (title, breadcrumb, actions)           │
│              │   - Content area (cards, tables, forms, etc.)          │
│   - Logo     │   - Scrollable / full viewport                         │
│   - Store    │                                                        │
│   - Nav      │                                                        │
│   - Footer   │                                                        │
│              │                                                        │
└──────────────┴──────────────────────────────────────────────────────┘
```

- **Fixed sidebar** on the left; content area fills remaining width.
- **Top bar:** Used for multi-store (store switcher dropdown), global search (optional), user avatar, notifications. Single-store: minimal or no top bar.
- **Full viewport height** for content; vertical scroll as needed.

## 1.2 Sidebar Structure

| Section | Content | Visibility |
|---------|---------|------------|
| **Brand** | Logo + app name | Always |
| **Store switcher** | Dropdown: current store / all stores (multi-store) | Multi-store only |
| **Primary nav** | Dashboard, POS, Products, Inventory, Customers, Reports | By role |
| **Operations** | Purchases, Suppliers | Admin, Manager |
| **Commerce** | Pricing & Promotions, Returns | Admin, Manager |
| **Finance** | Expenses, P&L | Admin |
| **Admin** | Users & Roles, Integrations, Audit Log | Admin only |
| **Settings** | App settings, backup | Admin only |
| **Footer** | User name, role badge, Logout | Always |

**Nav item pattern:** Icon (left) + Label + Optional badge (e.g. low-stock count, pending returns).

**Active state:** Subtle background tint + left border accent.

**Collapsed mode:** Icon-only, 72px width (optional for very narrow windows).

## 1.3 Navigation by Role

| Page | Admin | Manager | Cashier |
|------|-------|---------|---------|
| Dashboard | ✓ | ✓ | ✓ |
| POS | ✓ | ✓ | ✓ (primary) |
| Products | ✓ | ✓ | Read-only (optional) |
| Inventory | ✓ | ✓ | — |
| Customers | ✓ | ✓ | ✓ (lookup, add points) |
| Reports | ✓ | ✓ | — |
| Purchases | ✓ | ✓ | — |
| Suppliers | ✓ | ✓ | — |
| Pricing & Promotions | ✓ | ✓ | — |
| Returns | ✓ | ✓ | ✓ |
| Expenses | ✓ | — | — |
| Users & Roles | ✓ | — | — |
| Integrations | ✓ | — | — |
| Audit Log | ✓ | — | — |
| Settings | ✓ | — | — |

---

# 2. Design System

## 2.1 Design Tokens

### Color Palette (Adapted from Template — Dark Theme)

| Token | Hex / Value | Usage |
|-------|-------------|-------|
| **Background** | `#0a0a0f` | Page background |
| **Panel BG** | `rgba(25, 25, 40, 0.6)` | Main content panels |
| **Sidebar BG** | `rgba(20, 20, 30, 0.95)` | Sidebar |
| **Card BG** | `rgba(35, 35, 50, 0.8)` | Cards, tables |
| **Primary** | `#8b5cf6` | CTAs, links, accents |
| **Primary Hover** | `#7c3aed` | Button hover |
| **Text Primary** | `#fff` / `rgba(255,255,255,0.9)` | Headings, primary |
| **Text Secondary** | `rgba(255,255,255,0.8)` | Body |
| **Text Muted** | `rgba(255,255,255,0.6)` | Labels, captions |
| **Border** | `rgba(255,255,255,0.06)` | Borders |
| **Success** | `#22c55e` | Success, in-stock |
| **Warning** | `#eab308` | Low stock |
| **Error** | `#ef4444` | Out of stock, errors |
| **Info** | `#3b82f6` | Neutral info |
| **Accent Teal** | `#14b8a6` | Card accent, loyalty |
| **Accent Orange** | `#f97316` | Revenue, expenses |

### Typography Scale

| Style | Font | Size | Weight | Usage |
|-------|------|------|--------|-------|
| Page title | Inter | 24px | 700 | Page heading |
| Section title | Inter | 18px | 600 | Section headings |
| Card title | Inter | 16px | 600 | Card titles |
| Body | Inter | 14px | 400 | Default text |
| Caption | Inter | 12px | 400 | Labels, table headers |
| Nav / Button | Inter | 14px | 500 | Nav, buttons |
| POS amount | Inter | 32px | 700 | Total amount on POS |

### Spacing Scale

| Token | Value | Usage |
|-------|-------|-------|
| xs | 8px | Icon gaps, tight |
| sm | 16px | Nav gaps, small padding |
| md | 24px | Section spacing, card padding |
| lg | 32px | Page padding |
| xl | 48px | Major gaps |
| sidebar | 260px | Sidebar width |

### Radius & Shadows

| Token | Value |
|-------|-------|
| Radius sm | 8px |
| Radius md | 12px |
| Radius lg | 16px |
| Card shadow | `0 0 60px rgba(139, 92, 246, 0.06)` |
| Elevation | `0 2px 8px rgba(0,0,0,0.2)` |

## 2.2 Component Library Structure

### Cards
- **Base card:** 14px radius, 24px padding, subtle border, optional left accent (3px).
- **Accent colors:** Teal, green, orange, blue for different card types.
- **Hover:** Slight lift (`translateY(-2px)`) and stronger shadow.
- **States:** Default, hover, selected (e.g. product tile in POS).

### Tables
- **Header:** 12px font, uppercase or 600 weight, muted text.
- **Rows:** 14px body, zebra or hover highlight.
- **Actions:** Icon buttons in last column; compact.
- **Empty state:** Centered message + primary action.

### Buttons
| Type | Use case |
|------|----------|
| Primary | Main actions (Checkout, Save, Add) |
| Secondary | Cancel, Back, secondary actions |
| Ghost | Table row actions, subtle links |
| Danger | Delete, void transaction |

### Modals
- **Overlay:** Dark, 60% opacity.
- **Panel:** Centered, 16px radius, max-width 480px (form) or 600px (confirm).
- **Header:** Title + close; optional subtitle.
- **Footer:** Primary + Secondary buttons right-aligned.

### Forms
- **Labels:** Above field, 12px caption.
- **Inputs:** 14px, 40px height, 8px radius.
- **Validation:** Red border + error message below.

### Badges
- **Status:** Pill, colored background (success, warning, error).
- **Count:** Small circle or pill for nav items.

---

# 3. Page-by-Page UX Breakdown

---

## 3.1 Dashboard

### Layout structure
- **Left:** Sidebar.
- **Main:** Full-width panel with:
  - Page header (title, store selector for multi-store, date range filter, export).
  - Grid of metric cards (4 columns on desktop); real-time.
  - 2-column section: recent sales (left, ~60%) + low-stock alerts (right, ~40%).

### Component hierarchy
```
Page header
├── Title: "Dashboard"
├── Date range selector (Today / Week / Month)
└── Export button (secondary)

Metric cards (4-col grid)
├── Today's sales (primary accent)
├── Transactions count
├── Avg. ticket
└── Top category

Content grid (2-col)
├── Recent sales table (compact, 5–10 rows)
└── Low-stock alerts (list with product name, SKU, qty, link to Inventory)
```

### UX flow
1. Land on Dashboard → see summary at a glance.
2. Change date range → metrics and tables update.
3. Click a low-stock item → navigate to Inventory.
4. Click a recent sale → (future: Sale detail or POS).

### Key actions
- Change date range.
- Export report (if available).
- Go to Inventory from low-stock alert.
- Quick access to POS (sidebar).

### Information priority
1. Today's revenue.
2. Transaction volume & avg. ticket.
3. Low-stock items (actionable).
4. Recent activity.

### Design notes
- Metric cards use accent colors (teal revenue, orange transactions).
- Keep tables minimal; primary = cards.

---

## 3.2 POS & Checkout Screen

### Layout structure
- **Full viewport, minimal sidebar** (or collapsible) to maximize space.
- **Left (60–65%):** Product grid/search + barcode scan zone.
- **Right (35–40%):** Cart + totals + payment controls.
- **Top bar:** Store name, time, user, barcode input (focus-ready for scanner).

### Component hierarchy
```
┌─────────────────────────────────────────────────────────────────────┐
│ Top bar: [Store ▼] [Barcode scan / Search...] [Time] [User] [Returns]│
├────────────────────────────────┬────────────────────────────────────┤
│ Product search / barcode zone  │ Cart                               │
│ [Search] [Category tabs]       │ ┌──────────────────────────────────┤
│                                │ │ Items (scrollable)                │
│ Product grid                   │ │ - Variant | Qty | Price | Disc | ×│
│ ┌────┐ ┌────┐ ┌────┐ ┌────┐   │ └──────────────────────────────────┤
│ │img │ │img │ │img │ │img │   │ [Add customer] [Apply promo code]   │
│ │P1  │ │P2  │ │P3  │ │P4  │   │ [Quick discount % or $]             │
│ │$XX │ │$XX │ │$XX │ │$XX │   │ ─────────────────────────────────   │
│ └────┘ └────┘ └────┘ └────┘   │ Subtotal: $XX.XX                    │
│ ... (scrollable)               │ Tax: $X.XX                          │
│                                │ Discount: -$X.XX                    │
│                                │ TOTAL: $XXX.XX (32px bold)          │
│                                │ [Pay] (primary) [Void] (secondary)  │
└────────────────────────────────┴────────────────────────────────────┘
```

### POS features (wireframe-level)
- **Barcode scan:** Dedicated input (auto-focus for scanner); resolves to product variant (size/color); adds to cart.
- **Multiple payment types:** Pay modal with options — Cash, Card, Digital wallet; split payment supported.
- **Digital receipt:** Post-sale step — Email, SMS, or both; optional print.
- **Quick discount:** Apply % or $ to cart or line item; membership discount auto-applied if customer linked.
- **Promo codes:** Input field; validates and applies rules from centralized promotions.
- **Return & exchange:** Link/button → navigates to Returns page (workflow tied to original sale).

### UX flow
1. Search, browse, or **scan barcode** → add to cart (variant resolved from barcode).
2. Adjust quantity (input or +/-).
3. Optional: add customer (loyalty lookup), apply promo code, apply discount.
4. Click Pay → payment modal (Cash / Card / Wallet; split if needed).
5. Complete → digital receipt (email/SMS) + print option; clear cart for next sale.
6. Return/exchange: navigate to Returns from top bar or sidebar.

### Key actions
- Barcode scan (auto-focus input).
- Search products (type-ahead).
- Add to cart (single click or scan).
- Change quantity, remove item.
- Add customer (loyalty).
- Apply promo code.
- Apply discount (% or $).
- Pay (primary) → select payment type(s).
- Void transaction (confirm).
- Open Returns.

### Information priority
1. Cart total (prominent).
2. Cart items (variant, qty, price, discount).
3. Product grid (browse + tap).
4. Barcode/search (always visible).

### Design notes
- **Speed:** Large touch targets, few clicks, keyboard shortcuts (F2 search, Enter pay).
- **Barcode:** Resolves to specific variant (size/color); duplicate scan = quantity +1.
- **Grid:** 4–6 columns; tiles show image, name, variant, price.
- **Payment terminals:** UI accommodates terminal integration (card, tap).

---

## 3.3 Inventory Management

### Layout structure
- **Left:** Sidebar.
- **Main:** Header + store/warehouse filter + alerts + filters + table + pagination.
- **Optional:** Right drawer for add/edit, bulk actions bar when rows selected.

### Component hierarchy
```
Page header
├── Title: "Inventory"
├── [Add product] [Stock transfer] (primary)
├── [Import CSV/Excel] [Export] [Generate barcodes] (secondary)
└── Store/warehouse selector (multi-store) + Search + filters

Low-stock alerts bar (if any)
├── Count + summary
└── Link to reorder recommendations

Table
├── Columns: SKU | Product | Variant (size/color/style) | Store/Location | Qty | Unit | Status | Reorder | Actions
├── Status: In stock (green), Low (yellow), Out (red)
├── Unit display: pieces, cases, packs (with conversion if applicable)
└── Row actions: Edit, Adjust stock, Generate barcode/QR

Bulk actions bar (when selected)
└── Adjust stock | Transfer | Export selected

Pagination (bottom)
```

### Inventory features (wireframe-level)
- **Real-time stock:** Quantities reflect live sales and updates across stores.
- **Multi-warehouse/branch:** Filter by store/warehouse; columns show per-location qty or aggregated.
- **Variants:** Size, color, style, batch, MRP per variant row.
- **Low-stock alerts:** Bar or banner with count; link to reorder recommendations.
- **Reorder recommendations:** List of items below threshold with suggested qty (automated).
- **Unit conversion:** Display in pieces; support cases/packs → pieces (e.g. 2 cases × 12 = 24 pcs).
- **Bulk import/export:** CSV/Excel; template download; validate and map columns.
- **Barcode/QR generation:** Per-SKU or per-variant; bulk generate and print labels.

### UX flow
1. Select store/warehouse (multi-store).
2. View table; filter by category, status, search.
3. Review low-stock alerts → reorder recommendations.
4. Add product, adjust stock (inline or modal), or stock transfer.
5. Bulk select → adjust, transfer, or export.
6. Import from CSV/Excel; export for audit.
7. Generate barcodes/QR for selected SKUs.

### Key actions
- Add product, Stock transfer.
- Import / export (CSV, Excel).
- Generate barcodes/QR.
- Search / filter (category, status, store).
- Edit product, Adjust stock (single or bulk).
- View reorder recommendations.

### Information priority
1. SKU, product, variant (identification).
2. Quantity, unit, status (actionable).
3. Store/location (multi-store).
4. Reorder threshold and recommendations.

### Design notes
- Dense table; compact rows for speed.
- Low-stock and out-of-stock rows highlighted.
- Unit conversion shown inline (e.g. "24 pcs (2 cases)").

---

## 3.4 Products & Catalog

### Layout structure
- **Left:** Sidebar.
- **Main:** Product list (cards or table) + product detail when selected.
- **Layout:** Master list left (~40%) | Detail/edit right (~60%), or full-width table with expandable rows.

### Component hierarchy
```
Page header
├── Title: "Products"
├── [Add product] (primary)
└── Search + Category filter + Collection filter + Tag filter (seasonal, trend)

Two-panel layout (or table with expand)
├── Left: Product list
│   └── Card/row: Image | Name | Category | Collections | Tags | Base price | Variants count
└── Right: Product detail
    ├── Basic info: Name, SKU, category, descriptions, images
    ├── Attributes: Size, Color, Style, Batch, MRP (for variant matrix)
    ├── Variants section (size × color × style matrix)
    │   └── Table: Size | Color | Style | SKU | Barcode | Price | Stock | Actions
    ├── Collections (multi-select)
    ├── Tags (seasonal, trend)
    └── [Save] [Delete] [Generate barcodes]
```

### Product & catalog features (wireframe-level)
- **Product master:** Name, SKU, category, description, images, attributes.
- **Variant matrix:** Size × Color × Style (and optionally batch); grid to add/edit variants in bulk.
- **Per-variant:** SKU, barcode (auto or manual), price, stock; barcode generator per variant.
- **Categories & collections:** Category tree; collections for grouping (e.g. "Summer 2025").
- **Seasonal & trend tags:** Tag products for filtering and reporting.
- **Barcode SKU generator:** Auto-generate per variant; export for printing.

### UX flow
1. Browse products; filter by category, collection, tags.
2. Click product → detail panel opens.
3. Edit base info, images, descriptions.
4. Add/edit variants via matrix (Size × Color × Style) or manual.
5. Assign collections and tags.
6. Generate barcodes for variants.
7. Save; product goes live in POS and inventory.

### Key actions
- Add product.
- Add variant (matrix or manual).
- Edit variant (price, stock, barcode).
- Generate barcodes (per variant or bulk).
- Assign category, collections, tags.
- Save product.

### Information priority
1. Product name and image.
2. Variants (size, color, style, SKU, barcode, stock).
3. Category, collections, tags.
4. Base price and MRP.

### Design notes
- Variant matrix: grid to quickly add Size × Color × Style combinations.
- Barcode per variant; sync with POS scan.

---

## 3.5 Customers & CRM (Loyalty)

### Layout structure
- **Left:** Sidebar.
- **Main:** Tabs (Customers | Segments | Loyalty rules) or single view with loyalty summary.
- **Header:** Search, add customer, filters; customer detail in drawer/modal.

### Component hierarchy
```
Page header
├── Title: "Customers"
├── [Add customer] (primary)
└── Search + filter (loyalty tier, segment, last visit)

Tabs: Customers | Segments | Loyalty rules

Customers tab
├── Table: Name | Phone | Email | Points | Tier | Segment | Last visit | LTV | Actions
└── Click row → Customer detail drawer

Customer detail drawer
├── Contact info
├── Purchase history (table)
├── Loyalty: Points balance, tier, rewards
├── Preferences & buying patterns (summary)
├── Targeted promotions (applied/eligible)
└── [Edit] [Add points] [Send promo]

Segments tab (admin)
├── Segment list (e.g. VIP, New, Churned)
├── Criteria (spend, frequency, recency)
└── Use for targeted offers

Loyalty rules tab (admin)
├── Points per $ spent
├── Tier thresholds (Bronze, Silver, Gold)
├── Redemption rules
└── Membership discount rules
```

### Customer & CRM features (wireframe-level)
- **Profiles:** Contact info, purchase history, preferences.
- **Loyalty:** Points, tiers, rewards; auto-apply membership discounts at POS.
- **Segments:** Create segments by spend, frequency, recency; use for targeted promos.
- **Targeted promotions:** Send promo codes or offers to segments.
- **Buying patterns:** Summary of top categories, avg. ticket, frequency.
- **LTV:** Lifetime value display in list and detail.

### UX flow
1. Search by name/phone/email.
2. View list; filter by tier, segment.
3. Click customer → detail drawer (history, loyalty, preferences).
4. Edit, add points, send targeted promo.
5. Configure segments and loyalty rules (admin).

### Key actions
- Add customer.
- Search customer (phone-first).
- View/edit customer.
- Add/revoke points.
- Send targeted promotion.
- Configure segments and loyalty rules.

### Information priority
1. Customer identity (name, phone).
2. Loyalty points and tier.
3. Purchase history and LTV.
4. Segment and preferences.

### Design notes
- Phone-first search (common at POS).
- Loyalty uses teal accent.

---

## 3.6 Reports & Analytics

### Layout structure
- **Left:** Sidebar.
- **Main:** Report type selector + filters + report output (cards, charts, tables).
- **Layout:** Filters top or side panel | Report content fills main area.

### Component hierarchy
```
Page header
├── Title: "Reports"
└── [Export PDF] [Export Excel] (secondary)

Report type tabs or sidebar
├── Sales: Summary | By product | By category | Trends | Seasonality
├── Inventory: Valuation | Aging stock | Slow-moving
├── Profit & loss
├── Product performance
└── Customer analytics

Filters
├── Date range (Today, Week, Month, Quarter, Custom)
├── Store/location (multi-store)
└── Category (optional)

Report output (real-time)
├── Summary cards (metrics)
├── Charts (bar, line, pie for trends)
├── Data table (sortable, paginated, drill-down)
└── Seasonality / trend insight (if applicable)
```

### Reports features (wireframe-level)
- **Real-time dashboards:** Daily/weekly/monthly sales; auto-refresh.
- **Inventory reports:** Aging stock, slow-moving items, valuation.
- **P&L summaries:** Revenue, COGS, margin, expenses.
- **Product performance:** Top sellers, worst performers, margin by product.
- **Sales trends & seasonality:** Charts; comparison periods.
- **Export:** PDF, Excel; scheduled exports (optional).

### UX flow
1. Select report type.
2. Set date range and filters (store, category).
3. View report (real-time; auto-load or "Generate").
4. Drill down (e.g. category → products).
5. Export PDF or Excel.

### Key actions
- Select report type.
- Set filters (date, store, category).
- Drill down (click row/chart segment).
- Export PDF, Excel.

### Information priority
1. Primary metric (revenue, margin, etc.).
2. Chart (trend, seasonality).
3. Table (detail).
4. Export controls.

### Design notes
- Default: "This month"; presets: Today, Week, Month, Quarter.
- Real-time refresh indicator.

---

## 3.7 Expenses Management

### Layout structure
- **Left:** Sidebar.
- **Main:** Header + filters + table + add expense.
- **Optional:** Summary cards (total expenses, by category).

### Component hierarchy
```
Page header
├── Title: "Expenses"
├── [Add expense] (primary)
└── Date range + category filter

Summary cards (optional)
├── Total this period
└── By category (rent, utilities, supplies, etc.)

Table
├── Columns: Date | Category | Description | Amount | Receipt | Actions
└── Row actions: Edit, Delete

Pagination
```

### UX flow
1. View expense list.
2. Filter by date, category.
3. Add expense → form (date, category, amount, description, receipt).
4. Edit/delete as needed.
5. Export for accounting.

### Key actions
- Add expense.
- Filter (date, category).
- Edit / delete.
- Export.
- Attach receipt (link/upload).

### Information priority
1. Amount and date.
2. Category and description.
3. Receipt (audit).

### Design notes
- Category dropdown: Rent, Utilities, Supplies, Payroll, etc.
- Amount input: numeric, 2 decimals.
- Orange accent for expense context.

---

## 3.8 Purchases (Purchase Orders)

### Layout structure
- **Left:** Sidebar.
- **Main:** Header + filters + PO list/table + create/edit PO flow.

### Component hierarchy
```
Page header
├── Title: "Purchase Orders"
├── [Create PO] (primary)
└── Search + filters (supplier, status, date)

PO list table
├── Columns: PO # | Supplier | Date | Status | Items | Total | Actions
├── Status: Draft, Sent, Partial, Received, Closed
└── Row actions: View, Edit, Receive goods

PO detail / create form
├── Supplier selector
├── Line items (product, variant, qty, cost)
├── Add from vendor catalog (if synced)
├── Totals
└── [Save] [Submit] [Receive goods]
```

### Features
- Create and track POs.
- Receive goods → stock updates.
- Link to supplier; optional vendor catalog sync.
- Status workflow: Draft → Sent → Partial/Received → Closed.

### UX flow
1. Create PO → select supplier, add line items.
2. Submit PO (optional: send to supplier).
3. Receive goods → partial or full; stock auto-updates.
4. Track by status; filter and search.

### Key actions
- Create PO, Edit PO.
- Receive goods (full/partial).
- Add from vendor catalog.
- Search / filter.

---

## 3.9 Suppliers (Vendor Management)

### Layout structure
- **Left:** Sidebar.
- **Main:** Supplier list + detail/edit panel or modal.

### Component hierarchy
```
Page header
├── Title: "Suppliers"
├── [Add supplier] [Import vendors] (primary)
└── Search + filter

Supplier list table
├── Columns: Name | Contact | Products | Performance | Last order | Actions
└── Row actions: View, Edit, Sync catalog

Supplier detail
├── Contact info
├── Product catalog (synced items)
├── Import/sync vendor catalog
├── Performance metrics
└── Purchase history
```

### Features
- Vendor profiles and contact info.
- Import/sync vendor catalog (products, variants).
- Supplier performance metrics (delivery, quality).
- Link POs to suppliers.

### UX flow
1. Add supplier or import vendors.
2. Sync catalog (import products from vendor).
3. View performance; link to POs.

### Key actions
- Add supplier, Import vendors.
- Sync catalog.
- View/edit supplier, View performance.

---

## 3.10 Pricing, Discounts & Promotions

### Layout structure
- **Left:** Sidebar.
- **Main:** Tabs (Price book | Promotions | Coupons | Rules) or grouped sections.

### Component hierarchy
```
Page header
├── Title: "Pricing & Promotions"
└── [Add promotion] [Add coupon] (primary)

Tabs: Price book | Promotions | Coupons | Discount rules

Price book tab
├── Centralized pricing rules
├── Product/category-level base prices
└── Override by store (multi-store)

Promotions tab
├── Active promotions list
├── Create: Name, type (%, $, BOGO, bundle), scope (product, category)
├── Date range, store
└── Auto-apply rules

Coupons tab
├── Coupon code list
├── Create: Code, discount, usage limit, expiry
└── Track redemptions

Discount rules tab
├── Auto-apply rules (e.g. membership tier)
├── Seasonal sales
└── Bundle deals
```

### Features
- Price book: centralized pricing; overrides by store.
- Custom promotions: seasonal, bundle, BOGO.
- Auto discount rules (membership, rules engine).
- Coupon codes with limits and expiry.
- Consistent pricing across stores.

### UX flow
1. Configure price book and overrides.
2. Create promotions and coupons.
3. Set auto-apply rules.
4. Promotions/coupons apply at POS.

### Key actions
- Add promotion, Add coupon.
- Edit price book.
- Configure discount rules.

---

## 3.11 Returns & Exchanges

### Layout structure
- **Left:** Sidebar.
- **Main:** Return list + create return flow (linked to original sale).

### Component hierarchy
```
Page header
├── Title: "Returns & Exchanges"
├── [New return] (primary)
└── Search + filters (status, date, reason)

Return list table
├── Columns: Return # | Original sale | Customer | Date | Reason | Condition | Status | Actions
├── Status: Pending, Approved, Refunded, Exchanged
└── Row actions: View, Approve, Process

Create return flow
├── Lookup original sale (receipt #, date, customer)
├── Select items to return
├── Reason (dropdown: defective, wrong size, changed mind, etc.)
├── Condition (defective, altered, restock)
├── Fraud prevention: Auth required (manager approval)
└── [Refund] or [Exchange] → link to new sale if exchange
```

### Features
- Workflow tied to original sale.
- Reason tracking (defective, wrong size, etc.).
- Condition tracking (defective, altered, restock).
- Fraud prevention (manager authorization).
- Refund or exchange (exchange links to new POS sale).

### UX flow
1. New return → lookup original sale.
2. Select items, reason, condition.
3. Authorization (if required).
4. Process refund or start exchange (new sale).

### Key actions
- Create return.
- Lookup sale.
- Approve (manager).
- Process refund or exchange.

---

## 3.12 Integrations

### Layout structure
- **Left:** Sidebar.
- **Main:** Integration cards list + detail/settings per integration.

### Component hierarchy
```
Page header
├── Title: "Integrations"
└── (No primary CTA; connect per integration)

Integration cards (grid or list)
├── Accounting (transactions, tax/VAT sync)
├── eCommerce (Shopify, WooCommerce)
├── Payment gateways & terminals
├── Email/SMS marketing
├── Analytics (Power BI, Looker)
└── Per card: Status (connected/disconnected), [Connect] [Settings]
```

### Features
- Accounting: sync transactions, tax/VAT.
- eCommerce: sync orders, products, inventory.
- Payment terminals and gateways.
- Email/SMS marketing tools.
- Analytics (Power BI, Looker, etc.).

### UX flow
1. Browse integration cards.
2. Connect → OAuth or API key flow.
3. Configure sync settings.
4. View sync status and logs.

### Key actions
- Connect, Disconnect, Configure per integration.

---

## 3.13 Users, Roles & Security

### Layout structure
- **Left:** Sidebar.
- **Main:** User list + role management + permissions.

### Component hierarchy
```
Page header
├── Title: "Users & Roles"
├── [Add user] (primary)
└── Search + filter by role

Users table
├── Columns: Name | Email | Role | Store(s) | Status | Actions
└── Row actions: Edit, Reset password, Deactivate

Role management
├── Predefined: Admin, Manager, Cashier
├── Permissions matrix (per role)
└── Custom roles (optional)

User detail form
├── Name, email, password
├── Role assignment
├── Store assignment (multi-store)
└── [Save]
```

### Features
- Role-based access: Admin, Manager, Cashier.
- Permissions per role (see 1.3).
- Assign users to stores (multi-store).
- Secure login and session management.

---

## 3.14 Audit Log

### Layout structure
- **Left:** Sidebar.
- **Main:** Log table with filters.

### Component hierarchy
```
Page header
├── Title: "Audit Log"
└── [Export] (secondary)

Filters
├── Date range
├── User
├── Action type (sale, return, stock adjust, settings change)
└── Store

Log table
├── Columns: Timestamp | User | Action | Entity | Details | Store
└── Paginated, sortable
```

### Features
- Log critical actions (sales, returns, stock, settings).
- Filter by user, action, date, store.
- Export for compliance.

---

## 3.15 Settings & Backup

### Layout structure
- **Left:** Sidebar.
- **Main:** Settings sections (general, tax, store, backup).

### Component hierarchy
```
Page header
├── Title: "Settings"
└── [Save] (primary, per section)

Sections (tabs or accordion)
├── General: Store name, currency, timezone
├── Tax / VAT: Rules, rates
├── Multi-store: Store list, addresses
├── Receipt: Logo, footer text
├── Backup & recovery: Schedule, last backup, [Restore]
└── Data export
```

### Features
- General settings, tax/VAT.
- Multi-store configuration.
- Backup schedule and restore.
- Receipt template customization.

---

# 4. User Flow Diagrams (Text-Based)

## 4.1 Cashier — Daily Sale

```
[Login] → [Dashboard] → [POS]
    │                        │
    │                        ├─ Scan barcode / Search / Browse
    │                        ├─ Add to cart
    │                        ├─ (Optional) Add customer (loyalty)
    │                        ├─ (Optional) Apply promo code / discount
    │                        └─ [Pay]
    │                             │
    │                             ├─ Select payment (Cash/Card/Wallet)
    │                             ├─ Complete
    │                             └─ Digital receipt (email/SMS) → [New sale] (loop)
    │
    ├─ [Returns] (process return) → Lookup sale → Refund/Exchange
    └─ [Customers] (lookup) → Back to POS
```

## 4.2 Manager — Process Return

```
[Returns] → [New return]
    │
    ├─ Lookup original sale
    ├─ Select items, reason, condition
    ├─ (If required) Manager authorization
    └─ [Refund] or [Exchange] → If exchange: POS for new sale
```

## 4.3 Admin — Inventory Restock (incl. Purchase)

```
[Login] → [Dashboard] → [Low-stock alert]
    │                        │
    │                        └─ Click → [Inventory] or [Reorder recommendations]
    │
    ├─ [Inventory] (direct)
    │       ├─ Filter / Search / Store selector
    │       ├─ Select product
    │       ├─ [Adjust stock] or [Stock transfer]
    │       └─ Or [Import CSV] for bulk
    │
    └─ [Purchases] (create PO)
            ├─ Select supplier
            ├─ Add line items (or sync from vendor catalog)
            ├─ Submit
            └─ [Receive goods] → Stock updates
```

## 4.4 Admin — New Product with Variants

```
[Products] → [Add product]
    │
    ├─ Enter base info (name, category, description, images)
    ├─ Add variants (Size × Color × Style matrix)
    │   └─ Per variant: SKU, barcode, price, stock, MRP
    ├─ Assign category, collections, tags (seasonal, trend)
    ├─ [Generate barcodes]
    └─ [Save] → Live in POS/Inventory
```

## 4.5 Admin — Configure Pricing & Promotions

```
[Pricing & Promotions] → Price book / Promotions / Coupons
    │
    ├─ Price book: Set base prices, store overrides
    ├─ Add promotion: Type, scope, date range
    ├─ Add coupon: Code, discount, limits
    └─ Auto-apply rules (membership, seasonal)
```

## 4.6 Admin — End-of-Day Reports

```
[Reports] → Select report (Sales, P&L, Inventory, Product performance)
    │
    ├─ Set date, store, category
    ├─ View real-time metrics + charts + table
    ├─ Drill down (e.g. category → products)
    └─ [Export PDF] [Export Excel]
```

## 4.7 Admin — Record Expense

```
[Expenses] → [Add expense]
    │
    ├─ Date, category, amount, description
    ├─ (Optional) Attach receipt
    └─ [Save] → Listed in table
```

## 4.8 Admin — Multi-Store & Integrations

```
[Top bar: Store switcher] → Switch context
[Integrations] → Connect Accounting / eCommerce / Payment / Marketing / Analytics
[Settings] → Configure stores, tax, backup
[Users & Roles] → Add user, assign role & store
[Audit Log] → Review critical actions
```

---

# 5. Sidebar Navigation Logic (Summary)

| Nav item | Icon suggestion | Badge |
|----------|-----------------|-------|
| Dashboard | Home/chart | — |
| POS | Shopping cart | — |
| Products | Tag/package | — |
| Inventory | Box/warehouse | Low-stock count |
| Customers | Users | — |
| Reports | Chart/bar | — |
| Purchases | File/order | Pending POs (opt) |
| Suppliers | Truck/vendor | — |
| Pricing & Promotions | Percent/tag | — |
| Returns | Return arrow | Pending (opt) |
| Expenses | Receipt/dollar | — |
| Users & Roles | Users/gear | Admin |
| Integrations | Plug | Admin |
| Audit Log | History | Admin |
| Settings | Gear | Admin |

**Order:** Dashboard → POS → Products → Inventory → Customers → Reports → Purchases → Suppliers → Pricing & Promotions → Returns → Expenses → Users & Roles → Integrations → Audit Log → Settings.

---

# 6. Design Decisions Summary

| Decision | Rationale |
|----------|-----------|
| Dark theme (template-inspired) | Matches reference; reduces glare for long shifts |
| Top bar for multi-store | Store switcher; context-aware |
| Full-viewport POS | Maximum space for product grid + cart |
| 260px sidebar | Consistent with template; enough for icons + labels |
| Metric cards on Dashboard | Quick comprehension; actionable alerts |
| Dense tables (Inventory, Reports) | Information density for admin tasks |
| Two-panel Products | List + detail without losing context |
| Search- and scan-first (POS) | Speed; barcode primary input |
| Role-based nav (Admin/Manager/Cashier) | Permissions match responsibilities |
| Returns tied to original sale | Audit trail; fraud prevention |
| Centralized pricing & promotions | Consistent rules across stores |
| Cloud-based (no offline POS) | Real-time sync; always-on connectivity |

---

# 7. Optional Advanced Features (Future Scope)

For later expansion; not in initial scope:

| Feature | UX implication |
|---------|----------------|
| **Omni-channel** (in-store + online sync) | Order sync UI; inventory visibility |
| **Click & collect / reservation** | Dedicated flow for pickup orders |
| **Staff performance & commissions** | Dashboard widget; reports tab |
| **Predictive analytics / AI restocking** | Inventory recommendations panel |
| **QR self-checkout** | Public-facing flow; separate from admin POS |
| **Mobile app** (managers, sales) | Responsive or native; subset of features |

---

*End of specification. Ready for feedback and refinement.*
