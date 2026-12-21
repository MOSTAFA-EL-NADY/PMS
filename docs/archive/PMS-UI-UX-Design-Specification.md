# PMS — Complete Figma-Ready UI/UX Design Specification

> **Archived — original specification, not the current system.** Written before or early in development (2023–2026). The code, `CLAUDE.md`, the `PMS_Memory/` vault and `docs/user-guide/` describe PMS as it is built; where this file disagrees with them, it is out of date.

**Product Management System (PMS)**
**Version:** 1.0
**Date:** 2026-02-27
**Type:** Multi-tenant SaaS admin system with POS (web app)
**Users:** Tenant Admin, Store Manager, Cashier (each tenant manages their own stores independently)
**Focus:** Desktop-first, dark theme, speed-optimized POS, cloud-based SaaS, tenant-scoped data

---

# PART 1: DESIGN FOUNDATION

---

## 1.1 Design Tokens

### 1.1.1 Color Palette (Dark Theme)

| Token Name | CSS Variable | Value | Usage |
|:-----------|:-------------|:------|:------|
| `--bg-page` | Background | `#0a0a0f` | Page canvas, body background |
| `--bg-sidebar` | Sidebar BG | `rgba(20, 20, 30, 0.95)` | Sidebar panel, left navigation |
| `--bg-panel` | Panel BG | `rgba(25, 25, 40, 0.6)` | Main content area panels |
| `--bg-card` | Card BG | `rgba(35, 35, 50, 0.8)` | Cards, table containers, modals |
| `--bg-card-hover` | Card Hover | `rgba(40, 40, 60, 0.9)` | Card hover state |
| `--bg-input` | Input BG | `rgba(15, 15, 25, 0.6)` | Input field backgrounds |
| `--bg-overlay` | Overlay | `rgba(0, 0, 0, 0.6)` | Modal/drawer overlays |
| `--bg-tooltip` | Tooltip | `rgba(50, 50, 70, 0.95)` | Tooltip backgrounds |
| `--bg-dropdown` | Dropdown | `rgba(30, 30, 48, 0.98)` | Dropdown menu panels |
| | | | |
| `--color-primary` | Primary | `#8b5cf6` | CTAs, active states, links, accent |
| `--color-primary-hover` | Primary Hover | `#7c3aed` | Button hover, link hover |
| `--color-primary-light` | Primary Light | `#a78bfa` | Active nav highlights, badges |
| `--color-primary-subtle` | Primary Subtle | `rgba(139, 92, 246, 0.12)` | Active nav background tint |
| `--color-primary-ghost` | Primary Ghost | `rgba(139, 92, 246, 0.06)` | Subtle hover backgrounds |
| | | | |
| `--color-success` | Success | `#22c55e` | In-stock, completed, positive |
| `--color-success-subtle` | Success Subtle | `rgba(34, 197, 94, 0.12)` | Success badge background |
| `--color-warning` | Warning | `#eab308` | Low-stock, pending, caution |
| `--color-warning-subtle` | Warning Subtle | `rgba(234, 179, 8, 0.12)` | Warning badge background |
| `--color-error` | Error | `#ef4444` | Out-of-stock, errors, delete |
| `--color-error-subtle` | Error Subtle | `rgba(239, 68, 68, 0.12)` | Error badge background |
| `--color-info` | Info | `#3b82f6` | Informational, neutral links |
| `--color-info-subtle` | Info Subtle | `rgba(59, 130, 246, 0.12)` | Info badge background |
| | | | |
| `--accent-teal` | Accent Teal | `#14b8a6` | Loyalty, CRM card accents |
| `--accent-green` | Accent Green | `#22c55e` | Revenue, positive card accents |
| `--accent-orange` | Accent Orange | `#f97316` | Expenses, revenue card accents |
| `--accent-yellow` | Accent Yellow | `#eab308` | Warning, pending card accents |
| `--accent-pink` | Accent Pink | `#ec4899` | Special promo card accents |
| `--accent-blue` | Accent Blue | `#3b82f6` | Info, reports card accents |
| | | | |
| `--text-primary` | Text Primary | `#ffffff` | Headings, primary content |
| `--text-secondary` | Text Secondary | `rgba(255, 255, 255, 0.8)` | Body text, descriptions |
| `--text-muted` | Text Muted | `rgba(255, 255, 255, 0.6)` | Labels, captions, disabled |
| `--text-disabled` | Text Disabled | `rgba(255, 255, 255, 0.3)` | Disabled inputs, inactive |
| `--text-inverse` | Text Inverse | `#0a0a0f` | Text on light backgrounds |
| | | | |
| `--border-default` | Border | `rgba(255, 255, 255, 0.06)` | Card borders, dividers |
| `--border-hover` | Border Hover | `rgba(255, 255, 255, 0.12)` | Hover state borders |
| `--border-focus` | Border Focus | `#8b5cf6` | Focus state borders |
| `--border-error` | Border Error | `#ef4444` | Validation error borders |

### 1.1.2 Typography Scale

**Font Family:** Inter (Google Fonts: `Inter:wght@400;500;600;700`), with **IBM Plex Sans Arabic** for Arabic glyphs (see §1.6)

```css
@import url('https://fonts.googleapis.com/css2?family=Inter:wght@400;500;600;700&family=IBM+Plex+Sans+Arabic:wght@400;500;600;700&display=swap');
--font: 'Inter', 'IBM Plex Sans Arabic', -apple-system, BlinkMacSystemFont, sans-serif;
```

| Token | Size | Weight | Line Height | Letter Spacing | Usage |
|:------|:-----|:-------|:------------|:---------------|:------|
| `--text-display` | 32px | 700 (Bold) | 40px (1.25) | -0.02em | POS grand total |
| `--text-h1` | 24px | 700 (Bold) | 32px (1.33) | -0.01em | Page titles |
| `--text-h2` | 18px | 600 (Semi-Bold) | 28px (1.56) | 0 | Section headings |
| `--text-h3` | 16px | 600 (Semi-Bold) | 24px (1.5) | 0 | Card titles, sub-sections |
| `--text-body` | 14px | 400 (Regular) | 22px (1.57) | 0 | Body text, table data |
| `--text-body-medium` | 14px | 500 (Medium) | 22px (1.57) | 0 | Navigation, buttons |
| `--text-caption` | 12px | 400 (Regular) | 18px (1.5) | 0.02em | Labels, captions, badges |
| `--text-caption-bold` | 12px | 600 (Semi-Bold) | 18px (1.5) | 0.04em | Table headers (uppercase) |
| `--text-tiny` | 10px | 500 (Medium) | 14px (1.4) | 0.04em | Count badges, micro labels |

### 1.1.3 Spacing Scale

| Token | Value | Figma Name | Usage |
|:------|:------|:-----------|:------|
| `--space-2` | 2px | 2 | Micro gaps (icon-to-badge) |
| `--space-4` | 4px | 4 | Tight inner padding |
| `--space-6` | 6px | 6 | Badge padding, tight gaps |
| `--space-8` | 8px / xs | 8 | Icon gaps, compact spacing |
| `--space-12` | 12px | 12 | Nav item padding, small gaps |
| `--space-16` | 16px / sm | 16 | Input padding, nav gaps |
| `--space-20` | 20px | 20 | Table cell padding |
| `--space-24` | 24px / md | 24 | Card padding, section gaps |
| `--space-32` | 32px / lg | 32 | Page padding, major gaps |
| `--space-40` | 40px | 40 | Section spacing |
| `--space-48` | 48px / xl | 48 | Large section spacing |
| `--space-64` | 64px | 64 | Page top/bottom margins |

### 1.1.4 Border Radius

| Token | Value | Usage |
|:------|:------|:------|
| `--radius-xs` | 4px | Badges, tags, small pills |
| `--radius-sm` | 8px | Buttons, inputs, small cards |
| `--radius-md` | 12px | Cards, panels, dropdowns |
| `--radius-lg` | 16px | Sidebar, modals, main panel |
| `--radius-xl` | 24px | Full-page overlays |
| `--radius-full` | 9999px | Pill badges, avatars |

### 1.1.5 Shadows & Elevation

| Token | Value | Usage |
|:------|:------|:------|
| `--shadow-sm` | `0 1px 3px rgba(0, 0, 0, 0.2)` | Subtle lift (inputs focus) |
| `--shadow-md` | `0 2px 8px rgba(0, 0, 0, 0.2)` | Elevated components (dropdowns) |
| `--shadow-lg` | `0 8px 24px rgba(0, 0, 0, 0.3)` | Modals, popovers |
| `--shadow-panel` | `0 0 60px rgba(139, 92, 246, 0.06)` | Main content panel glow |
| `--shadow-card-hover` | `0 4px 20px rgba(0, 0, 0, 0.3)` | Card hover lift |
| `--shadow-focus` | `0 0 0 3px rgba(139, 92, 246, 0.25)` | Focus ring for inputs/buttons |

### 1.1.6 Z-Index Scale

| Token | Value | Usage |
|:------|:------|:------|
| `--z-base` | 0 | Default page content |
| `--z-dropdown` | 100 | Dropdown menus, popovers |
| `--z-sticky` | 200 | Sticky headers, POS totals bar |
| `--z-sidebar` | 300 | Sidebar (on mobile overlay) |
| `--z-overlay` | 400 | Modal backdrop |
| `--z-modal` | 500 | Modal content |
| `--z-toast` | 600 | Toast notifications |
| `--z-tooltip` | 700 | Tooltips |

---

## 1.2 Grid System

### 1.2.1 Layout Grid

| Property | Value |
|:---------|:------|
| Columns | 12 |
| Gutter | 24px |
| Margin (Desktop) | 32px |
| Margin (Tablet) | 24px |
| Margin (Mobile) | 16px |
| Max content width | 1440px (within main panel, sidebar excluded) |

### 1.2.2 Column Spans (Common Patterns)

| Pattern | Columns | Usage |
|:--------|:--------|:------|
| Full width | 12 | Tables, single-panel pages |
| Two-thirds + One-third | 8 + 4 | Dashboard (recent sales + alerts) |
| Half + Half | 6 + 6 | POS (products + cart), two-panel catalog |
| Three-column | 4 + 4 + 4 | Metric cards row |
| Four-column | 3 + 3 + 3 + 3 | Dashboard KPI cards |
| Master-detail | 5 + 7 | Product list + detail |

---

## 1.3 Responsive Strategy

### 1.3.1 Breakpoints

| Name | Min Width | Sidebar | Grid Columns | Key Changes |
|:-----|:----------|:--------|:-------------|:------------|
| **Desktop XL** | 1440px | 260px expanded | 12 | Full layout, all features |
| **Desktop** | 1280px | 260px expanded | 12 | Slightly tighter spacing |
| **Laptop** | 1024px | 72px collapsed (icons only) | 12 → 8 | Cards 2-col, sidebar collapses |
| **Tablet** | 768px | Hidden (hamburger overlay) | 8 → 4 | Stack layouts, hide secondary |
| **Mobile** | 320px | Hidden (hamburger overlay) | 4 | Single column, bottom nav for POS |

### 1.3.2 Sidebar Behavior

| Breakpoint | State | Width | Trigger |
|:-----------|:------|:------|:--------|
| >= 1280px | Expanded (fixed) | 260px | Always visible |
| 1024–1279px | Collapsed (fixed) | 72px | Icon-only; hover to expand |
| < 1024px | Hidden | 0px | Hamburger icon top-left; overlay on open |

### 1.3.3 POS-Specific Responsive

| Breakpoint | Layout |
|:-----------|:-------|
| >= 1024px (Tablet Landscape) | Split: Products (60%) + Cart (40%) side-by-side |
| 768–1023px | Stack: Products full-width, Cart slides up from bottom as sheet |
| < 768px | Single column: Barcode input top, Cart always visible bottom, Products in between |

---

## 1.4 Animation & Transition Specs

### 1.4.1 Easing Curves

| Token | Value | Usage |
|:------|:------|:------|
| `--ease-default` | `cubic-bezier(0.4, 0, 0.2, 1)` | General transitions |
| `--ease-in` | `cubic-bezier(0.4, 0, 1, 1)` | Elements exiting |
| `--ease-out` | `cubic-bezier(0, 0, 0.2, 1)` | Elements entering |
| `--ease-spring` | `cubic-bezier(0.34, 1.56, 0.64, 1)` | Bouncy micro-interactions |

### 1.4.2 Duration Scale

| Token | Value | Usage |
|:------|:------|:------|
| `--duration-instant` | 100ms | Toggle states, checkbox |
| `--duration-fast` | 150ms | Button hover, icon color |
| `--duration-normal` | 200ms | Card hover lift, input focus |
| `--duration-moderate` | 300ms | Sidebar expand/collapse, dropdowns |
| `--duration-slow` | 400ms | Modal open/close, page transitions |
| `--duration-scan-flash` | 600ms | POS barcode scan green flash |

### 1.4.3 Standard Transitions

```css
/* Button hover */
transition: background-color 150ms var(--ease-default), transform 150ms var(--ease-default);

/* Card hover lift */
transition: transform 200ms var(--ease-out), box-shadow 200ms var(--ease-out);

/* Sidebar expand */
transition: width 300ms var(--ease-default);

/* Modal enter */
animation: modalFadeIn 400ms var(--ease-out);

/* Scan flash */
animation: scanFlash 600ms var(--ease-out);
```

---

## 1.5 Iconography

| Property | Value |
|:---------|:------|
| Library | Lucide Icons |
| Default size | 20px |
| Small size | 16px |
| Large size | 24px |
| Stroke width | 1.5px (default), 2px (emphasis) |
| Color (inactive) | `--text-muted` / `rgba(255,255,255,0.6)` |
| Color (active) | `--color-primary` / `#8b5cf6` |
| Color (on button) | `#ffffff` |

### Icon Map per Module

| Module | Icon Name (Lucide) | Usage |
|:-------|:-------------------|:------|
| Dashboard | `LayoutDashboard` | Sidebar nav |
| POS | `ShoppingCart` | Sidebar nav |
| Products | `Package` | Sidebar nav |
| Inventory | `Warehouse` | Sidebar nav |
| Customers | `Users` | Sidebar nav |
| Reports | `BarChart3` | Sidebar nav |
| Purchases | `FileText` | Sidebar nav |
| Suppliers | `Truck` | Sidebar nav |
| Pricing | `Percent` | Sidebar nav |
| Returns | `RotateCcw` | Sidebar nav |
| Expenses | `Receipt` | Sidebar nav |
| Users & Roles | `Shield` | Sidebar nav |
| Integrations | `Plug` | Sidebar nav |
| Audit Log | `History` | Sidebar nav |
| Settings | `Settings` | Sidebar nav |

---

## 1.6 Bilingual Design (English & Arabic RTL)

Every screen is designed for **both English (LTR) and Arabic (RTL)**. The user picks the language (per-user preference); the layout mirrors completely in Arabic. User data is never translated and may be in any script.

### 1.6.1 Mirroring rules

| Element | English (LTR) | Arabic (RTL) |
|:--------|:--------------|:-------------|
| Sidebar | Left edge | Right edge |
| Card / nav accent border (3px) | Left | Right (`border-inline-start`) |
| Text alignment | Start = left | Start = right |
| Breadcrumb chevrons, "View all" arrows, sign-out icon | Point right | Flipped (`flip-rtl`) |
| Select dropdown arrow | Right side | Left side |
| Toggle switch "on" | Thumb moves right | Thumb moves left |
| Icons without direction (search, bell, globe, trash) | — | Not flipped |
| Emails, passwords, URLs, phone numbers | LTR | Still LTR (placeholder hints follow the page direction while empty) |

Implementation: CSS logical properties only (`margin-inline-start`, `padding-inline-end`, `inset-inline-start`, `border-start-end-radius`, `text-align: start`) — never `left`/`right`.

### 1.6.2 Typography & numbers
- Arabic text renders in **IBM Plex Sans Arabic**; Latin text, SKUs and digits stay in Inter.
- **Western digits in both languages** (`1,234.50`) so totals, prices and SKUs read identically on every screen.
- Dates use month names (`Oct 3, 2026` / `3 أكتوبر 2026`) — never all-numeric dates, which are ambiguous.
- Money uses the tenant currency in the user's language (`$1,234.50` / `1,234.50 US$`); percentages via the locale formatter (`+12%`).

### 1.6.3 Copy & layout
- Allow ~30% longer labels in either language; don't fix button/pill widths to English copy.
- Every visible string, placeholder, tooltip and `aria-label` exists in both languages — no hard-coded English.
- Errors and empty states are translated; interpolated values (SKU, store name, quantities) keep their original script.
- Printed receipts are English-only; everything on screen follows the user's language.

---

# PART 2: SHARED COMPONENT LIBRARY

---

## 2.1 App Shell

### 2.1.1 Layout Structure

