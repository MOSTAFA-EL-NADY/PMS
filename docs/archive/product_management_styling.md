# Product Management — Styling Guidelines

> **Archived — original specification, not the current system.** Written before or early in development (2023–2026). The code, `CLAUDE.md`, the `PMS_Memory/` vault and `docs/user-guide/` describe PMS as it is built; where this file disagrees with them, it is out of date.

**Multi-Tenant SaaS — Product Management Dashboard & POS**

---

# Styling Guidelines Document: Product Management Web Application

## 1. Introduction & Philosophy

This document outlines the styling standards for the multi-tenant Product Management SaaS Dashboard and POS web application, encompassing design principles, color palette, typography, dynamic backgrounds, and core UI components. The primary goal is to create an interface that is **Minimalist, Functional, and optimized for speed**, particularly for the Point of Sale (POS) environment used by Cashiers. The styling applies consistently across all tenants.

**Core UX Focus Areas:**
1. **Minimalist & Functional:** Clean, high-contrast dark theme with limited visual noise, focusing only on actionable elements.
2. **Large Touch Targets:** Essential controls (Add to Cart, Payment, Quantity, Search) must be large and easily tappable.
3. **Speed & Clarity:** Immediate, unambiguous feedback on actions (e.g., successful scan, transaction complete).

---

## 2. Color Palette (Dark Theme)

The color palette uses a dark theme for reduced glare during long shifts and aligns with the template design system.

| Role | Token | Hex / RGBA | Usage |
| :--- | :--- | :--- | :--- |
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
| **Success** | Success | `#22c55e` | In-stock, success states, positive feedback |
| **Warning/Alert** | Warning | `#eab308` | Low-stock alerts, pending |
| **Danger/Negative** | Error | `#ef4444` | Out-of-stock, errors, delete, returns |
| **Info** | Info | `#3b82f6` | Neutral info, links |
| **Accent Teal** | Accent Teal | `#14b8a6` | Card accent, loyalty section |
| **Accent Green** | Accent Green | `#22c55e` | Card accent |
| **Accent Orange** | Accent Orange | `#f97316` | Revenue, expenses, card accent |
| **Accent Yellow** | Accent Yellow | `#eab308` | Card accent |
| **Accent Pink** | Accent Pink | `#ec4899` | Card accent |
| **Accent Blue** | Accent Blue | `#3b82f6` | Card accent |

**POS Specific Color Rules:**
* Transaction totals must use **Text Primary** and be highly visible (32px, bold).
* Error messages (e.g., invalid barcode) must use **Danger** color prominently.
* Status badges: In stock = Success, Low = Warning, Out = Danger.

---

## 3. Typography

**Font Family:** **Inter** (Google Fonts: `Inter:wght@400;500;600;700`), with **IBM Plex Sans Arabic** as the fallback for Arabic text. Latin text, SKUs and digits stay in Inter.

```html
<link href="https://fonts.googleapis.com/css2?family=Inter:wght@400;500;600;700&family=IBM+Plex+Sans+Arabic:wght@400;500;600;700&display=swap" rel="stylesheet">
```

```css
--font: 'Inter', 'IBM Plex Sans Arabic', -apple-system, BlinkMacSystemFont, sans-serif;
```

| Usage Context | Size (px) | Weight | Color | Notes |
| :--- | :--- | :--- | :--- | :--- |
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

## 4. Spacing Scale

| Token | Value | Usage |
| :--- | :--- | :--- |
| xs | 8px | Icon gaps, tight spacing |
| sm | 16px | Nav gaps, small padding |
| md | 24px | Section spacing, card padding |
| lg | 32px | Page padding, major gaps |
| xl | 48px | Hero, large sections |
| sidebar | 260px | Sidebar width |

---

## 5. Radius & Shadows

| Token | Value | Usage |
| :--- | :--- | :--- |
| Radius sm | 8px | Buttons, inputs |
| Radius md | 12px | Cards, panels |
| Radius lg | 16px | Sidebar, modals |
| Card shadow | `0 0 60px rgba(139, 92, 246, 0.06)` | Main panels |
| Elevation | `0 2px 8px rgba(0,0,0,0.2)` | Elevated elements |

---

