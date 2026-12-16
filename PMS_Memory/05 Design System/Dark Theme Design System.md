---
tags: [design, ui, ux]
---

# Dark Theme Design System

Source: `CLAUDE.md`, `docs/PMS Rules.md` (Styling Guidelines), `docs/product_management_styling.md`, `TEMPLATE-REFERENCE.md`. All PMS UI follows a dark, minimalist, Square/Clover-POS-inspired look. This governs [[Frontend Architecture]] styling decisions.

## Direction (UI polish, 2026-12-16)
Quiet, solid surfaces; every figure in **tabular numerals** (set on `body`, so columns line up like a till receipt); colour reserved for status (badges, small dots) and the primary action. No glass panels, no particle background, no hover-lift on cards. All tokens and shared patterns live in `src/Frontend/src/styles.scss`; a screen's own `.scss` holds only what is truly specific to it — never a second copy of a shared pattern.

## Color palette
| Token | Value | Use |
|---|---|---|
| `--bg-page` | `#0a0a0f` | page |
| `--bg-chrome` | `#0e0e15` | sidebar + topbar (solid) |
| `--bg-surface` | `#13131b` | cards, tables, stat strips (`--bg-card` aliases it) |
| `--bg-raised` | `#1a1a24` | dialogs, menus, dropdowns |
| `--bg-input` | `#0f0f16` | inputs, segmented track |
| `--border-default` / `--border-strong` | `#23232e` / `#3a3a4c` | hairlines / control borders |
| `--text-primary` / `-secondary` / `-muted` / `-disabled` | `#ececf1` / `#c4c4d0` / `#8d8da0` / `#5a5a6e` | |
| Primary | `#8b5cf6` (hover `#7c3aed`, light `#a78bfa`) | primary button, active filter, active nav |
| Success / Warning / Error / Info | `#22c55e` / `#eab308` / `#ef4444` / `#3b82f6` | badges and status dots only |

## Typography
Font: **Inter** (400/500/600/700), with **IBM Plex Sans Arabic** as the fallback for Arabic glyphs (`--font` stack) — Latin text, SKUs and digits stay in Inter. SKUs/codes use `--font-mono` via `.mono`.
| Element | Size / weight |
|---|---|
| Page title | 22px / 650 |
| KPI value (dashboard, reports) | 26px / 650 |
| Stat-strip value | 22px / 650 |
| Card / dialog title | 15–16px / 600 |
| Body, table cells | 14px / 400 |
| Table headers, labels | 12–13px / 500, muted, **sentence case** (no uppercase) |
| Buttons | 13px / 500 (primary 600) |
| **POS totals** | **32px / 700 (critical — largest text on any screen)** |

## Spacing & radius
- Controls: `--control-h` 36px (buttons, inputs, selects); `--control-h-lg` 44px on the till
- Sidebar width: 248px; page padding 28px 32px, content capped at 1480px
- Radius: xs=6 (segment buttons), sm=8 (buttons/inputs), md=10 (cards), lg=14 (dialogs)

## Shared patterns (use these — don't restyle per screen)
| Pattern | Classes | Notes |
|---|---|---|
| Page header | `.page-header`, `.breadcrumb`, `.page-title`, `.page-header-actions` | One primary button at most; secondary actions `.btn-secondary`, rarely-used ones `.btn-ghost`. |
| Filter row | `.toolbar` | Search (`input[type=search]`, `.search-bar` or `.search`) grows to 380px, selects keep their width, everything on one row where it fits. |
| Pick-one filter / tabs | `.segmented` + `.seg-btn` (`.active`) | Replaces the old `period-pills`, `status-tabs`, `filter-pills`, `role-pills`, `exp-tabs`, `report-tabs`, `method-pills`; `.date-pills/.date-pill` remain as aliases. Long option lists (e.g. 30 categories) use a `<select>`, never wrapping chips. |
| Summary figures | `.stat-strip` > `.stat` > `.stat-label` + `.stat-value` | One bordered band; `.stat.success/.warning/.error/.info/.primary` add a status dot before the label (never a coloured number). A `button.stat` is clickable, `.active` marks it (Purchases status filter). |
| Tables | `.card` > `.table-scroll` > `.data-table` | Cell helpers: `.num` (end-aligned, no wrap), `.mono`, `.nowrap`, `.truncate` (ellipsis + `title`), `.td-muted`, `.data` (bidi plaintext), `.strong`; actions column `.col-actions` > `.action-btns` > `.btn-ghost.row-btn`. Dates and money never wrap. |
| Empty / loading / error | `.empty-state` (`.error`) | Centred in the card, below the header row. |
| Pager | `.pager` | Inside the card, under the table. |
| Dialogs | `.modal-overlay` > `.modal-panel` (`.modal-sm/md/lg`) | Raised surface, footer on `--bg-surface`. |
| Badges | `.badge` + `.badge-success/warning/error/info/primary`, optional `.badge-dot` | Never wrap. |