```
┌─────────────────────────────────────────────────────────────────────────┐
│  TOP BAR (h: 56px)                                                      │
│  [☰ Hamburger] [Store: Downtown ▼]  ···  [🔍 Search] [🔔 3] [👤 JD ▼]│
├──────────────┬──────────────────────────────────────────────────────────┤
│  SIDEBAR     │  MAIN CONTENT AREA                                       │
│  w: 260px    │  ┌────────────────────────────────────────────────────┐  │
│              │  │  PAGE HEADER (h: 64px)                             │  │
│  ┌────────┐  │  │  Title (24px/700) + Breadcrumb + Action Buttons    │  │
│  │ Logo   │  │  ├────────────────────────────────────────────────────┤  │
│  │ 40x40  │  │  │                                                    │  │
│  ├────────┤  │  │  SCROLLABLE CONTENT                                │  │
│  │ Store  │  │  │  padding: 32px                                     │  │
│  │ Picker │  │  │  max-width: 1440px                                 │  │
│  ├────────┤  │  │                                                    │  │
│  │ Nav    │  │  │  [Cards / Tables / Forms / Grids]                  │  │
│  │ Items  │  │  │                                                    │  │
│  │  ...   │  │  │                                                    │  │
│  ├────────┤  │  │                                                    │  │
│  │ Footer │  │  │                                                    │  │
│  │ User   │  │  └────────────────────────────────────────────────────┘  │
│  └────────┘  │                                                          │
└──────────────┴──────────────────────────────────────────────────────────┘
```

### 2.1.2 Top Bar Spec

| Property | Value |
|:---------|:------|
| Height | 56px |
| Background | `--bg-sidebar` / `rgba(20, 20, 30, 0.95)` |
| Border bottom | 1px `--border-default` |
| Padding horizontal | 24px |
| Z-index | `--z-sticky` (200) |
| Position | Fixed top, full width |

**Children (inline-start to inline-end — left to right in English, mirrored in Arabic):**

| Element | Width | Details |
|:--------|:------|:--------|
| Hamburger (< 1024px) | 40x40px | Ghost button, `Menu` icon (24px) |
| Store Switcher | auto (min 180px) | Dropdown: store name + `ChevronDown` (16px). Font: 14px/500. |
| Spacer | flex: 1 | Pushes right items to edge |
| Global Search | 240px (expandable to 400px) | Input with `Search` icon (16px). h: 36px. r: 8px. |
| Language Switcher | auto | Ghost/outlined button, `Globe` icon (16px) + the *other* language's native name ("العربية" / "English"). h: 36px. Also shown top-inline-end on Login/Register. |
| Notification Bell | 40x40px | `Bell` icon (20px). Red dot badge (8x8px) if unread. |
| User Menu | auto | Avatar (32x32px, `--radius-full`) + name (14px/500) + `ChevronDown` (16px). |

### 2.1.3 Sidebar Spec (Expanded — 260px)

| Property | Value |
|:---------|:------|
| Width | 260px |
| Background | `rgba(20, 20, 30, 0.95)` |
| Backdrop-filter | `blur(12px)` |
| Border right | 1px `--border-default` |
| Border radius | 0 (attached to left edge) |
| Padding | 16px 12px |
| Position | Fixed left, full height below top bar |
| Top offset | 56px (below top bar) |
| Z-index | `--z-sidebar` (300) |

**Sidebar Sections:**

| Section | Height | Content |
|:--------|:-------|:--------|
| Logo | 48px | 40x40 icon + "PMS" text (18px/600). Padding-bottom: 8px. |
| Store badge | 40px | Current store name. 12px/400 muted. Border-bottom: 1px `--border-default`. |
| Nav group: Main | auto | Dashboard, POS, Products, Inventory, Customers, Reports |
| Nav group: Operations | auto | Purchases, Suppliers. Label "OPERATIONS" (10px/600, muted, uppercase). |
| Nav group: Commerce | auto | Pricing & Promotions, Returns. Label "COMMERCE". |
| Nav group: Finance | auto | Expenses. Label "FINANCE". Admin only. |
| Nav group: Admin | auto | Users & Roles, Integrations, Audit Log. Label "ADMIN". |
| Spacer | flex: 1 | Pushes footer down |
| Settings link | 44px | Settings nav item, border-top: 1px `--border-default`. |
| User footer | 56px | Avatar (32px) + name (14px/500) + role badge (caption). `LogOut` icon right. |

**Nav Item Spec:**

| State | Background | Text | Left Accent | Icon |
|:------|:-----------|:-----|:------------|:-----|
| Default | transparent | `--text-secondary` | none | `--text-muted` (20px) |
| Hover | `rgba(255,255,255,0.04)` | `--text-primary` | none | `--text-secondary` |
| Active | `--color-primary-subtle` | `--text-primary` | 3px `--color-primary` | `--color-primary` |
| Disabled | transparent | `--text-disabled` | none | `--text-disabled` |

| Property | Value |
|:---------|:------|
| Height | 44px |
| Padding | 12px 16px |
| Border radius | 10px |
| Gap (icon to label) | 12px |
| Font | 14px / 500 |
| Badge (count) | Right-aligned. Min-width 20px. Height 20px. `--radius-full`. Font 10px/600. BG: `--color-primary`. |
| Transition | `background-color 150ms var(--ease-default)` |

### 2.1.4 Sidebar Spec (Collapsed — 72px)

| Property | Value |
|:---------|:------|
| Width | 72px |
| Icons only | Centered, 20px, tooltip on hover |
| Nav item | 44x44px, centered icon |
| Logo | Icon only (40x40px), centered |
| Store badge | Hidden |
| Group labels | Hidden |
| User footer | Avatar only (32px), centered |
| Tooltip | Appears on hover, right side. 200ms delay. `--bg-tooltip`. |

### 2.1.5 Page Header Spec

| Property | Value |
|:---------|:------|
| Height | auto (min 64px) |
| Padding | 0 0 24px 0 |
| Border bottom | 1px `--border-default` (optional) |
| Margin bottom | 24px |

**Children:**

| Element | Spec |
|:--------|:-----|
| Breadcrumb | 12px/400 muted. Separator: `ChevronRight` (12px). Links: `--text-muted`, hover: `--text-primary`. |
| Page title | 24px/700 `--text-primary`. Margin-top: 4px. |
| Page subtitle (optional) | 14px/400 `--text-secondary`. Margin-top: 4px. |
| Action buttons | Right-aligned. Gap: 12px. Primary + Secondary buttons. |

---

## 2.2 Buttons

### 2.2.1 Button Variants

| Variant | Background | Border | Text Color | Icon Color |
|:--------|:-----------|:-------|:-----------|:-----------|
| **Primary** | `#8b5cf6` | none | `#ffffff` | `#ffffff` |
| **Primary Hover** | `#7c3aed` | none | `#ffffff` | `#ffffff` |
| **Primary Active** | `#6d28d9` | none | `#ffffff` | `#ffffff` |
| **Secondary** | `transparent` | 1px `rgba(255,255,255,0.2)` | `#ffffff` | `--text-secondary` |
| **Secondary Hover** | `rgba(255,255,255,0.06)` | 1px `rgba(255,255,255,0.3)` | `#ffffff` | `--text-primary` |
| **Ghost** | `transparent` | none | `--text-secondary` | `--text-muted` |
| **Ghost Hover** | `rgba(255,255,255,0.06)` | none | `--text-primary` | `--text-primary` |
| **Danger** | `#ef4444` | none | `#ffffff` | `#ffffff` |
| **Danger Hover** | `#dc2626` | none | `#ffffff` | `#ffffff` |
| **Danger Ghost** | `transparent` | none | `#ef4444` | `#ef4444` |
| **Success** | `#22c55e` | none | `#ffffff` | `#ffffff` |
| **Disabled** | `rgba(255,255,255,0.06)` | none | `--text-disabled` | `--text-disabled` |

### 2.2.2 Button Sizes

| Size | Height | Padding H | Font | Icon Size | Border Radius | Usage |
|:-----|:-------|:----------|:-----|:----------|:--------------|:------|
| **XS** | 28px | 8px | 12px/500 | 14px | 6px | Table inline actions |
| **SM** | 32px | 12px | 13px/500 | 16px | 8px | Compact controls |
| **MD** | 40px | 16px | 14px/500 | 18px | 8px | Standard (default) |
| **LG** | 48px | 20px | 14px/600 | 20px | 8px | Page-level actions |
| **XL (POS)** | 56px | 24px | 16px/600 | 24px | 12px | POS payment buttons |
| **POS Pay** | 64px | 32px | 18px/700 | 24px | 12px | Pay Now button (widest) |

### 2.2.3 Button States

| State | Transform | Shadow | Opacity | Cursor |
|:------|:----------|:-------|:--------|:-------|
| Default | none | none | 1 | pointer |
| Hover | none | none | 1 | pointer |
| Active/Pressed | `scale(0.98)` | none | 1 | pointer |
| Focus-visible | none | `--shadow-focus` | 1 | pointer |
| Loading | none | none | 0.8 | wait |
| Disabled | none | none | 0.5 | not-allowed |

**Loading state:** Replace icon/label with 16px spinner (white, 1.5px stroke, rotating animation 800ms linear infinite). Keep button width stable (`min-width` set to prevent layout shift).

### 2.2.4 Icon Button (Square)

| Size | Dimensions | Icon Size | Radius | Usage |
|:-----|:-----------|:----------|:-------|:------|
| SM | 32x32px | 16px | 8px | Table row actions |
| MD | 40x40px | 20px | 8px | Toolbar actions |
| LG | 48x48px | 24px | 12px | POS cart item actions |

---

## 2.3 Input Fields & Forms

### 2.3.1 Text Input Spec

| Property | Value |
|:---------|:------|
| Height | 40px |
| Padding | 0 12px (icon: 0 12px 0 40px) |
| Background | `--bg-input` |
| Border | 1px `--border-default` |
| Border radius | 8px (`--radius-sm`) |
| Font | 14px/400 `--text-primary` |
| Placeholder | 14px/400 `--text-muted` |

**States:**

| State | Border | Shadow | Background |
|:------|:-------|:-------|:-----------|
| Default | 1px `--border-default` | none | `--bg-input` |
| Hover | 1px `--border-hover` | none | `--bg-input` |
| Focus | 1px `--color-primary` | `--shadow-focus` | `--bg-input` |
| Error | 1px `--color-error` | `0 0 0 3px rgba(239,68,68,0.25)` | `--bg-input` |
| Disabled | 1px `--border-default` | none | `rgba(255,255,255,0.02)` |

**Label:** Above input. 12px/400 `--text-muted`. Margin-bottom: 6px.
**Helper text:** Below input. 12px/400 `--text-muted`. Margin-top: 4px.
**Error text:** Below input. 12px/400 `--color-error`. Margin-top: 4px. Replaces helper.
**Required indicator:** Red asterisk (*) after label.
**Character count:** Right-aligned below input. 12px/400 `--text-muted`.

### 2.3.2 Input Variants

| Variant | Spec |
|:--------|:-----|
| **Search Input** | Left icon `Search` (16px, muted). Clear button right `X` (16px) when has value. |
| **POS Barcode Input** | Height: 56px. Font: 18px/500. Left icon `ScanLine` (24px). Auto-focus on page load. |
| **Number Input** | Right side: up/down arrows (stepper). Or POS: `-` and `+` buttons flanking value. |
| **Password Input** | Right icon toggle `Eye` / `EyeOff` (16px). |
| **Textarea** | Min-height: 100px. Padding: 12px. Resize: vertical. |
| **Date Picker** | Right icon `Calendar` (16px). Opens calendar popover below. |

### 2.3.3 Select / Dropdown

| Property | Value |
|:---------|:------|
| Trigger | Same as text input + `ChevronDown` (16px) right |
| Dropdown panel | BG: `--bg-dropdown`. Border: 1px `--border-default`. Radius: 12px. Shadow: `--shadow-lg`. Max-height: 280px. Overflow: scroll. |
| Option | Height: 40px. Padding: 0 16px. Font: 14px/400. |
| Option hover | BG: `rgba(255,255,255,0.06)` |
| Option selected | BG: `--color-primary-subtle`. Text: `--color-primary`. Check icon right. |
| Group label | 12px/600 uppercase muted. Padding: 8px 16px. Non-interactive. |

### 2.3.4 Checkbox

| Property | Value |
|:---------|:------|
| Size | 18x18px |
| Border | 2px `rgba(255,255,255,0.3)` |
| Radius | 4px |
| Checked BG | `--color-primary` |
| Checked icon | `Check` (12px, white, 2px stroke) |
| Indeterminate | `Minus` (12px, white) |
| Label gap | 8px |
| Label font | 14px/400 `--text-primary` |

### 2.3.5 Radio Button

| Property | Value |
|:---------|:------|
| Size | 18x18px |
| Border | 2px `rgba(255,255,255,0.3)` |
| Radius | `--radius-full` |
| Selected | Border: 2px `--color-primary`. Inner dot: 8px `--color-primary`. |
| Label gap | 8px |

### 2.3.6 Toggle Switch

| Property | Value |
|:---------|:------|
| Track size | 44x24px |
| Track off BG | `rgba(255,255,255,0.15)` |
| Track on BG | `--color-primary` |
| Thumb size | 20x20px |
| Thumb color | `#ffffff` |
| Thumb offset | 2px from edge |
| Radius | `--radius-full` |
| Transition | 200ms `--ease-default` |
| Label gap | 12px |

---

## 2.4 Cards

### 2.4.1 Base Card

| Property | Value |
|:---------|:------|
| Background | `--bg-card` / `rgba(35, 35, 50, 0.8)` |
| Border | 1px `--border-default` |
| Border radius | 12px (`--radius-md`) |
| Padding | 24px |
| Shadow | none (default), `--shadow-panel` (main panels) |

**States:**

| State | Transform | Shadow | Border |
|:------|:----------|:-------|:-------|
| Default | none | none | `--border-default` |
| Hover (interactive) | `translateY(-2px)` | `--shadow-card-hover` | `--border-hover` |
| Selected | none | none | 1px `--color-primary` |
| Disabled | none | none | `--border-default`, opacity: 0.5 |

### 2.4.2 Metric Card (Dashboard KPI)

```
┌──────────────────────────────┐
│ ┌──┐                    ↗ +12% │  ← Trend badge (top-right)
│ │🔵│  Label (12px muted)       │
│ └──┘                           │
│ $24,580  (24px/700 primary)    │  ← Value
│ vs $21,200 last period (12px)  │  ← Comparison (muted)
└──────────────────────────────┘
```

| Element | Spec |
|:--------|:-----|
| Container | Base card + 3px left accent border |
| Icon container | 40x40px. Radius: 10px. BG: accent color at 12% opacity. Icon: 20px, accent color. |
| Label | 12px/400 `--text-muted`. Margin-top: 12px. |
| Value | 24px/700 `--text-primary`. Margin-top: 4px. |
| Trend badge | Pill. 12px/500. BG: success-subtle or error-subtle. Text: success or error. `TrendingUp` or `TrendingDown` icon (12px). |
| Comparison | 12px/400 `--text-muted`. Margin-top: 4px. |
| Accent colors | Revenue: Teal. Transactions: Orange. AOV: Blue. Returns: Pink. |
| Min width | 240px |
| Gap between cards | 24px |

### 2.4.3 Accent Card Variants

| Accent | Left Border Color | Icon BG | Usage |
|:-------|:------------------|:--------|:------|
| Teal | `#14b8a6` | `rgba(20, 184, 166, 0.12)` | Revenue, loyalty |
| Green | `#22c55e` | `rgba(34, 197, 94, 0.12)` | Completed, in-stock |
| Orange | `#f97316` | `rgba(249, 115, 22, 0.12)` | Expenses, transactions |
| Blue | `#3b82f6` | `rgba(59, 130, 246, 0.12)` | Info, reports |
| Yellow | `#eab308` | `rgba(234, 179, 8, 0.12)` | Pending, warnings |
| Pink | `#ec4899` | `rgba(236, 72, 153, 0.12)` | Returns, promotions |
| Purple | `#8b5cf6` | `rgba(139, 92, 246, 0.12)` | Primary, featured |

---

## 2.5 Data Tables

### 2.5.1 Table Container

| Property | Value |
|:---------|:------|
| Background | `--bg-card` |
| Border | 1px `--border-default` |
| Border radius | 12px |
| Overflow | hidden (for radius) + scroll-x on mobile |

### 2.5.2 Table Header

| Property | Value |
|:---------|:------|
| Height | 44px |
| Background | `rgba(255, 255, 255, 0.02)` |
| Font | 12px/600 uppercase `--text-muted` |
| Letter spacing | 0.04em |
| Padding cell | 12px 20px |
| Border bottom | 1px `--border-default` |
| Sticky | `position: sticky; top: 0; z-index: 10` |
| Sort icon | `ArrowUpDown` (14px) muted. Active: `ArrowUp` or `ArrowDown`, primary. |

### 2.5.3 Table Row

| Property | Value |
|:---------|:------|
| Height | 52px (standard) / 44px (compact) / 64px (with thumbnail) |
| Font | 14px/400 `--text-primary` |
| Padding cell | 12px 20px |
| Border bottom | 1px `--border-default` |