## 6. Iconography

Icons should be clean, line-based, and instantly recognizable (e.g., Lucide, Feather).

* **Size:** 18px or 24px standard.
* **Color:** **Text Muted** for inactive; **Primary** for active/selected.
* **Consistency:** Same stroke weight and style across all icons.

---

## 7. UI Component Guidelines

### 7.1. Buttons

| Type | Background | Border | Text | Size |
| :--- | :--- | :--- | :--- | :--- |
| **Primary** | `#8b5cf6` | none | white | Min 40px height (56px for POS) |
| **Primary Hover** | `#7c3aed` | none | white | — |
| **Secondary** | transparent | 1px `rgba(255,255,255,0.2)` | white | Medium/Large |
| **Ghost** | transparent | none | Text Primary | Small, table actions |
| **Danger** | `#ef4444` | none | white | Medium/Large |
| **Premium** | `linear-gradient(135deg, #8b5cf6, #7c3aed)` | none | white | Optional accent |

**POS Checkout Rule:** The "Pay" button must be the largest and most prominent element during payment.

### 7.2. Input Fields & Forms

* **Borders:** 1px `rgba(255,255,255,0.06)` default.
* **Focus:** Border switches to **Primary**; optional subtle glow.
* **Height:** 40px.
* **Radius:** 8px.
* **Labels:** Above field, 12px caption, Text Muted.
* **Search (POS):** Large input, auto-focus on load.

### 7.3. Cards

* **Base:** `rgba(35, 35, 50, 0.8)`, 14px radius, 24px padding.
* **Border:** 1px `rgba(255,255,255,0.06)`.
* **Accent:** Optional 3px left border — Teal, Green, Orange, Blue.
* **Hover:** `translateY(-2px)`, stronger shadow.
* **Featured card:** Purple gradient, larger, spans 2 cols × 2 rows.

### 7.4. Main Panel

* **Background:** `rgba(25, 25, 40, 0.6)`.
* **Border:** 1px `rgba(255,255,255,0.06)`.
* **Radius:** 16px.
* **Padding:** 32px.
* **Shadow:** `0 0 60px rgba(139, 92, 246, 0.06)`.

### 7.5. Sidebar

* **Width:** 260px.
* **Background:** `rgba(20, 20, 30, 0.95)`.
* **Border:** 1px `rgba(255,255,255,0.06)`.
* **Radius:** 16px.
* **Nav item:** 12px padding, 10px radius; active = purple tint + left accent.

### 7.6. Data Tables

* **Headers:** 12px, 600 weight, Text Muted.
* **Rows:** 14px body; zebra or hover highlight optional.
* **Actions:** Icon buttons in last column, compact.
* **Empty state:** Centered message + primary CTA.
* **Avoid striping in live POS transaction list.**

### 7.7. Modals

* **Overlay:** Dark, 60% opacity.
* **Panel:** Centered, 16px radius, max-width 480px (form) or 600px (confirm).
* **Header:** Title + close; optional subtitle.
* **Footer:** Primary + Secondary buttons right-aligned.

### 7.8. Badges

* **Status:** Pill shape — Success (green), Warning (yellow), Error (red).
* **Count:** Small circle or pill for nav items (e.g., low-stock count).

---

## 8. Dynamic Background (Documented for Implementation)

For landing, hero, or marketing sections where a rich background is desired.

### 8.1. Particle Canvas

| Property | Value |
| :--- | :--- |
| **Element** | `<canvas id="particle-canvas">` |
| **Position** | `fixed`, full viewport |
| **z-index** | 0 |
| **Particles** | ~180 dots |
| **Colors** | Purple, blue, white |
| **Motion** | Drift with velocity, bounce on edges |
| **Glow** | Radial gradient on larger particles |

### 8.2. Glow Overlay

| Property | Value |
| :--- | :--- |
| **Position** | `fixed`, full viewport |
| **z-index** | 1 |
| **pointer-events** | none |
| **Effect** | Radial gradients for purple/blue haze |
| **Example** | `radial-gradient(ellipse 80% 50% at 50% -20%, rgba(120, 80, 200, 0.2), transparent)` |

### 8.3. Floating Cards (Hero Decoration)