## Components
- **Buttons** — Primary purple (fill), Secondary (surface + strong border), Ghost (text), Danger (red outline). All 36px; the POS Pay button stays the largest control on its screen. Disabled = 45% opacity; the POS Pay button turns into a neutral slab when the sale is empty.
- **Inputs** — 36px, 8px radius, primary focus ring; checkboxes/radios use `accent-color`. POS barcode input is oversized and **auto-focused**.
- **Cards** — solid `--bg-surface`, 10px radius, 1px border, no accent border, no hover motion.
- **Sidebar** — solid chrome, active item = filled purple-tinted row + purple icon (no side bar, so labels never shift). Group labels sentence case.
- **Modals** — 72% dark overlay, centered, 14px radius, max width 420 / 520 (default) / 560 / 820.
- **Icons** — Lucide/Feather style, 16–18px, muted when inactive, primary color when active.

## POS-specific rules (non-negotiable — POS is the flagship screen)
- Totals (Subtotal, Tax, Discounts, Grand Total) at 32px bold, fixed position, high contrast
- Scanning a product gives instant visual appearance in the cart + a green flash for success feedback
- Payment method buttons (Cash/Card/Wallet) are large and visually distinct from everything else on screen
- Barcode input is dedicated, always auto-focused, resolves directly to a variant
- Stock status badges: In stock = Success green, Low = Warning yellow, Out = Danger red

## Accessibility
- WCAG AA — minimum 4.5:1 contrast ratio
- POS must be fully keyboard-operable (cashiers may use a wedge scanner + keyboard, not a mouse)
- ARIA labels required on icon-only buttons and on live status updates (e.g. scan success, stock warnings)

## RTL & bilingual layout (Arabic)
The whole UI mirrors in Arabic (`<html dir="rtl">`). Rules for every new screen:
- Use **CSS logical properties** only: `margin-inline-start/end`, `padding-inline-*`, `inset-inline-start/end`, `border-inline-start/end`, `border-start-start-radius`…, `text-align: start/end`. Never `left`/`right`.
- Any accent border is `border-inline-start` — it moves to the right in Arabic. The stat strip's dividers are outlines, so they mirror without any rule.
- Directional icons (chevrons, arrows, sign-out) get `class="flip-rtl"`; non-directional icons don't.
- Things logical properties can't express: `background-position` (select arrow) and `translateX` (toggles) need an explicit `[dir='rtl']` / `:host-context([dir='rtl'])` override.
- Emails, passwords, URLs and phone numbers are typed/shown LTR; phone cells use `dir="ltr"`.
- Arabic uses Western digits so totals/SKUs look identical in both languages; numbers, dates and money always go through the locale pipes.
- Labels can be ~30% longer in either language — don't size buttons/pills to English text.
See [[Localization]].

## Note on `TEMPLATE-REFERENCE.md` and `figma-assets/`
`TEMPLATE-REFERENCE.md` and the SVGs in `figma-assets/` are a **generic one-page-scroller template** (originally for a different project, "ExamAI") reused as a starting design reference — they share the same color/typography tokens as above but describe a marketing-site layout (hero + particle canvas + dashboard scroller), not the actual PMS app shell. Useful for the token values and component patterns (cards, buttons, sidebar); not a literal spec for PMS screens. The actual dashboard shell is `shared/components/shell/`, `sidebar/`, `topbar/` in the Angular app — see [[Frontend Architecture]].

## Related
[[Frontend Architecture]] · [[Localization]] · [[Core User Flows]] · [[POS & Checkout]]