**States:**

| State | Background | Border |
|:------|:-----------|:-------|
| Default | transparent | bottom 1px `--border-default` |
| Hover | `rgba(255, 255, 255, 0.03)` | bottom 1px `--border-default` |
| Selected | `--color-primary-subtle` | bottom 1px `--border-default` |
| Danger row | `--color-error-subtle` | bottom 1px `--border-default` |

### 2.5.4 Table Toolbar

```
┌─────────────────────────────────────────────────────────────────────┐
│ [🔍 Search...  ]  [Category ▼]  [Status ▼]  [Date ▼]    [+ Add]  │
└─────────────────────────────────────────────────────────────────────┘
```

| Property | Value |
|:---------|:------|
| Height | 56px |
| Padding | 0 20px |
| Gap | 12px |
| Background | transparent (inside card, above table) |
| Border bottom | 1px `--border-default` |
| Search | Width: 240px. Height: 36px. |
| Filters | Select dropdowns. Height: 36px. |
| Actions | Right-aligned. Primary/Secondary buttons. |

### 2.5.5 Bulk Action Bar

Appears when 1+ rows are selected. Slides down from top of table.

| Property | Value |
|:---------|:------|
| Height | 48px |
| Background | `--color-primary` |
| Border radius | 8px |
| Margin | 8px 20px |
| Font | 14px/500 white |
| Content | "X selected" + action buttons (ghost white) + "Clear selection" |
| Animation | Slide down 200ms `--ease-out` |

### 2.5.6 Pagination

```
┌──────────────────────────────────────────────────────────────────────┐
│ Showing 1-20 of 342 items    [Rows: 20 ▼]   [◁] [1] [2] [3] [▷]  │
└──────────────────────────────────────────────────────────────────────┘
```

| Property | Value |
|:---------|:------|
| Height | 52px |
| Padding | 0 20px |
| Font | 13px/400 `--text-muted` |
| Page button | 32x32px. Radius: 8px. Font: 13px/500. |
| Active page | BG: `--color-primary`. Text: white. |
| Inactive page | BG: transparent. Text: `--text-muted`. Hover: `rgba(255,255,255,0.06)`. |
| Arrows | Ghost icon buttons, 32x32px. `ChevronLeft` / `ChevronRight`. |

### 2.5.7 Empty State

```
┌────────────────────────────────────┐
│                                    │
│         📦 (48px, muted)           │
│                                    │
│    No products found               │
│    (16px/500 text-primary)         │
│                                    │
│    Try adjusting your filters      │
│    (14px/400 text-muted)           │
│                                    │
│    [+ Add Product]  (primary btn)  │
│                                    │
└────────────────────────────────────┘
```

| Property | Value |
|:---------|:------|
| Min height | 300px |
| Alignment | Centered vertically and horizontally |
| Icon | 48px, `--text-muted` |
| Title | 16px/500 `--text-primary`. Margin-top: 16px. |
| Description | 14px/400 `--text-muted`. Margin-top: 8px. Max-width: 320px. |
| CTA button | Primary MD. Margin-top: 24px. |

### 2.5.8 Loading Skeleton

| Element | Skeleton |
|:--------|:---------|
| Table row | 5 rectangular pulses per row, matching column widths. Height: 14px. Radius: 4px. |
| Skeleton color | `rgba(255, 255, 255, 0.06)` pulsing to `rgba(255, 255, 255, 0.1)` |
| Animation | `pulse 1.5s ease-in-out infinite` |
| Rows shown | 5 skeleton rows |

---

## 2.6 Modals

### 2.6.1 Modal Overlay

| Property | Value |
|:---------|:------|
| Background | `--bg-overlay` / `rgba(0, 0, 0, 0.6)` |
| Backdrop-filter | `blur(4px)` |
| Z-index | `--z-overlay` (400) |
| Click to close | Yes (configurable) |
| Animation | Fade in 300ms `--ease-out` |

### 2.6.2 Modal Panel

| Size | Max Width | Usage |
|:-----|:----------|:------|
| Small | 400px | Confirmation dialogs |
| Medium | 480px | Forms (create/edit) |
| Large | 600px | Detail views, complex forms |
| XL | 800px | Variant matrix, complex editors |
| Full | 100vw - 64px | POS payment flow |

| Property | Value |
|:---------|:------|
| Background | `--bg-card` |
| Border | 1px `--border-default` |
| Border radius | 16px (`--radius-lg`) |
| Shadow | `--shadow-lg` |
| Z-index | `--z-modal` (500) |
| Position | Centered (vertically + horizontally) |
| Max height | 90vh |
| Overflow | Auto-scroll body |
| Animation | Scale from 0.95 + fade in, 400ms `--ease-out` |

### 2.6.3 Modal Anatomy

```
┌────────────────────────────────────────┐
│  HEADER (h: 56px)                  [✕] │  ← 20px close icon, ghost hover
│  Title (18px/600)                      │
│  Subtitle (13px/400 muted, optional)   │
├────────────────────────────────────────┤
│                                        │
│  BODY (padding: 24px)                  │
│  Scrollable if content overflows       │
│  max-height: calc(90vh - 56px - 68px)  │
│                                        │
├────────────────────────────────────────┤
│  FOOTER (h: 68px, padding: 16px 24px) │
│              [Cancel]  [Confirm]       │  ← Right-aligned, 12px gap
└────────────────────────────────────────┘
```

### 2.6.4 Confirmation Dialog

| Element | Spec |
|:--------|:-----|
| Icon | 48px centered. Color: context (danger=red, warning=yellow, info=blue). |
| Title | 18px/600 centered. "Are you sure?" |
| Message | 14px/400 `--text-secondary`. Centered. Max-width: 320px. |
| Actions | "Cancel" (secondary) + "Confirm" (danger or primary). Full-width on mobile. |

---

## 2.7 Badges & Pills

### 2.7.1 Status Badge

| Variant | Background | Text | Dot |
|:--------|:-----------|:-----|:----|
| Success | `--color-success-subtle` | `--color-success` | 6px green dot |
| Warning | `--color-warning-subtle` | `--color-warning` | 6px yellow dot |
| Error | `--color-error-subtle` | `--color-error` | 6px red dot |
| Info | `--color-info-subtle` | `--color-info` | 6px blue dot |
| Neutral | `rgba(255,255,255,0.08)` | `--text-muted` | none |
| Primary | `--color-primary-subtle` | `--color-primary` | 6px purple dot |

| Property | Value |
|:---------|:------|
| Height | 24px |
| Padding | 4px 10px (with dot: 4px 10px 4px 8px) |
| Font | 12px/500 |
| Radius | `--radius-full` |
| Dot | 6x6px circle, 6px gap to text |

### 2.7.2 Count Badge (Nav)

| Property | Value |
|:---------|:------|
| Min-width | 20px |
| Height | 20px |
| Padding | 0 6px |
| Font | 10px/600 white |
| Background | `--color-primary` (or `--color-error` for alerts) |
| Radius | `--radius-full` |
| Position | Right-aligned in nav item |

### 2.7.3 Notification Dot

| Property | Value |
|:---------|:------|
| Size | 8x8px |
| Background | `--color-error` |
| Radius | `--radius-full` |
| Position | Top-right of parent icon, offset -2px -2px |
| Border | 2px `--bg-sidebar` (creates outline) |

---

## 2.8 Toast Notifications

### 2.8.1 Toast Spec

```
┌─────────────────────────────────────┐
│ [✓]  Product saved successfully  [✕]│
└─────────────────────────────────────┘
```

| Property | Value |
|:---------|:------|
| Position | Bottom-right, 24px from edges |
| Width | 360px (max), auto-fit content |
| Padding | 12px 16px |
| Background | `--bg-card` |
| Border | 1px `--border-default` |
| Border-left | 3px accent (success/error/warning/info) |
| Radius | 12px |
| Shadow | `--shadow-lg` |
| Z-index | `--z-toast` (600) |
| Font | 14px/400 `--text-primary` |
| Icon | 20px, color matches variant |
| Close | `X` icon (16px), ghost, `--text-muted` |
| Auto-dismiss | 5s (success/info), 8s (warning), persistent (error) |
| Stack | Multiple toasts stack upward, 8px gap |

**Animation:**
- Enter: Slide in from right + fade, 300ms `--ease-out`
- Exit: Slide out right + fade, 200ms `--ease-in`

---

## 2.9 Tabs

### 2.9.1 Tab Bar

| Property | Value |
|:---------|:------|
| Height | 44px |
| Border bottom | 1px `--border-default` |
| Gap | 0 (tabs are adjacent) |

### 2.9.2 Tab Item

| State | Font | Color | Border-bottom | Background |
|:------|:-----|:------|:---------------|:-----------|
| Default | 14px/500 | `--text-muted` | none | transparent |
| Hover | 14px/500 | `--text-primary` | none | `rgba(255,255,255,0.04)` |
| Active | 14px/500 | `--color-primary` | 2px `--color-primary` | transparent |
| Disabled | 14px/500 | `--text-disabled` | none | transparent |

| Property | Value |
|:---------|:------|
| Padding | 12px 20px |
| Transition | `color 150ms, border-color 150ms` |
| Active indicator animation | Slide to active tab, 200ms `--ease-default` |

---

## 2.10 Tooltip

| Property | Value |
|:---------|:------|
| Background | `--bg-tooltip` / `rgba(50, 50, 70, 0.95)` |
| Border | 1px `rgba(255,255,255,0.1)` |
| Radius | 8px |
| Padding | 6px 12px |
| Font | 12px/400 `--text-primary` |
| Shadow | `--shadow-md` |
| Z-index | `--z-tooltip` (700) |
| Max width | 240px |
| Delay | 200ms show, 0ms hide |
| Arrow | 6px triangle, same bg color |
| Animation | Fade + scale from 0.95, 150ms `--ease-out` |

---

## 2.11 Skeleton Loaders

| Component | Skeleton Pattern |
|:----------|:----------------|
| Metric card | Rectangle (w: 100%, h: 80px, r: 12px) |
| Table row | 5 horizontal bars (h: 14px, r: 4px) at varying widths |
| Card title | Bar (w: 60%, h: 16px, r: 4px) |
| Card body | 3 bars (w: 100%/80%/90%, h: 14px, r: 4px, gap: 8px) |
| Avatar | Circle (32px) |
| Chart | Rectangle (w: 100%, h: 200px, r: 8px) |

**Pulse animation:**
```css
@keyframes skeleton-pulse {
  0%, 100% { opacity: 0.4; }
  50% { opacity: 0.8; }
}
/* Duration: 1.5s, ease-in-out, infinite */
```

---

# PART 3: SCREEN-BY-SCREEN SPECIFICATIONS

---

## 3.1 Login / Authentication

### 3.1.1 Layout

```
┌─────────────────────────────────────────────────────────────────┐
│                      FULL VIEWPORT                              │
│                      BG: #0a0a0f                                │
│                                                                 │
│                                                                 │
│              ┌──────────────────────────┐                       │
│              │  LOGIN CARD (420px)       │                       │
│              │  BG: --bg-card            │                       │
│              │  Radius: 16px             │                       │
│              │  Padding: 40px            │                       │
│              │                           │                       │
│              │  [Logo 48x48] PMS         │  ← Centered          │
│              │  "Welcome back" (24/700)  │                       │
│              │  "Sign in to..." (14/400) │                       │
│              │                           │                       │
│              │  ┌─────────────────────┐  │                       │
│              │  │ Email               │  │  ← Input (40px h)    │
│              │  └─────────────────────┘  │                       │
│              │  ┌─────────────────────┐  │                       │
│              │  │ Password        👁   │  │  ← Input w/ toggle   │
│              │  └─────────────────────┘  │                       │
│              │                           │                       │
│              │  [☐ Remember me]  Forgot? │  ← Checkbox + link    │
│              │                           │                       │
│              │  [     Sign In     ]      │  ← Primary LG, 100%  │
│              │                           │                       │
│              │  ─── or continue with ─── │  ← Divider            │
│              │                           │                       │
│              │  [SSO / Microsoft 365]    │  ← Secondary, 100%   │
│              │                           │                       │
│              └──────────────────────────┘                       │
│                                                                 │
│              v1.0  |  © 2026 PMS          ← Footer (12px muted) │
└─────────────────────────────────────────────────────────────────┘
```

### 3.1.2 Measurements

| Element | Spec |
|:--------|:-----|
| Card width | 420px |
| Card padding | 40px |
| Card radius | 16px |
| Logo | 48x48px, centered |
| App name | 20px/600 `--text-primary`, 8px below logo |
| Title "Welcome back" | 24px/700. 24px margin-top. |
| Subtitle | 14px/400 `--text-secondary`. 8px margin-top. |
| Input fields | Full width. 40px height. 16px gap between fields. 24px margin-top from subtitle. |
| Remember me row | 14px/400. Margin-top: 16px. Checkbox left, "Forgot?" link right (`--color-primary`). |
| Sign In button | Primary LG. Full width. Margin-top: 24px. |
| Divider | 1px `--border-default`. Text "or continue with" 12px muted, centered. Margin: 24px 0. |
| SSO button | Secondary LG. Full width. Microsoft icon (20px) left of label. |
| Footer | 12px/400 `--text-muted`. Centered. Margin-top: 32px below card. |

### 3.1.3 States

| State | Behavior |
|:------|:---------|
| Default | Email field auto-focused |
| Validation | Real-time: email format, password min length. Red border + error text below field. |
| Loading | "Sign In" shows spinner. Inputs disabled. |
| Error (wrong credentials) | Toast error top-center. Shake animation on card (300ms). |
| Success | Brief green flash overlay on card. Redirect to Dashboard. |
| Forgot Password | Navigate to separate page with email input + "Send Reset Link" button. |

### 3.1.4 Responsive

| Breakpoint | Change |
|:-----------|:-------|
| < 480px | Card full width, padding: 24px, margin: 16px |
| >= 480px | Card 420px, centered |

### 3.1.5 Accessibility

- Tab order: Email → Password → Remember Me → Forgot Password → Sign In → SSO
- Enter key submits form from any field
- Error messages linked via `aria-describedby`
- Focus trap within login card

---

## 3.2 Dashboard (Manager Home)

### 3.2.1 Layout

```
┌──────────┬────────────────────────────────────────────────────────────┐
│ SIDEBAR  │  TOP BAR (56px)                                           │
│ (260px)  ├────────────────────────────────────────────────────────────┤
│          │  PAGE HEADER                                               │
│          │  "Dashboard" (24/700)                                      │
│          │  [Today ▼] [This Week] [This Month]   [Export ↓]         │
│          ├────────────────────────────────────────────────────────────┤
│          │                                                            │
│          │  KPI CARDS (4-col grid, gap: 24px)                        │
│          │  ┌──────────┐ ┌──────────┐ ┌──────────┐ ┌──────────┐    │
│          │  │ Revenue  │ │ Orders   │ │ Avg.     │ │ Returns  │    │
│          │  │ $24,580  │ │ 156      │ │ Ticket   │ │ 8        │    │
│          │  │ +12%     │ │ +5%      │ │ $157     │ │ -3%      │    │
│          │  │ Teal     │ │ Orange   │ │ Blue     │ │ Pink     │    │
│          │  └──────────┘ └──────────┘ └──────────┘ └──────────┘    │
│          │                                                            │
│          │  2-COLUMN LAYOUT (gap: 24px)                              │
│          │  ┌─────────────────────────┬──────────────────────────┐   │
│          │  │  SALES CHART (60%)      │  LOW STOCK ALERTS (40%) │   │
│          │  │  Line/Bar chart         │  Alert list              │   │
│          │  │  h: 320px               │  h: 320px               │   │
│          │  │  Period comparison       │  [Product] [SKU] [Qty]  │   │
│          │  └─────────────────────────┴──────────────────────────┘   │
│          │                                                            │
│          │  2-COLUMN LAYOUT (gap: 24px)                              │
│          │  ┌─────────────────────────┬──────────────────────────┐   │
│          │  │  RECENT SALES (60%)     │  PAYMENT MIX (40%)      │   │
│          │  │  Compact table (10 rows) │  Donut chart             │   │
│          │  │  OrderID, Time, Amount   │  Cash / Card / Wallet   │   │
│          │  │  [View all →]            │  + legend               │   │
│          │  └─────────────────────────┴──────────────────────────┘   │
│          │                                                            │
│          │  TOP PRODUCTS (full-width card)                            │
│          │  ┌──────────────────────────────────────────────────────┐ │
│          │  │  [Product] [SKU] [Qty Sold] [Revenue] [Margin %]   │ │
│          │  │  5 rows, compact. [View all →]                      │ │
│          │  └──────────────────────────────────────────────────────┘ │
│          │                                                            │
└──────────┴────────────────────────────────────────────────────────────┘
```

### 3.2.2 KPI Card Grid