| Property | Value |
| :--- | :--- |
| **Background** | `rgba(30, 30, 45, 0.8)` |
| **backdrop-filter** | `blur(8px)` |
| **Radius** | 12px |
| **Border** | 1px `rgba(255,255,255,0.08)` |
| **Content** | Icon + 3 line placeholders |
| **Position** | Absolute, placed around hero |

### 8.4. Layer Stack (Z-Index)

| Layer | z-index |
| :--- | :--- |
| Particle canvas | 0 |
| Glow overlay | 1 |
| Page content | 2+ |

**Note:** Dynamic background is optional for dashboard/POS; use solid `#0a0a0f` for operational screens. Use particle + glow for hero/landing sections.

---

## 9. UI/UX Principles by Use Case

### 9.1. Point of Sale (POS)

* **Item Entry:** Instant appearance in transaction list; quick green flash on scan confirmation.
* **Totals Area:** Fixed, high contrast; Subtotal, Tax, Discounts, Grand Total (32px bold).
* **Payment Selection:** Large buttons (Cash, Card, Wallet) using Primary or Secondary.
* **Barcode Input:** Dedicated, auto-focus; resolves to product variant.

### 9.2. Inventory Management

* **Variant Matrix:** Tabbed or expandable matrix; color swatches + text (S, M, L).
* **Low Stock:** Highlight in **Warning** color in lists and dashboard.

### 9.3. Mobile Manager View

* **Navigation:** Bottom nav (Dashboard, Inventory, Approvals).
* **Data:** Summaries first; drill-down for details.
* **Approvals:** Large notification banners using Danger or Primary.

---

## 10. Accessibility & Conformance

1. **Contrast:** All text meets WCAG AA (4.5:1) against backgrounds.
2. **Keyboard:** Critical functions (especially POS) fully operable via keyboard.
3. **ARIA:** Labels for icons and dynamic status updates (e.g., "Sale completed") — translated like any other text.

## 10.1. Bilingual Layout (English / Arabic RTL)

The application is bilingual; in Arabic the whole layout mirrors (`<html dir="rtl">`). Every component must follow these rules:

| Rule | Do | Don't |
| :--- | :--- | :--- |
| Spacing & position | `margin-inline-start`, `padding-inline-end`, `inset-inline-start`, `border-inline-start` | `margin-left`, `right: 0`, `border-left` |
| Alignment | `text-align: start / end` | `text-align: left / right` |
| Corner radius on one side | `border-start-end-radius` … | `border-radius: 0 8px 8px 0` |
| Directional icons | add `class="flip-rtl"` (chevrons, arrows, sign-out) | flip symmetric icons |
| Card/nav accent border | `border-inline-start: 3px solid …` (moves to the right in Arabic) | `border-left` |
| Emails, passwords, URLs, phones | keep LTR (`dir="ltr"` on phone cells) | let them mirror |
| Numbers & money | locale pipes; Western digits in both languages | hard-code `$` or `toFixed` |
| Text length | allow ~30% longer labels in either language | size buttons/pills to English copy |

Properties without logical equivalents (`background-position`, `translateX`) need an explicit `[dir='rtl']` override.

---

## 11. Quick Reference — Design Tokens

| Category | Tokens |
| :--- | :--- |
| **Backgrounds** | `#0a0a0f`, `rgba(20,20,30,0.95)`, `rgba(25,25,40,0.6)`, `rgba(35,35,50,0.8)` |
| **Primary** | `#8b5cf6`, `#7c3aed`, `#a78bfa` |
| **Semantic** | Success `#22c55e`, Warning `#eab308`, Error `#ef4444` |
| **Accents** | Teal `#14b8a6`, Orange `#f97316`, Blue `#3b82f6` |
| **Text** | `#fff`, `rgba(255,255,255,0.9)`, `rgba(255,255,255,0.8)`, `rgba(255,255,255,0.6)` |
| **Spacing** | 8, 16, 24, 32, 48px |
| **Radius** | 8, 12, 16px |
| **Sidebar** | 260px |

---

*Document version: Adapted from TEMPLATE-REFERENCE.md and ClothingStore-Admin-Dashboard-UX-Spec. Use for consistent styling across the Product Management / POS web application.*