| Property | Value |
|:---------|:------|
| Grid | 4 columns |
| Gap | 24px |
| Card min-width | 220px |
| Responsive | 2-col at 1024px, 1-col at 768px |

**KPI Cards:**

| Card | Accent | Icon (Lucide) | Label | Example Value |
|:-----|:-------|:--------------|:------|:--------------|
| Revenue | Teal | `DollarSign` | Today's Revenue | $24,580 |
| Orders | Orange | `ShoppingBag` | Transactions | 156 |
| Avg. Ticket | Blue | `TrendingUp` | Avg. Order Value | $157.56 |
| Returns | Pink | `RotateCcw` | Returns Today | 8 |

### 3.2.3 Sales Chart Card

| Property | Value |
|:---------|:------|
| Card | Base card, full width within 60% column |
| Chart type | Area chart (filled line) with comparison period (dashed) |
| Height | 320px total (chart area: ~240px) |
| Title | "Sales Trend" (16px/600) |
| Subtitle | Period label (12px/400 muted) |
| Colors | Current: `--color-primary` fill with gradient. Previous: `--text-muted` dashed. |
| X-axis | Time labels (12px muted). Day/Hour based on range. |
| Y-axis | Amount labels (12px muted). Auto-scaled. |
| Tooltip | Hover: vertical line + circle marker + tooltip card (value, date). |
| Legend | Bottom. 12px/400. Color dot + label. |

### 3.2.4 Low Stock Alerts Card

| Property | Value |
|:---------|:------|
| Card | Base card with 3px yellow left accent |
| Title | "Low Stock Alerts" (16px/600) + count badge (error) |
| Height | 320px, scrollable if more items |
| Item row height | 48px |
| Columns | Product name + SKU (left), Qty on hand (right, warning/error badge) |
| Row click | Navigate to Inventory filtered to that product |
| Empty state | "All stock levels healthy" + success icon |

### 3.2.5 Recent Sales Table

| Property | Value |
|:---------|:------|
| Card | Base card, compact table |
| Rows | 10 rows max, no pagination (dashboard summary) |
| Columns | Time (12px muted) / Order ID / Items / Total / Status badge |
| Row height | 44px (compact) |
| "View all" | Ghost button link at bottom right. Navigates to Reports. |

### 3.2.6 Payment Mix Chart

| Property | Value |
|:---------|:------|
| Card | Base card |
| Chart | Donut chart, 200px diameter |
| Colors | Cash: `--accent-green`. Card: `--accent-blue`. Wallet: `--accent-orange`. |
| Center text | Total count (24px/700) |
| Legend | Below donut. Color dot + label + percentage. 12px/400. |

### 3.2.7 Date Range Selector

| Property | Value |
|:---------|:------|
| Type | Segmented control / pill tabs |
| Options | Today / This Week / This Month / Custom |
| Height | 36px |
| Pill BG active | `--color-primary` |
| Pill BG inactive | transparent, border 1px `--border-default` |
| Font | 13px/500 |
| Custom | Opens date range picker popover |

### 3.2.8 Responsive Behavior

| Breakpoint | Layout Change |
|:-----------|:--------------|
| >= 1280px | 4-col KPI, 2-col content |
| 1024–1279px | 2-col KPI (2 rows), 2-col content |
| 768–1023px | 2-col KPI, 1-col content (stacked) |
| < 768px | 1-col KPI, 1-col content |

### 3.2.9 Data States

| Region | Loading | Empty | Error |
|:-------|:--------|:------|:------|
| KPI cards | 4 skeleton cards (pulse) | Show $0 with muted "No data" | Retry icon + "Failed to load" |
| Charts | Chart skeleton (rectangle pulse) | "No sales data for this period" | Retry button |
| Tables | 5 skeleton rows | Empty state with icon | Retry button |

### 3.2.10 Keyboard & Accessibility

- Date range selector: Arrow keys to switch, Enter to select
- Table rows: Arrow keys to navigate, Enter to view detail
- KPI cards: Not interactive (display only), `role="status"`, `aria-label` for screen readers
- Charts: `aria-label` summary (e.g., "Sales trend chart showing $24,580 revenue today, up 12%")

---

## 3.3 POS Checkout (Cashier Primary)

### 3.3.1 Layout

```
┌─────────────────────────────────────────────────────────────────────────┐
│  POS TOP BAR (h: 56px)                                                  │
│  [≡ Menu]  [Downtown Store ▼]  [🔍 Barcode / SKU... (auto-focus)]     │
│                                              [Clock] [Cashier: JD] [🔙]│
├──────────────────────────────────────┬──────────────────────────────────┤
│  PRODUCTS AREA (60%, w: ~780px)      │  CART PANEL (40%, w: ~520px)     │
│                                      │  BG: --bg-card                   │
│  ┌────────────────────────────────┐  │  ┌────────────────────────────┐ │
│  │ Category tabs (scrollable)     │  │  │ CUSTOMER (optional)        │ │
│  │ [All] [Tops] [Bottoms] [Acc]  │  │  │ [+ Add Customer] or        │ │
│  └────────────────────────────────┘  │  │ [👤 John Doe - Gold ★]    │ │
│                                      │  ├────────────────────────────┤ │
│  ┌──────┐ ┌──────┐ ┌──────┐ ┌────┐ │  │ CART ITEMS (scrollable)    │ │
│  │ img  │ │ img  │ │ img  │ │ img│ │  │                            │ │
│  │ Name │ │ Name │ │ Name │ │Name│ │  │ ┌──────────────────────┐   │ │
│  │ $45  │ │ $60  │ │ $25  │ │$80 │ │  │ │ T-Shirt Blue M       │   │ │
│  │ 3var │ │ 2var │ │ 1var │ │4var│ │  │ │ SKU: TSH-BLU-M       │   │ │
│  └──────┘ └──────┘ └──────┘ └────┘ │  │ │ [-] 2 [+]    $90.00  │   │ │
│  ┌──────┐ ┌──────┐ ┌──────┐ ┌────┐ │  │ │             [🗑]      │   │ │
│  │ img  │ │ img  │ │ img  │ │ img│ │  │ └──────────────────────┘   │ │
│  │ Name │ │ Name │ │ Name │ │Name│ │  │ ┌──────────────────────┐   │ │
│  │ $35  │ │ $90  │ │ $55  │ │$40 │ │  │ │ Jeans Black 32       │   │ │
│  └──────┘ └──────┘ └──────┘ └────┘ │  │ │ SKU: JNS-BLK-32      │   │ │
│                                      │  │ │ [-] 1 [+]    $60.00  │   │ │
│  ... (scrollable grid)               │  │ └──────────────────────┘   │ │
│                                      │  │                            │ │
│                                      │  ├────────────────────────────┤ │
│                                      │  │ PROMO / DISCOUNT           │ │
│                                      │  │ [Enter promo code...] [✓]  │ │
│                                      │  │ [Quick: 5% | 10% | 15%]   │ │
│                                      │  ├────────────────────────────┤ │
│                                      │  │ TOTALS (fixed bottom)      │ │
│                                      │  │ Subtotal:        $150.00   │ │
│                                      │  │ Discount (10%):   -$15.00  │ │
│                                      │  │ Tax (8%):          $10.80  │ │
│                                      │  │ ─────────────────────────  │ │
│                                      │  │ TOTAL:           $145.80   │ │
│                                      │  │         (32px/700 bold)    │ │
│                                      │  │                            │ │
│                                      │  │ [     💳 PAY $145.80    ] │ │
│                                      │  │ (POS Pay btn, 64px h)      │ │
│                                      │  │                            │ │
│                                      │  │ [Hold] [Void] (secondary)  │ │
│                                      │  └────────────────────────────┘ │
└──────────────────────────────────────┴──────────────────────────────────┘
```

### 3.3.2 POS Top Bar

| Property | Value |
|:---------|:------|
| Height | 56px |
| Background | `--bg-sidebar` |
| Border bottom | 1px `--border-default` |
| Z-index | `--z-sticky` |

| Element | Spec |
|:--------|:-----|
| Menu button | 40x40px ghost. `Menu` icon 24px. Opens sidebar overlay. |
| Store switcher | Dropdown. 14px/500. `ChevronDown` 16px. |
| Barcode input | **Width: 400px**. **Height: 48px**. Font: 16px/500. Icon: `ScanLine` 20px left. Placeholder: "Scan barcode or search products...". **Auto-focus on mount + after every transaction.** Clear button right. |
| Clock | 14px/400 `--text-muted`. Live updating HH:MM. |
| Cashier name | 14px/500. Avatar 28px + name. |
| Back button | Ghost. `ArrowLeft` 20px. Returns to Dashboard. |

### 3.3.3 Product Grid Area

| Property | Value |
|:---------|:------|
| Width | 60% of viewport (sidebar excluded) |
| Padding | 24px |
| Overflow | Scroll Y |
| Background | `--bg-page` |

**Category Tabs:**

| Property | Value |
|:---------|:------|
| Height | 40px |
| Style | Horizontal scroll, pill tabs |
| Active pill | BG: `--color-primary-subtle`. Text: `--color-primary`. |
| Inactive pill | BG: transparent. Border: 1px `--border-default`. Text: `--text-secondary`. |
| Pill padding | 8px 16px |
| Pill radius | `--radius-full` |
| Gap | 8px |
| Margin bottom | 16px |

**Product Tile:**

```
┌─────────────────────┐
│  ┌─────────────────┐│
│  │                 ││  ← Image (aspect: 1:1)
│  │   Product Img   ││     160x160px container
│  │                 ││     object-fit: cover
│  └─────────────────┘│     radius: 8px (top)
│  Product Name        │  ← 14px/500, 1 line, ellipsis
│  $45.00              │  ← 14px/600, --text-primary
│  3 variants          │  ← 12px/400, --text-muted
│  [In Stock] badge    │  ← status badge
└─────────────────────┘
```

| Property | Value |
|:---------|:------|
| Grid | 4 columns (responsive: 3 at 1024px, 2 at 768px) |
| Gap | 16px |
| Tile width | Fluid (fill column) |
| Tile BG | `--bg-card` |
| Tile radius | 12px |
| Tile padding | 0 (image flush) + 12px bottom and sides for text |
| Image height | Match width (1:1 aspect) or fixed 160px |
| Hover | `translateY(-2px)`, `--shadow-card-hover`, border: `--border-hover` |
| Click | If single variant: add to cart immediately. If multiple variants: open variant selector modal. |

### 3.3.4 Variant Selector Modal (POS)

Triggered when a product with multiple variants (size/color) is tapped.

```
┌────────────────────────────────────────┐
│  Select Variant                   [✕]  │
│  T-Shirt Classic                       │
├────────────────────────────────────────┤
│                                        │
│  Color:                                │
│  [● Blue] [● Red] [● Black] [● White] │  ← Color swatches (32x32px)
│                                        │
│  Size:                                 │
│  [S] [M] [L] [XL] [XXL]              │  ← Size pills (40x40px)
│                                        │
│  Selected: Blue / M                    │
│  SKU: TSH-BLU-M                        │
│  Price: $45.00                         │
│  Stock: 23 units [In Stock]            │
│                                        │
├────────────────────────────────────────┤
│  Qty: [-] 1 [+]        [Add to Cart]  │
└────────────────────────────────────────┘
```

| Property | Value |
|:---------|:------|
| Modal size | Medium (480px) |
| Color swatch | 32x32px circle. Border: 2px transparent. Selected: 2px `--color-primary` + white outline. Out of stock: X overlay + muted. |
| Size pill | 40x40px. Radius: 8px. Border: 1px `--border-default`. Selected: BG `--color-primary`, text white. Out of stock: muted + strikethrough. |
| Stock display | Badge: In Stock (green), Low (yellow with count), Out (red, disables "Add to Cart"). |
| Qty controls | `-` (32x32, secondary) | value (16px/600, 48px wide, centered) | `+` (32x32, secondary) |
| Add to Cart | Primary LG. Full width of footer. |

### 3.3.5 Cart Panel

| Property | Value |
|:---------|:------|
| Width | 40% of viewport |
| Background | `--bg-card` |
| Border left | 1px `--border-default` |
| Display | Flex column, full height |
| Sections | Customer (optional) → Items (scrollable, flex:1) → Promo → Totals (fixed) |

**Customer Section:**

| Property | Value |
|:---------|:------|
| Height | 48px (collapsed) / 56px (with customer) |
| Padding | 12px 20px |
| Border bottom | 1px `--border-default` |
| "Add Customer" | Ghost button. `UserPlus` icon 16px + "Add Customer" 13px/500. |
| With customer | Avatar (24px) + Name (14px/500) + Tier badge + `X` to remove. |

**Cart Item Row:**

```
┌──────────────────────────────────────────────────┐
│  [img]  Product Name                    $90.00   │
│  32x32  SKU: TSH-BLU-M   [-] 2 [+]      [🗑]   │
│         Applied: -10%                             │
└──────────────────────────────────────────────────┘
```

| Property | Value |
|:---------|:------|
| Row height | 72px |
| Padding | 12px 20px |
| Border bottom | 1px `--border-default` |
| Thumbnail | 32x32px, radius 6px |
| Product name | 14px/500 `--text-primary`. Ellipsis at 1 line. |
| SKU | 12px/400 `--text-muted` |
| Qty controls | `-` (24x24, ghost) | value (14px/600, 32px, centered) | `+` (24x24, ghost) |
| Price | 14px/600 `--text-primary`, right-aligned |
| Delete | `Trash2` icon (16px), ghost danger, right of price |
| Discount applied | 12px/400 `--color-success`. Below SKU if item-level discount. |
| **Scan flash** | On add: row flashes `rgba(34, 197, 94, 0.15)` for 600ms, fades out. |

**Promo / Discount Section:**

| Property | Value |
|:---------|:------|
| Padding | 12px 20px |
| Border top | 1px `--border-default` |
| Promo input | Inline: input (h:36px, flex:1) + "Apply" button (SM primary). Gap: 8px. |
| Quick discount pills | Row of pills: 5%, 10%, 15%, Custom. Same as category pills. |
| Applied promo | Green text (12px/500): "SUMMER20 applied -$15.00" + `X` to remove. |

**Totals Section (Fixed Bottom):**

| Property | Value |
|:---------|:------|
| Position | Sticky bottom of cart panel |
| Background | `--bg-card` (slightly elevated look) |
| Padding | 20px |
| Border top | 1px `--border-default` |
| Shadow | `0 -4px 12px rgba(0,0,0,0.2)` |

| Line | Left (label) | Right (value) |
|:-----|:-------------|:--------------|
| Subtotal | 14px/400 `--text-secondary` | 14px/500 `--text-primary` |
| Discount | 14px/400 `--text-secondary` | 14px/500 `--color-success` (negative) |
| Tax | 14px/400 `--text-secondary` | 14px/500 `--text-primary` |
| Divider | colspan, 1px `--border-default`, margin: 12px 0 | |
| **TOTAL** | **18px/700 `--text-primary`** | **32px/700 `--text-primary`** |
| Line gap | 8px between each line | |

**Pay Button:**

| Property | Value |
|:---------|:------|
| Style | POS Pay variant (see Buttons) |
| Height | 64px |
| Width | 100% |
| Font | 18px/700 white |
| Icon | `CreditCard` 24px left of text |
| Label | "PAY $145.80" (includes total) |
| Radius | 12px |
| BG | `linear-gradient(135deg, #8b5cf6, #7c3aed)` |
| Margin top | 16px |
| Disabled | If cart empty. BG: `rgba(255,255,255,0.06)`. Text: muted. |

**Secondary actions (below Pay):**

| Button | Style | Icon |
|:-------|:------|:-----|
| Hold Order | Secondary SM | `Pause` |
| Void Transaction | Danger Ghost SM | `XCircle` |
| Gap | 12px between, centered, margin-top: 12px |

### 3.3.6 Interaction Patterns

| Action | Behavior |
|:-------|:---------|
| Barcode scan | Input receives barcode string → API lookup → if single variant: add to cart with green flash. If multi-variant: open variant modal. If not found: error toast + red flash on input. Auto-clear input after processing. |
| Duplicate scan | Same barcode scanned again: increment quantity (+1) of existing cart item. Flash row green. |
| Product tile click | Single variant: add to cart. Multi-variant: open variant modal. |
| Qty change | `+`/`-` buttons. Min: 1. At 1, `-` shows delete confirmation. Qty updates cart total instantly. |
| Remove item | `Trash` icon → confirm inline (row turns red briefly) or immediate remove with undo toast (5s). |
| Apply promo | Enter code → "Apply" → validate → success: show green text + deduction. Invalid: error toast. |
| Pay | Opens Payment Modal (Section 3.4). |
| Void | Confirmation modal ("Void entire transaction?"). Danger button to confirm. |
| Hold | Saves cart to held orders. Toast: "Order held (#XX)". Cart clears. |

### 3.3.7 Keyboard Shortcuts (POS)

| Key | Action |
|:----|:-------|
| `F2` | Focus barcode/search input |
| `F4` | Open payment modal |
| `F8` | Hold current order |
| `Escape` | Clear barcode input / Close modal |
| `Enter` (in barcode input) | Process barcode scan |
| `Ctrl+Backspace` | Void transaction (with confirmation) |

### 3.3.8 Offline Indicator

When connection is lost:

| Element | Spec |
|:--------|:-----|
| Banner | Full width, below top bar. Height: 36px. BG: `--color-warning-subtle`. |
| Icon | `WifiOff` 16px `--color-warning` |
| Text | "You're offline. Transactions will sync when connected." 13px/500. |
| Dismiss | Not dismissable while offline. Auto-hides on reconnect (with sync animation). |

### 3.3.9 Responsive (POS)

| Breakpoint | Layout |
|:-----------|:-------|
| >= 1280px | 60/40 split, 4-col product grid |
| 1024–1279px | 55/45 split, 3-col product grid |
| 768–1023px | Products full width, cart as bottom sheet (slide up, 50% height, expandable to full) |
| < 768px | Full-screen cart or products (toggle). Bottom tab bar: [Products] [Cart (3)] |

---

## 3.4 POS Payment Modal

### 3.4.1 Layout

```
┌────────────────────────────────────────────────────────────────────┐
│                        PAYMENT MODAL                               │
│                        (max-w: 600px, centered)                    │
│                                                                    │
│  ┌──────────────────────────────────────────────────────────────┐ │
│  │  HEADER                                                [✕]  │ │
│  │  "Payment" (18px/600)   Total: $145.80 (24px/700)          │ │
│  ├──────────────────────────────────────────────────────────────┤ │
│  │                                                              │ │
│  │  PAYMENT METHOD SELECTION                                    │ │
│  │                                                              │ │
│  │  ┌──────────┐  ┌──────────┐  ┌──────────┐                  │ │
│  │  │  💵       │  │  💳       │  │  📱       │                  │ │
│  │  │  CASH    │  │  CARD    │  │  WALLET  │                  │ │
│  │  │  (56px h)│  │  (56px h)│  │  (56px h)│                  │ │
│  │  └──────────┘  └──────────┘  └──────────┘                  │ │
│  │  [  Split Payment  ] (ghost link)                           │ │
│  │                                                              │ │
│  │  ── Cash Details ──────────────────────                     │ │
│  │                                                              │ │
│  │  Amount Tendered:                                            │ │
│  │  ┌──────────────────────────────┐                           │ │
│  │  │  $ [        145.80        ]  │   ← Large input (48px h) │ │
│  │  └──────────────────────────────┘                           │ │
│  │                                                              │ │
│  │  Quick amounts:                                              │ │
│  │  [$150] [$160] [$180] [$200] [Exact]                       │ │
│  │                                                              │ │
│  │  Change Due: $4.20 (24px/700, success green)                │ │
│  │                                                              │ │
│  ├──────────────────────────────────────────────────────────────┤ │
│  │  FOOTER                                                      │ │
│  │  [Cancel]           [  ✓ Complete Sale  ]                   │ │
│  │  (secondary)        (primary LG, success green BG)          │ │
│  └──────────────────────────────────────────────────────────────┘ │
│                                                                    │
└────────────────────────────────────────────────────────────────────┘
```

### 3.4.2 Payment Method Buttons

| Property | Value |
|:---------|:------|
| Layout | 3 columns, equal width |
| Gap | 16px |
| Button height | 80px |
| Border radius | 12px |
| Default | BG: `--bg-card`. Border: 1px `--border-default`. |
| Selected | BG: `--color-primary-subtle`. Border: 2px `--color-primary`. |
| Icon | 32px centered, `--text-muted` (default), `--color-primary` (selected) |
| Label | 14px/600 below icon, 8px gap |
| Icons | Cash: `Banknote`. Card: `CreditCard`. Wallet: `Smartphone`. |

### 3.4.3 Cash Payment Flow

| Element | Spec |
|:--------|:-----|
| Amount input | Height: 48px. Font: 20px/600. Prefix "$". Auto-filled with total. Editable. |
| Quick amounts | Row of pills. 40px height. 13px/500. BG: `rgba(255,255,255,0.06)`. Selected: primary. |
| Quick amounts logic | Round up to nearest $10, $20, $50. Plus "Exact" button. |
| Change Due | Appears when tendered > total. "Change Due:" 14px muted, value 24px/700 `--color-success`. |
| Insufficient | If tendered < total: error text "Insufficient amount" below input. "Complete Sale" disabled. |

### 3.4.4 Card Payment Flow

| Element | Spec |
|:--------|:-----|
| Card selected | Shows "Present card to terminal" message with animated card icon. |
| Processing | Spinner + "Processing payment..." text. All buttons disabled. |
| Success | Green checkmark animation (Lottie or CSS). "Payment approved." |
| Declined | Red X + "Card declined. Try again or use different method." Retry button. |

### 3.4.5 Split Payment

| Element | Spec |
|:--------|:-----|
| Trigger | "Split Payment" ghost link below method buttons |
| UI | Two rows: Method 1 + Amount, Method 2 + Amount. Each has method selector + amount input. |
| Remaining | Live display: "Remaining: $X.XX" until fully allocated. |
| Validation | Sum of splits must equal total. Error if not. |

### 3.4.6 Post-Payment / Receipt

After "Complete Sale":

```
┌────────────────────────────────────────┐
│                                        │
│              ✓ (64px, green, animated)  │
│                                        │
│         Sale Complete!                 │
│         Order #POS-2026-0421           │
│         $145.80                        │
│                                        │
│  Receipt:                              │
│  [📧 Email] [📱 SMS] [🖨 Print] [Skip]│
│                                        │
│  Email: [john@example.com       ]      │  ← Pre-filled if customer linked
│                                        │
│  [  🛒 New Transaction  ]             │  ← Primary LG, full width
│                                        │
└────────────────────────────────────────┘
```

| Property | Value |
|:---------|:------|
| Checkmark | 64px `--color-success`. Animated: scale from 0 + fade, 400ms. |
| Order ID | 14px/400 `--text-muted` |
| Amount | 32px/700 `--text-primary` |
| Receipt buttons | Row of icon buttons (48x48px). Label below (12px). Selected: primary tint. |
| Email input | Only shown if Email selected. Pre-filled from customer profile. |
| New Transaction | Primary LG, full width. Clears cart, refocuses barcode input. |
| Auto-dismiss | If "Skip" clicked or after 10s inactivity, auto-start new transaction. |

---

## 3.5 Products & Catalog

### 3.5.1 Layout (Master-Detail)

```
┌──────────┬────────────────────────────────────────────────────────────┐
│ SIDEBAR  │  PAGE HEADER                                               │
│          │  "Products" (24/700)  Breadcrumb: Products                 │
│          │  [+ Add Product] (primary)  [Import] [Export] (secondary)  │
│          ├─────────────────────────┬──────────────────────────────────┤
│          │  PRODUCT LIST (40%)     │  PRODUCT DETAIL (60%)            │
│          │                         │                                  │
│          │  [🔍 Search...]         │  ┌────────────────────────────┐ │
│          │  [Category ▼] [Tags ▼]  │  │ PRODUCT HEADER             │ │
│          │                         │  │ [img gallery] Name, Cat    │ │
│          │  ┌───────────────────┐  │  │ Status badge  SKU prefix   │ │
│          │  │ 🖼 T-Shirt Cls   │  │  ├────────────────────────────┤ │
│          │  │    Tops · 5 vars  │  │  │ TABS:                      │ │
│          │  │    $45 [Active]   │  │  │ [Details][Variants][Media] │ │
│          │  ├───────────────────┤  │  │ [Pricing][Inventory]       │ │
│          │  │ 🖼 Slim Jeans    │  │  │                            │ │
│          │  │    Bottoms · 8 v  │  │  │ Details tab:               │ │
│          │  │    $60 [Active]   │  │  │ Name, Description, Cat,    │ │
│          │  ├───────────────────┤  │  │ Brand, Tags, Collections   │ │
│          │  │ 🖼 Leather Belt  │  │  │                            │ │
│          │  │    Accessories    │  │  │ Variants tab:              │ │
│          │  │    $25 [Active]   │  │  │ Variant Matrix + Table     │ │
│          │  ├───────────────────┤  │  │ (see 3.6)                  │ │
│          │  │ ...               │  │  │                            │ │
│          │  └───────────────────┘  │  │ Media tab:                 │ │
│          │                         │  │ Image gallery + upload     │ │
│          │  Pagination: 1 2 3 ...  │  │                            │ │
│          │                         │  └────────────────────────────┘ │
│          │                         │  [Save] (primary)  [Delete]     │
└──────────┴─────────────────────────┴──────────────────────────────────┘
```

### 3.5.2 Product List Panel

| Property | Value |
|:---------|:------|
| Width | 40% (min 320px, max 480px) |
| Background | `--bg-panel` |
| Border right | 1px `--border-default` |
| Overflow | Scroll Y |

**Product List Item:**

| Property | Value |
|:---------|:------|
| Height | 72px |
| Padding | 12px 16px |
| Border bottom | 1px `--border-default` |
| Thumbnail | 40x40px, radius 8px |
| Name | 14px/500 `--text-primary`. Ellipsis. |
| Category + Variants count | 12px/400 `--text-muted`. "Tops . 5 variants" |
| Price | 14px/600 `--text-primary` |
| Status | Mini badge: Active (green), Draft (yellow), Archived (muted) |
| Hover | BG: `rgba(255,255,255,0.04)` |
| Selected | BG: `--color-primary-subtle`. Left border: 3px `--color-primary`. |

### 3.5.3 Product Detail Panel

| Property | Value |
|:---------|:------|
| Width | 60% |
| Padding | 32px |
| Overflow | Scroll Y |

**Product Header:**

| Element | Spec |
|:--------|:-----|
| Image gallery | Primary: 240x240px. Thumbnails: row of 4 at 48x48px below. Click to swap. |
| Name | 24px/700. Editable inline (click to edit). |
| Category | 14px/400 muted. Breadcrumb style. |
| Status | Badge (Active/Draft/Archived) |
| Actions | `MoreHorizontal` icon → dropdown: Duplicate, Archive, Delete |

**Tabs:**

| Tab | Content |
|:----|:--------|
| Details | Form: Name, Description (textarea), Category (select), Brand (select), Tags (multi-select chips), Collections (multi-select chips), Base Cost, Base Price |
| Variants | Variant Matrix + Variant Table (see 3.6) |
| Media | Image upload dropzone + gallery grid. Drag to reorder. Set primary. Delete. |
| Pricing | Price book integration. Store-specific price overrides table. |
| Inventory | Read-only stock levels per store. Link to Inventory module. |

### 3.5.4 Responsive

| Breakpoint | Change |
|:-----------|:-------|
| >= 1280px | Side-by-side master-detail (40/60) |
| 1024–1279px | Side-by-side (35/65) |
| < 1024px | Full-width list. Click item navigates to full-screen detail. Back button to return. |

---

## 3.6 Variant Matrix Editor

### 3.6.1 Layout (within Product Detail Variants tab)

```
┌──────────────────────────────────────────────────────────────────┐
│  VARIANT MATRIX BUILDER                                          │
│                                                                  │
│  Attributes:                                                     │
│  ┌────────────────────────────────────────────────────────────┐ │
│  │ Size:   [S] [M] [L] [XL] [XXL]  [+ Add]                  │ │
│  │ Color:  [● Blue] [● Red] [● Black] [● White]  [+ Add]    │ │
│  │ Style:  [Regular] [Slim]  [+ Add]                          │ │
│  └────────────────────────────────────────────────────────────┘ │
│                                                                  │
│  [Generate Variants] (primary)  [Clear All] (ghost)             │
│                                                                  │
│  ┌────────────────────────────────────────────────────────────┐ │
│  │  VARIANT TABLE                                              │ │
│  │  ┌──────┬──────┬───────┬──────────┬─────────┬──────┬─────┐│ │
│  │  │  ☐   │ Size │ Color │ SKU      │ Barcode │ Cost │ Act ││ │
│  │  ├──────┼──────┼───────┼──────────┼─────────┼──────┼─────┤│ │
│  │  │  ☐   │ S    │ Blue  │ TSH-BLU-S│ [auto]  │ $30  │ ⋮   ││ │
│  │  │  ☐   │ S    │ Red   │ TSH-RED-S│ [auto]  │ $30  │ ⋮   ││ │
│  │  │  ☐   │ M    │ Blue  │ TSH-BLU-M│ [auto]  │ $30  │ ⋮   ││ │
│  │  │  ☐   │ M    │ Red   │ TSH-RED-M│ [auto]  │ $30  │ ⋮   ││ │
│  │  │  ...                                                    ││ │
│  │  └──────┴──────┴───────┴──────────┴─────────┴──────┴─────┘│ │
│  │                                                              │ │
│  │  Bulk actions: [Set Price] [Generate Barcodes] [Deactivate] │ │
│  └────────────────────────────────────────────────────────────┘ │
└──────────────────────────────────────────────────────────────────┘
```

### 3.6.2 Attribute Selector

| Property | Value |
|:---------|:------|
| Attribute row | Label (14px/500) + value chips + "Add" button |
| Value chip | Height: 32px. Padding: 6px 12px. Radius: `--radius-full`. BG: `rgba(255,255,255,0.08)`. Text: 13px/500. `X` to remove (14px). |
| Color chip | Same but with 16px color circle left of text |
| "Add" button | Ghost SM. `Plus` icon 14px + "Add". Opens inline input or popover. |
| Editable | Click chip text to rename. Click color to change. |

### 3.6.3 Variant Table

| Column | Width | Editable | Content |
|:-------|:------|:---------|:--------|
| Checkbox | 40px | - | Select for bulk actions |
| Size | 60px | Read-only | From matrix |
| Color | 80px | Read-only | Color chip + name |
| Style | 80px | Read-only | From matrix |
| SKU | 140px | Editable | Auto-generated, editable input. 13px. |
| Barcode | 140px | Editable | Auto-generated or manual. `ScanLine` icon. |
| Cost Price | 80px | Editable | Inline number input. Prefix "$". |
| Retail Price | 80px | Editable | Inline number input. Prefix "$". |
| Stock | 60px | Read-only | From inventory. Badge colored. |
| Active | 50px | Toggle | Toggle switch |
| Actions | 40px | - | `MoreVertical` → Edit, Deactivate, Delete |

| Property | Value |
|:---------|:------|
| Row height | 48px |
| Inline edit | Click cell to activate edit mode. Enter or Tab to confirm. Escape to cancel. |
| Row highlight | Edited rows: subtle blue left border until saved. |
| Generate Barcodes | Bulk action. Generates unique barcodes for selected rows. Progress indicator. |

---

## 3.7 Inventory Management

### 3.7.1 Layout

```
┌──────────┬────────────────────────────────────────────────────────────┐
│ SIDEBAR  │  PAGE HEADER                                               │
│          │  "Inventory" (24/700)                                      │
│          │  [+ Add Stock] [Stock Transfer] (primary)                  │
│          │  [Import CSV] [Export] [Generate Barcodes] (secondary)     │
│          ├────────────────────────────────────────────────────────────┤
│          │                                                            │
│          │  LOW STOCK ALERT BAR (conditional)                        │
│          │  ┌──────────────────────────────────────────────────────┐ │
│          │  │ ⚠ 12 items below reorder level  [View All →]        │ │
│          │  └──────────────────────────────────────────────────────┘ │
│          │                                                            │
│          │  TABLE TOOLBAR                                            │
│          │  [🔍 Search SKU, product...] [Store ▼] [Category ▼]      │
│          │  [Status ▼: All/In Stock/Low/Out]                         │
│          │                                                            │
│          │  INVENTORY TABLE                                          │
│          │  ┌────┬──────────┬────────┬──────┬─────┬──────┬────────┐ │
│          │  │ ☐  │ Product  │ Variant│ Store│ Qty │Status│ Actions│ │
│          │  ├────┼──────────┼────────┼──────┼─────┼──────┼────────┤ │
│          │  │ ☐  │ T-Shirt  │ Blue M │ Main │ 45  │ 🟢  │ ⋮      │ │
│          │  │ ☐  │ T-Shirt  │ Red S  │ Main │ 3   │ 🟡  │ ⋮      │ │
│          │  │ ☐  │ Jeans    │ Blk 32 │ Mall │ 0   │ 🔴  │ ⋮      │ │
│          │  │ ...                                                    │ │
│          │  └────┴──────────┴────────┴──────┴─────┴──────┴────────┘ │
│          │                                                            │
│          │  PAGINATION                                               │
│          │  Showing 1-20 of 342   [20 ▼]   [◁ 1 2 3 ... 18 ▷]     │
│          │                                                            │
└──────────┴────────────────────────────────────────────────────────────┘
```

### 3.7.2 Low Stock Alert Bar

| Property | Value |
|:---------|:------|
| Height | 44px |
| Background | `--color-warning-subtle` |
| Border | 1px `rgba(234, 179, 8, 0.2)` |
| Radius | 8px |
| Margin bottom | 16px |
| Icon | `AlertTriangle` 16px `--color-warning` |
| Text | 14px/500 `--color-warning` |
| Link | "View All" ghost link, right-aligned |
| Visibility | Only shown when items exist below reorder level |

### 3.7.3 Inventory Table Columns

| Column | Width | Content |
|:-------|:------|:--------|
| Checkbox | 40px | Select for bulk |
| Product | 200px | Product name (14px/500) + thumbnail (32x32) |
| Variant | 140px | Size/Color/Style chips (12px) |
| SKU | 120px | Monospace 13px, `--text-muted` |
| Barcode | 120px | Monospace 13px, `--text-muted` |
| Store | 100px | Store name (14px/400) |
| Qty on Hand | 80px | Number, right-aligned. Bold if < reorder level. |
| Unit | 60px | "pcs" / "2 cases (24 pcs)" |
| Status | 80px | Badge: In Stock (green), Low (yellow), Out (red) |
| Reorder Level | 80px | Number, muted |
| Actions | 50px | `MoreVertical` → Adjust Stock, Transfer, View History, Generate Barcode |

### 3.7.4 Stock Adjustment Modal

```
┌────────────────────────────────────┐
│  Adjust Stock                 [✕]  │
│  T-Shirt Blue M (TSH-BLU-M)       │
├────────────────────────────────────┤
│                                    │
│  Current Stock: 45 units           │
│                                    │
│  Adjustment Type:                  │
│  [+ Add] [- Remove] [= Set]       │  ← Segmented control
│                                    │
│  Quantity:                         │
│  [         10        ]             │
│                                    │
│  New Stock: 55 units               │  ← Live calculated
│                                    │
│  Reason: [Received shipment  ▼]    │  ← Required select
│  Notes:  [                    ]    │  ← Optional textarea
│                                    │
├────────────────────────────────────┤
│          [Cancel]  [Confirm]       │
└────────────────────────────────────┘
```

| Property | Value |
|:---------|:------|
| Modal size | Medium (480px) |
| Adjustment type | Segmented control. 3 options. Selected: primary bg. |
| Quantity input | Number input (48px height). Centered. |
| "New Stock" | Live calculation: current +/- adjustment. 16px/600. If negative: error color. |
| Reason | Required dropdown: Received shipment, Returned, Damaged, Correction, Transfer, Other. |
| Notes | Optional textarea, 80px height |

### 3.7.5 Data States

| State | Behavior |
|:------|:---------|
| Loading | 5 skeleton rows + skeleton toolbar |
| Empty | "No inventory records" + icon + "Import your first products" CTA |
| Empty (filtered) | "No items match your filters" + "Clear filters" link |
| Error | "Failed to load inventory" + "Retry" button |

---

## 3.8 Stock Transfer / Receiving

### 3.8.1 Stock Transfer Layout

```
┌──────────┬────────────────────────────────────────────────────────────┐
│ SIDEBAR  │  PAGE HEADER                                               │
│          │  "Stock Transfer" (24/700)  Breadcrumb: Inventory > Transfer│
│          ├────────────────────────────────────────────────────────────┤
│          │                                                            │
│          │  ┌────────────────────────┐  →  ┌─────────────────────┐   │
│          │  │ From Store:            │     │ To Store:            │   │
│          │  │ [Downtown Store ▼]     │     │ [Mall Store ▼]       │   │
│          │  └────────────────────────┘     └─────────────────────┘   │
│          │                                                            │
│          │  ITEMS TO TRANSFER                                        │
│          │  [🔍 Search product or scan barcode...]                   │
│          │  ┌──────────┬────────┬─────┬───────┬───────────┬────────┐│
│          │  │ Product  │Variant │ SKU │ Avail │ Transfer  │ Remove ││
│          │  ├──────────┼────────┼─────┼───────┼───────────┼────────┤│
│          │  │ T-Shirt  │ Blue M │ TSH │  45   │ [-] 10 [+]│  🗑   ││
│          │  │ Jeans    │ Blk 32 │ JNS │  22   │ [-] 5  [+]│  🗑   ││
│          │  └──────────┴────────┴─────┴───────┴───────────┴────────┘│
│          │                                                            │
│          │  Notes: [Optional transfer notes...               ]       │
│          │                                                            │
│          │  [Cancel] (secondary)          [Submit Transfer] (primary) │
│          │                                                            │
└──────────┴────────────────────────────────────────────────────────────┘
```

### 3.8.2 Stock Receiving Layout

```
┌──────────┬────────────────────────────────────────────────────────────┐
│ SIDEBAR  │  PAGE HEADER                                               │
│          │  "Receive Stock" (24/700)                                  │
│          │  Source: [Select PO ▼] or [Manual Receipt]                │
│          ├────────────────────────────────────────────────────────────┤
│          │                                                            │
│          │  PO #PO-2026-0042 | Supplier: Fashion Corp               │
│          │  Expected: 2026-03-01 | Status: [Ordered] badge          │
│          │                                                            │
│          │  ITEMS                                                    │
│          │  [🔍 Scan barcode to receive...]                          │
│          │  ┌──────────┬────────┬──────────┬──────────┬────────────┐│
│          │  │ Product  │Variant │ Expected │ Received │ Variance   ││
│          │  ├──────────┼────────┼──────────┼──────────┼────────────┤│
│          │  │ T-Shirt  │ Blue M │    50    │  [  48 ] │ -2 ⚠      ││
│          │  │ T-Shirt  │ Red S  │    30    │  [  30 ] │  0 ✓      ││
│          │  │ Jeans    │ Blk 32 │    20    │  [   0 ] │ -20 ⚠     ││
│          │  └──────────┴────────┴──────────┴──────────┴────────────┘│
│          │                                                            │
│          │  Variance Comment (required if variance):                  │
│          │  [Damaged in transit - 2 units...                 ]       │
│          │                                                            │
│          │  [Cancel]                      [Finalize Receipt] (primary)│
│          │                                                            │
└──────────┴────────────────────────────────────────────────────────────┘
```

### 3.8.3 Variance Indicators

| Variance | Icon | Color | Meaning |
|:---------|:-----|:------|:--------|
| 0 (match) | `Check` | `--color-success` | Exact match |
| Negative (short) | `AlertTriangle` | `--color-warning` | Fewer received than expected |
| Positive (over) | `AlertCircle` | `--color-info` | More received than expected |
| Not yet entered | `-` | `--text-muted` | Pending scan/entry |

---

## 3.9 Customers & CRM

### 3.9.1 Layout

```
┌──────────┬────────────────────────────────────────────────────────────┐
│ SIDEBAR  │  PAGE HEADER                                               │
│          │  "Customers" (24/700)                                      │
│          │  [+ Add Customer] (primary)                                │
│          ├────────────────────────────────────────────────────────────┤
│          │  TABS: [Customers] [Segments] [Loyalty Rules]             │
│          │                                                            │
│          │  TABLE TOOLBAR                                            │
│          │  [🔍 Search by name, phone, email...] [Tier ▼] [Segment▼]│
│          │                                                            │
│          │  CUSTOMER TABLE                                           │
│          │  ┌──────────┬───────┬───────┬──────┬────┬──────┬────────┐│
│          │  │ Customer │ Phone │ Email │Points│Tier│ LTV  │Actions ││
│          │  ├──────────┼───────┼───────┼──────┼────┼──────┼────────┤│
│          │  │ 👤 John  │ +1... │ j@... │ 2450 │Gold│$4200 │ ⋮      ││
│          │  │ 👤 Sara  │ +1... │ s@... │  780 │Silv│$1200 │ ⋮      ││
│          │  └──────────┴───────┴───────┴──────┴────┴──────┴────────┘│
│          │                                                            │
│          │  PAGINATION                                               │
└──────────┴────────────────────────────────────────────────────────────┘
```

### 3.9.2 Customer Detail Drawer

Slides in from right. Width: 480px. Full height.

```
┌──────────────────────────────────────┐
│  [←]  John Doe                  [✕]  │
│  Gold ★  |  2,450 pts               │
│  +1-555-0123  |  john@example.com    │
├──────────────────────────────────────┤
│  TABS: [Overview] [History] [Loyalty]│
│                                      │
│  Overview:                           │
│  ┌──────────┐ ┌──────────┐          │
│  │ LTV      │ │ Orders   │          │
│  │ $4,200   │ │ 28       │          │
│  └──────────┘ └──────────┘          │
│  ┌──────────┐ ┌──────────┐          │
│  │ Avg.     │ │ Last     │          │
│  │ Ticket   │ │ Visit    │          │
│  │ $150     │ │ 3d ago   │          │
│  └──────────┘ └──────────┘          │
│                                      │
│  Top Categories:                     │
│  [Tops 42%] [Bottoms 31%] [Acc 27%] │
│                                      │
│  History:                            │
│  Recent purchases table (compact)    │
│                                      │
│  Loyalty:                            │
│  Points: 2,450 / 3,000 (Gold)       │
│  Progress bar to next tier           │
│  [+ Add Points] [Send Promo]        │
│                                      │
├──────────────────────────────────────┤
│  [Edit Customer]  (secondary)        │
└──────────────────────────────────────┘
```

### 3.9.3 Tier Colors

| Tier | Badge Color | Accent |
|:-----|:------------|:-------|
| Bronze | `--accent-orange` | Orange subtle bg |
| Silver | `rgba(192, 192, 192, 0.8)` | Silver-gray subtle bg |
| Gold | `--accent-yellow` | Yellow subtle bg |
| Platinum | `--color-primary-light` | Purple subtle bg |

### 3.9.4 Loyalty Progress Bar

| Property | Value |
|:---------|:------|
| Height | 8px |
| Background | `rgba(255,255,255,0.08)` |
| Fill | Gradient: current tier color → next tier color |
| Radius | `--radius-full` |
| Label | Above: "2,450 / 3,000 to Platinum" (12px/400 muted) |

---

## 3.10 Reports & Analytics

### 3.10.1 Layout

```
┌──────────┬────────────────────────────────────────────────────────────┐
│ SIDEBAR  │  PAGE HEADER                                               │
│          │  "Reports" (24/700)                                        │
│          │  [Export PDF] [Export Excel] (secondary)                   │
│          ├────────────────────────────────────────────────────────────┤
│          │                                                            │
│          │  REPORT TYPE TABS                                         │
│          │  [Sales] [Inventory] [P&L] [Product Performance] [CRM]   │
│          │                                                            │
│          │  FILTER BAR                                               │
│          │  [Today ▼] [This Week] [This Month] [Custom]             │
│          │  [Store: All ▼]  [Category: All ▼]                       │
│          │                                                            │
│          │  KPI SUMMARY CARDS (4 cards, context-dependent)           │
│          │  ┌──────────┐ ┌──────────┐ ┌──────────┐ ┌──────────┐   │
│          │  │ Revenue  │ │ COGS     │ │ Gross    │ │ Net      │   │
│          │  │ $124K    │ │ $68K     │ │ Margin   │ │ Profit   │   │
│          │  │          │ │          │ │ 45.2%    │ │ $32K     │   │
│          │  └──────────┘ └──────────┘ └──────────┘ └──────────┘   │
│          │                                                            │
│          │  CHARTS (2 columns)                                       │
│          │  ┌─────────────────────────┬──────────────────────────┐   │
│          │  │ Revenue Trend (line)    │ Category Breakdown (pie) │   │
│          │  │ h: 300px                │ h: 300px                 │   │
│          │  └─────────────────────────┴──────────────────────────┘   │
│          │                                                            │
│          │  DETAIL TABLE (full width, drill-down)                    │
│          │  ┌──────────────────────────────────────────────────────┐ │
│          │  │ Date | Product | Qty | Revenue | Cost | Margin %    │ │
│          │  │ (sortable, paginated, click to drill down)          │ │
│          │  └──────────────────────────────────────────────────────┘ │
│          │                                                            │
└──────────┴────────────────────────────────────────────────────────────┘
```

### 3.10.2 Report Type Tabs Content

| Tab | KPIs | Charts | Table |
|:----|:-----|:-------|:------|
| **Sales** | Revenue, Transactions, AOV, Returns | Revenue trend (line), Payment mix (donut) | Sales by day/product |
| **Inventory** | Total SKUs, Valuation, Low Stock count, Out of Stock count | Stock by category (bar), Aging stock (bar) | SKU, Product, Qty, Value, Age |
| **P&L** | Revenue, COGS, Gross Margin, Net Profit | Revenue vs Expenses (dual axis), Monthly P&L (stacked bar) | Line items by category |
| **Product Performance** | Top Seller, Worst Performer, Highest Margin, Fastest Moving | Top 10 products (horizontal bar), Margin scatter | Product, Qty, Revenue, Margin %, trend |
| **Customer Analytics** | Total Customers, New this period, Avg. LTV, Active rate | New vs Returning (stacked area), Tier distribution (donut) | Customer, Orders, LTV, Last visit |

### 3.10.3 Chart Specs

| Property | Value |
|:---------|:------|
| Container | Base card, padding 24px |
| Chart area | Full width within card, height 260px |
| Colors | Primary: `--color-primary`. Secondary: `--accent-teal`. Series: cycle through accent palette. |
| Grid lines | `rgba(255,255,255,0.04)` horizontal only |
| Axis labels | 12px/400 `--text-muted` |
| Tooltip | Dark card, 12px radius, shadow-md. Value (14px/600) + label (12px/400 muted). |
| Legend | Below chart. 12px/400. Color dot (8px) + label. Gap: 16px. |
| Loading | Rectangle skeleton pulse, matching chart dimensions |

### 3.10.4 Drill-Down Behavior

- Click chart segment (e.g., pie slice for "Tops") → Table filters to that category
- Click table row → Navigate to product detail or expand inline detail
- Breadcrumb updates: Reports > Sales > Tops category

---

## 3.11 Purchases & Purchase Orders

### 3.11.1 Layout

```
┌──────────┬────────────────────────────────────────────────────────────┐
│ SIDEBAR  │  PAGE HEADER                                               │
│          │  "Purchase Orders" (24/700)                                │
│          │  [+ Create PO] (primary)                                   │
│          ├────────────────────────────────────────────────────────────┤
│          │                                                            │
│          │  TABLE TOOLBAR                                            │
│          │  [🔍 Search PO#, supplier...] [Supplier ▼] [Status ▼]    │
│          │  [Date range ▼]                                           │
│          │                                                            │
│          │  PO TABLE                                                 │
│          │  ┌─────┬──────────┬──────────┬──────────┬──────┬────────┐│
│          │  │ PO# │ Supplier │ Date     │ Status   │Total │Actions ││
│          │  ├─────┼──────────┼──────────┼──────────┼──────┼────────┤│
│          │  │ 042 │ FashCorp │ 02/25/26 │ [Ordered]│$4.2K │ ⋮      ││
│          │  │ 041 │ TextilCo │ 02/20/26 │ [Received]│$2.8K│ ⋮      ││
│          │  │ 040 │ FashCorp │ 02/15/26 │ [Draft]  │$1.5K │ ⋮      ││
│          │  └─────┴──────────┴──────────┴──────────┴──────┴────────┘│
│          │                                                            │
│          │  PAGINATION                                               │
└──────────┴────────────────────────────────────────────────────────────┘
```

### 3.11.2 PO Status Badges

| Status | Badge Color | Actions Available |
|:-------|:------------|:------------------|
| Draft | Neutral (gray) | Edit, Submit, Delete |
| Ordered | Info (blue) | View, Receive Goods, Cancel |
| Partial | Warning (yellow) | View, Continue Receiving |
| Received | Success (green) | View, Close |
| Closed | Neutral (gray) | View only |
| Cancelled | Error (red) | View only |

### 3.11.3 Create/Edit PO Form

Full-page form (replaces table view) or large modal (800px).

| Section | Fields |
|:--------|:-------|
| Header | Supplier (searchable select), Destination store (select), Expected date (date picker) |
| Line Items | Table: Product (search/scan) + Variant + Qty + Cost/unit + Line total. "Add Line" button. |
| Summary | Subtotal, Tax, Total. Read-only calculated. |
| Notes | Optional textarea |
| Actions | "Save as Draft" (secondary), "Submit Order" (primary), "Cancel" |

---

## 3.12 Suppliers

### 3.12.1 Layout

```
┌──────────┬────────────────────────────────────────────────────────────┐
│ SIDEBAR  │  PAGE HEADER                                               │
│          │  "Suppliers" (24/700)                                      │
│          │  [+ Add Supplier] [Import Vendors] (primary/secondary)    │
│          ├────────────────────────────────────────────────────────────┤
│          │                                                            │
│          │  [🔍 Search supplier...]                                  │
│          │                                                            │
│          │  SUPPLIER TABLE                                           │
│          │  ┌──────────┬──────────┬──────┬───────┬──────┬──────────┐│
│          │  │ Name     │ Contact  │Prodts│ Perf  │ Last │ Actions  ││
│          │  ├──────────┼──────────┼──────┼───────┼──────┼──────────┤│
│          │  │ FashCorp │ j@fash.. │  45  │ ★4.5  │02/20 │ ⋮        ││
│          │  └──────────┴──────────┴──────┴───────┴──────┴──────────┘│
│          │                                                            │
└──────────┴────────────────────────────────────────────────────────────┘
```

### 3.12.2 Supplier Detail (Modal or Drawer)

| Tab | Content |
|:----|:--------|
| Info | Name, contact, address, payment terms. Editable form. |
| Catalog | Synced products table. [Sync Now] button. Last sync date. |
| Performance | Delivery on-time %, Quality rating, Average lead time. Mini charts. |
| Purchase History | PO table filtered to this supplier. |

### 3.12.3 Performance Metrics Display

| Metric | Display | Color Logic |
|:-------|:--------|:------------|
| On-time delivery | Percentage + progress bar | >= 90%: green, 70-89%: yellow, < 70%: red |
| Quality rating | Stars (1-5) + number | >= 4: green, 3-3.9: yellow, < 3: red |
| Avg lead time | Days + trend arrow | Comparison to previous period |

---

## 3.13 Pricing, Discounts & Promotions

### 3.13.1 Layout

```
┌──────────┬────────────────────────────────────────────────────────────┐
│ SIDEBAR  │  PAGE HEADER                                               │
│          │  "Pricing & Promotions" (24/700)                          │
│          │  [+ Add Promotion] [+ Add Coupon] (primary)               │
│          ├────────────────────────────────────────────────────────────┤
│          │                                                            │
│          │  TABS: [Price Book] [Promotions] [Coupons] [Discount Rules]│
│          │                                                            │
│          │  (Content per tab — see below)                            │
│          │                                                            │
└──────────┴────────────────────────────────────────────────────────────┘
```

### 3.13.2 Price Book Tab

| Element | Spec |
|:--------|:-----|
| Store selector | "Pricing for: [All Stores ▼]" |
| Table columns | Product / Category / Base Price / Store Override / Effective Price |
| Inline edit | Click price cell to edit. Enter to save. |
| Bulk edit | Select rows → "Set Price" bulk action |

### 3.13.3 Promotions Tab

| Column | Content |
|:-------|:--------|
| Name | Promotion name (14px/500) |
| Type | Badge: % Off, $ Off, BOGO, Bundle |
| Scope | Product / Category / Cart |
| Dates | Start – End. "Active" if current. |
| Status | Active (green), Scheduled (blue), Expired (gray), Paused (yellow) |
| Value | Discount amount/percentage |
| Actions | Edit, Pause/Resume, Duplicate, Delete |

### 3.13.4 Create Promotion Modal

| Field | Type |
|:------|:-----|
| Name | Text input |
| Type | Select: Percentage Off, Dollar Off, BOGO, Bundle |
| Value | Number input (% or $, based on type) |
| Scope | Select: All Products, Specific Category, Specific Products (multi-select) |
| Date range | Start date + End date (date pickers) |
| Store | Select: All Stores or specific (multi-select) |
| Auto-apply | Toggle: Yes/No. If Yes, applies automatically at POS. |
| Conditions | Optional: Min cart value, Min qty, Customer tier |

### 3.13.5 Coupons Tab

| Column | Content |
|:-------|:--------|
| Code | Monospace, bold. "SUMMER20" |
| Discount | % or $ value |
| Usage | X / Y used (progress bar if limited) |
| Expiry | Date. Red if < 7 days. |
| Status | Active / Expired / Depleted |
| Actions | Edit, Copy Code, Deactivate, Delete |

---

## 3.14 Returns & Exchanges

### 3.14.1 Layout

```
┌──────────┬────────────────────────────────────────────────────────────┐
│ SIDEBAR  │  PAGE HEADER                                               │
│          │  "Returns & Exchanges" (24/700)                           │
│          │  [+ New Return] (primary)                                  │
│          ├────────────────────────────────────────────────────────────┤
│          │                                                            │
│          │  TABLE TOOLBAR                                            │
│          │  [🔍 Search return#, sale#...] [Status ▼] [Reason ▼]     │
│          │  [Date range ▼]                                           │
│          │                                                            │
│          │  RETURNS TABLE                                            │
│          │  ┌──────┬──────────┬──────────┬──────┬────────┬─────────┐│
│          │  │ Ret# │Orig Sale │ Customer │Reason│ Amount │ Status  ││
│          │  ├──────┼──────────┼──────────┼──────┼────────┼─────────┤│
│          │  │ R-08 │ S-0421   │ John D   │Wrong │ $45    │Refunded ││
│          │  │      │          │          │Size  │        │         ││
│          │  └──────┴──────────┴──────────┴──────┴────────┴─────────┘│
│          │                                                            │
└──────────┴────────────────────────────────────────────────────────────┘
```

### 3.14.2 New Return Flow (Multi-Step Modal)

**Step 1: Find Original Sale**

| Element | Spec |
|:--------|:-----|
| Search input | "Enter Sale ID or scan receipt..." (48px h, auto-focus) |
| Results | Sale found: display Order ID, Date, Items, Total. |
| Not found | Error state: "Sale not found. Check the ID and try again." |

**Step 2: Select Items**

| Element | Spec |
|:--------|:-----|
| Item list | Checkboxes for each line item. Qty selector for partial return. |
| Item row | Product + Variant + Qty purchased + Qty to return (number input, max = purchased) |

**Step 3: Return Details**

| Field | Spec |
|:------|:-----|
| Reason | Required select: Wrong Size, Defective, Changed Mind, Not as Described, Other |
| Condition | Required select: Like New (restock), Defective, Altered, Damaged |
| Authorization | If total > threshold: "Requires manager approval" banner. Manager PIN/password input. |
| Notes | Optional textarea |

**Step 4: Process**

| Action | Spec |
|:-------|:-----|
| Refund to original method | Default option. Shows method + amount. |
| Store credit | Alternative. Creates credit on customer account. |
| Exchange | Opens new POS sale with return credit applied. |

### 3.14.3 Return Status Badges

| Status | Color |
|:-------|:------|
| Pending | Warning (yellow) |
| Approved | Info (blue) |
| Refunded | Success (green) |
| Exchanged | Primary (purple) |
| Denied | Error (red) |

---

## 3.15 Users, Roles & Security

### 3.15.1 Layout

```
┌──────────┬────────────────────────────────────────────────────────────┐
│ SIDEBAR  │  PAGE HEADER                                               │
│          │  "Users & Roles" (24/700)                                 │
│          │  [+ Add User] (primary)                                    │
│          ├────────────────────────────────────────────────────────────┤
│          │                                                            │
│          │  TABS: [Users] [Roles & Permissions]                      │
│          │                                                            │
│          │  USERS TABLE                                              │
│          │  ┌──────────┬───────┬──────┬──────┬──────┬──────────────┐│
│          │  │ User     │ Email │ Role │Store │Status│ Actions      ││
│          │  ├──────────┼───────┼──────┼──────┼──────┼──────────────┤│
│          │  │ 👤 Admin │ a@... │Admin │ All  │Active│ ⋮            ││
│          │  │ 👤 Jane  │ j@... │Mgr   │ Main │Active│ ⋮            ││
│          │  │ 👤 Mike  │ m@... │Cash  │ Mall │Inact │ ⋮            ││
│          │  └──────────┴───────┴──────┴──────┴──────┴──────────────┘│
│          │                                                            │
└──────────┴────────────────────────────────────────────────────────────┘
```

### 3.15.2 Add/Edit User Modal

| Field | Spec |
|:------|:-----|
| Name | Text input, required |
| Email | Email input, required, validated |
| Password | Password input (create only). Min 8 chars, complexity indicator. |
| Role | Select: Admin, Manager, Cashier |
| Store | Select (or multi-select for admin): Assign to store(s) |
| Status | Toggle: Active / Inactive |
| Actions (edit) | "Reset Password" (secondary), "Deactivate" (danger ghost) |

### 3.15.3 Roles & Permissions Tab

| Element | Spec |
|:--------|:-----|
| Role cards | 3 cards: Admin, Manager, Cashier. Each shows permission count. Click to expand. |
| Permission matrix | Table: Feature (rows) x Actions (columns: View, Create, Edit, Delete). Checkboxes. |
| Custom role | "Create Custom Role" button (future). |

**Permission Matrix Layout:**

| Feature | View | Create | Edit | Delete |
|:--------|:-----|:-------|:-----|:-------|
| Dashboard | ☑ | — | — | — |
| POS | ☑ | ☑ | ☑ | ☑ |
| Products | ☑ | ☑ | ☑ | ☑ |
| Inventory | ☑ | ☑ | ☑ | ☐ |
| Customers | ☑ | ☑ | ☑ | ☐ |
| Reports | ☑ | — | — | — |
| ... | ... | ... | ... | ... |

Cells are checkboxes. Admin: all checked. Manager/Cashier: limited. Gray disabled checkboxes for non-applicable combinations (e.g., "Create" on Dashboard).

---

## 3.16 Integrations

### 3.16.1 Layout

```
┌──────────┬────────────────────────────────────────────────────────────┐
│ SIDEBAR  │  PAGE HEADER                                               │
│          │  "Integrations" (24/700)                                   │
│          ├────────────────────────────────────────────────────────────┤
│          │                                                            │
│          │  INTEGRATION CARDS GRID (3 columns)                       │
│          │                                                            │
│          │  ┌──────────────┐ ┌──────────────┐ ┌──────────────┐      │
│          │  │ 🏦 Accounting│ │ 🛒 Shopify   │ │ 💳 Payments  │      │
│          │  │              │ │              │ │              │      │
│          │  │ QuickBooks   │ │ Product sync │ │ Stripe       │      │
│          │  │ [Connected✓] │ │ [Connect →]  │ │ [Connected✓] │      │
│          │  └──────────────┘ └──────────────┘ └──────────────┘      │
│          │  ┌──────────────┐ ┌──────────────┐ ┌──────────────┐      │
│          │  │ 📧 Email/SMS │ │ 📊 Analytics │ │ 🛍 WooCommerce│     │
│          │  │              │ │              │ │              │      │
│          │  │ SendGrid     │ │ Power BI     │ │ Order sync   │      │
│          │  │ [Configure →]│ │ [Connect →]  │ │ [Connect →]  │      │
│          │  └──────────────┘ └──────────────┘ └──────────────┘      │
│          │                                                            │
└──────────┴────────────────────────────────────────────────────────────┘
```

### 3.16.2 Integration Card Spec

| Property | Value |
|:---------|:------|
| Size | Min 280px wide, auto height |
| Padding | 24px |
| Radius | 12px |
| BG | `--bg-card` |
| Logo | 48x48px top-left. Service logo/icon. |
| Title | 16px/600 `--text-primary` |
| Description | 14px/400 `--text-secondary`. 2 lines max. |
| Status | Badge: Connected (green), Not Connected (gray), Error (red) |
| CTA | "Connect" (primary SM) or "Configure" (secondary SM) or "Connected" (success ghost with check) |

### 3.16.3 Integration Detail (Expanded or Navigate)

| Section | Content |
|:--------|:--------|
| Connection | API key / OAuth flow. Status indicator. "Disconnect" danger ghost. |
| Sync settings | Frequency (real-time / hourly / daily). Entity selection (products, orders, customers). |
| Sync log | Recent sync table: Time, Direction, Records, Status. |
| Test | "Test Connection" button. Shows success/failure result. |

---

## 3.17 Audit Log

### 3.17.1 Layout

```
┌──────────┬────────────────────────────────────────────────────────────┐
│ SIDEBAR  │  PAGE HEADER                                               │
│          │  "Audit Log" (24/700)                                     │
│          │  [Export] (secondary)                                      │
│          ├────────────────────────────────────────────────────────────┤
│          │                                                            │
│          │  FILTER BAR                                               │
│          │  [Date range ▼] [User ▼] [Action type ▼] [Store ▼]      │
│          │                                                            │
│          │  LOG TABLE                                                │
│          │  ┌──────────────┬──────┬──────────┬──────────┬──────────┐│
│          │  │ Timestamp    │ User │ Action   │ Entity   │ Details  ││
│          │  ├──────────────┼──────┼──────────┼──────────┼──────────┤│
│          │  │ 02/27 14:32  │ JD   │ Sale     │ #S-0421  │ $145.80  ││
│          │  │ 02/27 14:28  │ JD   │ Adj.Stock│ TSH-BLU  │ +10 units││
│          │  │ 02/27 13:15  │ Admin│ Settings │ Tax rate │ 8% → 9%  ││
│          │  └──────────────┴──────┴──────────┴──────────┴──────────┘│
│          │                                                            │
│          │  PAGINATION                                               │
└──────────┴────────────────────────────────────────────────────────────┘
```

### 3.17.2 Action Type Badges

| Action | Badge Color | Icon |
|:-------|:------------|:-----|
| Sale | Success (green) | `ShoppingCart` |
| Return | Error (red) | `RotateCcw` |
| Stock Adjustment | Info (blue) | `Package` |
| Price Change | Warning (yellow) | `DollarSign` |
| User Created | Primary (purple) | `UserPlus` |
| Settings Change | Neutral (gray) | `Settings` |
| Login | Neutral | `LogIn` |
| Login Failed | Error | `AlertTriangle` |

### 3.17.3 Log Detail Expansion

Click row to expand inline:

| Property | Value |
|:---------|:------|
| Expanded section | Below row, same width. BG: `rgba(255,255,255,0.02)`. Padding: 16px 20px. |
| Content | Before/After values in 2-column layout. "Changed by: User (Role) at Store." |
| JSON view | Toggle for raw payload view (monospace, 12px). |

---

## 3.18 Settings & Backup

### 3.18.1 Layout

```
┌──────────┬────────────────────────────────────────────────────────────┐
│ SIDEBAR  │  PAGE HEADER                                               │
│          │  "Settings" (24/700)                                      │
│          ├────────────────────────────────────────────────────────────┤
│          │                                                            │
│          │  SETTINGS NAV (left, 200px) + CONTENT (right)             │
│          │  ┌──────────────────┬─────────────────────────────────┐   │
│          │  │ General          │  GENERAL SETTINGS                │   │
│          │  │ Tax / VAT        │                                  │   │
│          │  │ Multi-Store      │  Store Name:                     │   │
│          │  │ Receipt          │  [PMS Downtown            ]      │   │
│          │  │ Backup & Recovery│                                  │   │
│          │  │ Data Export      │  Currency:                       │   │
│          │  │                  │  [USD - US Dollar ▼]             │   │
│          │  │                  │                                  │   │
│          │  │                  │  Timezone:                       │   │
│          │  │                  │  [America/New_York ▼]            │   │
│          │  │                  │                                  │   │
│          │  │                  │  [Save Changes] (primary)        │   │
│          │  └──────────────────┴─────────────────────────────────┘   │
│          │                                                            │
└──────────┴────────────────────────────────────────────────────────────┘
```

### 3.18.2 Settings Sections

| Section | Fields |
|:--------|:-------|
| **General** | Store name, Currency (select), Timezone (select), Language |
| **Tax / VAT** | Tax enabled (toggle), Tax rate (number), Tax-inclusive pricing (toggle), Tax rules table |
| **Multi-Store** | Store list table: Name, Address, Active toggle. [+ Add Store]. |
| **Receipt** | Logo upload (120x60px), Store name on receipt (toggle), Footer text (textarea), Email template preview |
| **Backup & Recovery** | Last backup: date + status badge. Schedule: Daily/Weekly (select). [Backup Now] (primary). Restore: [Select backup file]. Warning banner. |
| **Data Export** | Export all data (CSV/JSON). Entity selection checkboxes. [Start Export] (primary). Download link when ready. |

### 3.18.3 Settings Nav (Left Panel)

| Property | Value |
|:---------|:------|
| Width | 200px |
| Item height | 40px |
| Item font | 14px/500 |
| Active | BG: `--color-primary-subtle`. Text: `--color-primary`. Left border: 3px `--color-primary`. |
| Inactive | Text: `--text-secondary`. Hover: `rgba(255,255,255,0.04)`. |

---

## 3.19 Expenses

### 3.19.1 Layout

```
┌──────────┬────────────────────────────────────────────────────────────┐
│ SIDEBAR  │  PAGE HEADER                                               │
│          │  "Expenses" (24/700)                                      │
│          │  [+ Add Expense] (primary)  [Export] (secondary)          │
│          ├────────────────────────────────────────────────────────────┤
│          │                                                            │
│          │  SUMMARY CARDS (3 columns)                                │
│          │  ┌──────────────┐ ┌──────────────┐ ┌──────────────┐      │
│          │  │ Total This   │ │ vs Last      │ │ Top Category │      │
│          │  │ Month        │ │ Month        │ │              │      │
│          │  │ $8,420       │ │ +12%  ↗      │ │ Rent: $3,200 │      │
│          │  │ Orange accent│ │              │ │              │      │
│          │  └──────────────┘ └──────────────┘ └──────────────┘      │
│          │                                                            │
│          │  TABLE TOOLBAR                                            │
│          │  [🔍 Search...] [Category ▼] [Date range ▼]              │
│          │                                                            │
│          │  EXPENSE TABLE                                            │
│          │  ┌──────────┬──────────┬──────────┬──────┬──────┬───────┐│
│          │  │ Date     │ Category │ Descript.│Amount│Recpt │Actions││
│          │  ├──────────┼──────────┼──────────┼──────┼──────┼───────┤│
│          │  │ 02/27/26 │ Rent     │ March    │$3200 │ 📎   │ ⋮     ││
│          │  │ 02/25/26 │ Supplies │ Bags...  │ $180 │ 📎   │ ⋮     ││
│          │  └──────────┴──────────┴──────────┴──────┴──────┴───────┘│
│          │                                                            │
│          │  PAGINATION                                               │
└──────────┴────────────────────────────────────────────────────────────┘
```

### 3.19.2 Add Expense Modal

| Field | Type |
|:------|:-----|
| Date | Date picker, default today |
| Category | Select: Rent, Utilities, Supplies, Payroll, Marketing, Maintenance, Insurance, Other |
| Description | Text input |
| Amount | Number input, prefix "$", 2 decimal places |
| Receipt | File upload zone. Accepts image/PDF. Preview thumbnail. |
| Notes | Optional textarea |

---

# PART 4: INTERACTION PATTERNS & MICRO-INTERACTIONS

---

## 4.1 Barcode Scan Flow

| Step | Duration | Visual |
|:-----|:---------|:-------|
| 1. Barcode entered | 0ms | Input value appears |
| 2. Processing | 50–200ms | Subtle loading indicator on input (right side spinner) |
| 3a. Found (single variant) | 0ms | Input clears. Cart item row flashes green (`rgba(34,197,94,0.15)`) for 600ms. Quantity badge increments. |
| 3b. Found (multi-variant) | 0ms | Input clears. Variant selector modal opens (300ms fade+scale). |
| 3c. Not found | 0ms | Input border flashes red (300ms). Error toast: "Product not found". Input value preserved for correction. |
| 4. Input re-focus | 100ms | Barcode input auto-focuses and auto-selects for next scan |

**CSS Keyframes:**
```css
@keyframes scanFlashGreen {
  0% { background-color: rgba(34, 197, 94, 0.15); }
  100% { background-color: transparent; }
}
/* Duration: 600ms, ease-out */

@keyframes scanFlashRed {
  0%, 50% { border-color: #ef4444; }
  100% { border-color: rgba(255,255,255,0.06); }
}
/* Duration: 300ms */
```

## 4.2 Cart Add Animation

| Step | Property | Value |
|:-----|:---------|:------|
| New item appears | Animation | `slideInFromTop 200ms ease-out`. From `translateY(-10px), opacity: 0` to normal. |
| Quantity increment | Animation | Quantity number: `scaleUp 150ms ease-spring`. From `scale(1.3)` to `scale(1)`. |
| Item removed | Animation | `slideOutRight 200ms ease-in`. To `translateX(20px), opacity: 0`. Height collapses 200ms after. |
| Total update | Animation | Total value: `pulse 300ms`. Brief scale to 1.05 and back. |

## 4.3 Payment Processing States

| State | Visual |
|:------|:-------|
| Idle | Payment method buttons visible. "Complete Sale" ready. |
| Processing | Full overlay on modal body. Spinner (32px) centered + "Processing..." text (16px/500). All buttons disabled. |
| Success | Spinner replaced by animated checkmark (scale from 0 to 1, 400ms, spring ease). Green. "Payment approved!" text. |
| Failed | Spinner replaced by animated X (same animation, red). "Payment declined" text. "Try Again" button appears. |
| Transition to receipt | After 1.5s on success, modal content crossfades to receipt view (300ms). |

## 4.4 Offline Mode Indicator

| State | Visual |
|:------|:-------|
| Online | No indicator visible |
| Connection lost | Yellow banner slides down (200ms). `WifiOff` icon + warning text. Pulsing dot animation. |
| Offline sale | Toast: "Sale saved offline. Will sync when connected." (persists 5s). |
| Reconnecting | Banner text changes: "Reconnecting..." + spinner icon. |
| Reconnected | Banner turns green: "Back online. Syncing X transactions..." Progress bar (0-100%). |
| Sync complete | Green toast: "All transactions synced successfully." Banner fades out (300ms). |

## 4.5 Toast Notification System

| Trigger | Type | Message Pattern | Duration |
|:--------|:-----|:----------------|:---------|
| Sale complete | Success | "Sale #XXX completed — $XXX.XX" | 5s |
| Item added to cart | Info (subtle) | "Added: Product Name" | 3s |
| Product saved | Success | "Product saved successfully" | 5s |
| Stock adjusted | Success | "Stock updated: +10 units" | 5s |
| Validation error | Error | "Please fill in all required fields" | Persistent |
| Network error | Error | "Unable to connect. Check your connection." | Persistent |
| Promo applied | Success | "SUMMER20 applied — $15.00 off" | 5s |
| Promo invalid | Warning | "Coupon code not valid or expired" | 5s |

## 4.6 Modal Transitions

**Open:**
```css
/* Overlay */
@keyframes overlayFadeIn {
  from { opacity: 0; }
  to { opacity: 1; }
}
/* Duration: 300ms, ease-out */

/* Panel */
@keyframes modalSlideIn {
  from { opacity: 0; transform: scale(0.95) translateY(10px); }
  to { opacity: 1; transform: scale(1) translateY(0); }
}
/* Duration: 400ms, ease-out */
```

**Close:**
```css
@keyframes modalSlideOut {
  from { opacity: 1; transform: scale(1); }
  to { opacity: 0; transform: scale(0.95); }
}
/* Duration: 200ms, ease-in */
```

## 4.7 Table Row Interactions

| Interaction | Animation |
|:------------|:----------|
| Hover | Background color transition, 150ms |
| Select (checkbox) | Background: `--color-primary-subtle`. Left border: 3px primary. 150ms. |
| Multi-select | Bulk bar slides down from top, 200ms ease-out |
| Sort column | Arrow icon rotates 180deg, 200ms. Table content fades and replaces, 200ms. |
| Expand row | Row expands downward. Content slides in, 200ms ease-out. Chevron icon rotates 90deg. |
| Delete row | Row slides right + fades out, 200ms. Remaining rows slide up to fill gap, 200ms. |

## 4.8 Page Transitions

| Transition | Animation |
|:-----------|:----------|
| Navigate between pages | Content area: fade out (150ms) → fade in (150ms). Sidebar highlight slides to new item. |
| Tab switch | Tab content: crossfade (200ms). Active indicator slides horizontally (200ms). |
| Drawer open (right) | Overlay fades in (200ms). Panel slides in from right (300ms, ease-out). |
| Drawer close | Panel slides out right (200ms). Overlay fades out (200ms). |

---

# PART 5: RESPONSIVE BREAKPOINT MATRIX

---

## 5.1 Complete Breakpoint Matrix

| Screen | Desktop XL (1440+) | Desktop (1280) | Laptop (1024) | Tablet (768) | Mobile (320) |
|:-------|:--------------------|:---------------|:--------------|:-------------|:-------------|
| **Sidebar** | 260px expanded | 260px expanded | 72px collapsed | Hidden, hamburger | Hidden, hamburger |
| **Top bar** | Full | Full | Full | Full, + hamburger | Full, + hamburger |
| **Login** | 420px card centered | 420px card centered | 420px card centered | 420px card centered | Full width, 24px pad |
| **Dashboard KPIs** | 4 columns | 4 columns | 2 columns (2 rows) | 2 columns | 1 column |
| **Dashboard content** | 2-col (60/40) | 2-col (60/40) | 2-col (60/40) | 1-col stacked | 1-col stacked |
| **POS** | 60/40 split | 55/45 split | 55/45 split | Products + bottom sheet cart | Tab toggle Products/Cart |
| **POS products** | 4-col grid | 4-col grid | 3-col grid | 2-col grid | 2-col grid |
| **Products catalog** | Master-detail 40/60 | Master-detail 40/60 | Master-detail 35/65 | Full-screen navigation | Full-screen navigation |
| **Inventory table** | All columns | All columns | Hide Barcode, Reorder | Hide Barcode, Reorder, Unit | Stacked card view |
| **Reports charts** | 2-col charts | 2-col charts | 2-col charts | 1-col stacked | 1-col stacked |
| **Reports table** | All columns | All columns | Scroll horizontal | Scroll horizontal | Stacked card view |
| **Customer detail** | Right drawer 480px | Right drawer 480px | Right drawer 400px | Full-screen overlay | Full-screen overlay |
| **Modals** | Centered, max-width | Centered, max-width | Centered, max-width | Nearly full width (16px margin) | Full screen |
| **Settings** | Left nav + content | Left nav + content | Left nav + content | Tabs replace left nav | Tabs replace left nav |

## 5.2 Mobile Navigation Pattern

For screens < 1024px when sidebar is hidden:

| Element | Spec |
|:--------|:-----|
| Hamburger | Top-left of top bar. Opens sidebar as full-height overlay (left, 280px, with dark overlay behind). |
| Close | X button within overlay, or click overlay background. |
| POS bottom bar | Only on POS screen at < 768px. Fixed bottom. Height: 56px. Tabs: [Products] [Cart (X)]. |

## 5.3 Touch Target Minimums

| Context | Min Touch Target | Used In |
|:--------|:-----------------|:--------|
| POS buttons | 56x56px | Product tiles, payment methods, qty +/- |
| POS Pay button | 64px height, full width | Pay CTA |
| Standard buttons | 40x40px | Toolbar actions, icon buttons |
| Table row actions | 32x32px | Edit, delete icons |
| Nav items | 44px height, full width | Sidebar items |
| Checkboxes (mobile) | 44x44px touch area (18px visual) | Table select |

## 5.4 Responsive Typography Adjustments

| Token | Desktop | Tablet | Mobile |
|:------|:--------|:-------|:-------|
| `--text-display` (POS total) | 32px | 28px | 24px |
| `--text-h1` (page title) | 24px | 22px | 20px |
| `--text-h2` | 18px | 18px | 16px |
| `--text-body` | 14px | 14px | 14px |
| `--text-caption` | 12px | 12px | 12px |

---

# APPENDIX

---

## A.1 CSS Custom Properties (Complete)

```css
:root {
  /* Colors - Backgrounds */
  --bg-page: #0a0a0f;
  --bg-sidebar: rgba(20, 20, 30, 0.95);
  --bg-panel: rgba(25, 25, 40, 0.6);
  --bg-card: rgba(35, 35, 50, 0.8);
  --bg-card-hover: rgba(40, 40, 60, 0.9);
  --bg-input: rgba(15, 15, 25, 0.6);
  --bg-overlay: rgba(0, 0, 0, 0.6);
  --bg-tooltip: rgba(50, 50, 70, 0.95);
  --bg-dropdown: rgba(30, 30, 48, 0.98);

  /* Colors - Primary */
  --color-primary: #8b5cf6;
  --color-primary-hover: #7c3aed;
  --color-primary-active: #6d28d9;
  --color-primary-light: #a78bfa;
  --color-primary-subtle: rgba(139, 92, 246, 0.12);
  --color-primary-ghost: rgba(139, 92, 246, 0.06);

  /* Colors - Semantic */
  --color-success: #22c55e;
  --color-success-subtle: rgba(34, 197, 94, 0.12);
  --color-warning: #eab308;
  --color-warning-subtle: rgba(234, 179, 8, 0.12);
  --color-error: #ef4444;
  --color-error-subtle: rgba(239, 68, 68, 0.12);
  --color-info: #3b82f6;
  --color-info-subtle: rgba(59, 130, 246, 0.12);

  /* Colors - Accents */
  --accent-teal: #14b8a6;
  --accent-green: #22c55e;
  --accent-orange: #f97316;
  --accent-yellow: #eab308;
  --accent-pink: #ec4899;
  --accent-blue: #3b82f6;

  /* Colors - Text */
  --text-primary: #ffffff;
  --text-secondary: rgba(255, 255, 255, 0.8);
  --text-muted: rgba(255, 255, 255, 0.6);
  --text-disabled: rgba(255, 255, 255, 0.3);

  /* Colors - Borders */
  --border-default: rgba(255, 255, 255, 0.06);
  --border-hover: rgba(255, 255, 255, 0.12);
  --border-focus: #8b5cf6;
  --border-error: #ef4444;

  /* Typography */
  --font-family: 'Inter', -apple-system, BlinkMacSystemFont, sans-serif;
  --text-display: 700 32px/40px var(--font-family);
  --text-h1: 700 24px/32px var(--font-family);
  --text-h2: 600 18px/28px var(--font-family);
  --text-h3: 600 16px/24px var(--font-family);
  --text-body: 400 14px/22px var(--font-family);
  --text-body-medium: 500 14px/22px var(--font-family);
  --text-caption: 400 12px/18px var(--font-family);
  --text-caption-bold: 600 12px/18px var(--font-family);
  --text-tiny: 500 10px/14px var(--font-family);

  /* Spacing */
  --space-2: 2px;
  --space-4: 4px;
  --space-6: 6px;
  --space-8: 8px;
  --space-12: 12px;
  --space-16: 16px;
  --space-20: 20px;
  --space-24: 24px;
  --space-32: 32px;
  --space-40: 40px;
  --space-48: 48px;
  --space-64: 64px;

  /* Radius */
  --radius-xs: 4px;
  --radius-sm: 8px;
  --radius-md: 12px;
  --radius-lg: 16px;
  --radius-xl: 24px;
  --radius-full: 9999px;

  /* Shadows */
  --shadow-sm: 0 1px 3px rgba(0, 0, 0, 0.2);
  --shadow-md: 0 2px 8px rgba(0, 0, 0, 0.2);
  --shadow-lg: 0 8px 24px rgba(0, 0, 0, 0.3);
  --shadow-panel: 0 0 60px rgba(139, 92, 246, 0.06);
  --shadow-card-hover: 0 4px 20px rgba(0, 0, 0, 0.3);
  --shadow-focus: 0 0 0 3px rgba(139, 92, 246, 0.25);

  /* Z-Index */
  --z-base: 0;
  --z-dropdown: 100;
  --z-sticky: 200;
  --z-sidebar: 300;
  --z-overlay: 400;
  --z-modal: 500;
  --z-toast: 600;
  --z-tooltip: 700;

  /* Animation */
  --ease-default: cubic-bezier(0.4, 0, 0.2, 1);
  --ease-in: cubic-bezier(0.4, 0, 1, 1);
  --ease-out: cubic-bezier(0, 0, 0.2, 1);
  --ease-spring: cubic-bezier(0.34, 1.56, 0.64, 1);
  --duration-instant: 100ms;
  --duration-fast: 150ms;
  --duration-normal: 200ms;
  --duration-moderate: 300ms;
  --duration-slow: 400ms;
}
```

## A.2 Figma Setup Notes

### Page Organization

| Page | Content |
|:-----|:--------|
| Cover | Project name, version, date |
| Tokens | Color swatches, type samples, spacing rulers, radius examples |
| Components | Component library with all variants and states |
| Login | Login screen at all breakpoints |
| Dashboard | Dashboard at all breakpoints |
| POS | POS checkout + Payment modal at all breakpoints |
| Products | Product list + detail at all breakpoints |
| Inventory | Inventory + Stock transfer + Receiving at all breakpoints |
| Customers | Customer list + detail drawer at all breakpoints |
| Reports | Reports with chart examples at all breakpoints |
| Operations | Purchases, Suppliers, Pricing, Returns at all breakpoints |
| Admin | Users, Integrations, Audit Log, Settings, Expenses at all breakpoints |
| Flows | User flow diagrams (wireflow) |
| Interactions | Micro-interaction storyboards |

### Component Naming Convention

```
Category / ComponentName / Variant / State
```

Examples:
- `Button / Primary / MD / Default`
- `Button / Primary / MD / Hover`
- `Input / Text / Default / Focus`
- `Card / Metric / Teal / Hover`
- `Badge / Status / Success / Default`
- `Table / Row / Standard / Selected`
- `Modal / Form / Medium / Default`
- `Nav / SidebarItem / Active / Default`

### Auto Layout Rules

| Component | Direction | Padding | Gap |
|:----------|:----------|:--------|:----|
| Button | Horizontal | 16px H, 0 V | 8px (icon+text) |
| Card | Vertical | 24px all | 16px |
| Nav item | Horizontal | 12px V, 16px H | 12px |
| Table row | Horizontal | 12px V, 20px H | 0 (fixed columns) |
| Form field | Vertical | 0 | 6px (label+input+helper) |
| Modal | Vertical | 0 | 0 (header+body+footer) |
| Toast | Horizontal | 12px V, 16px H | 12px |
| Page | Vertical | 32px | 24px |

---

*End of PMS UI/UX Design Specification v1.0. This document is the definitive reference for Figma design and Angular 20 frontend implementation.*
