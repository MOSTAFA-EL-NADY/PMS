---
tags: [design, ui, ux]
---

# Dark Theme Design System

Source: `CLAUDE.md`, `docs/PMS Rules.md` (Styling Guidelines), `docs/archive/product_management_styling.md`. All PMS UI follows a dark, minimalist, Square/Clover-POS-inspired look. This governs [[Frontend Architecture]] styling decisions.

## Color palette
| Token | Value |
|---|---|
| Background | `#0a0a0f` |
| Sidebar | `rgba(20,20,30,0.95)` |
| Panel | `rgba(25,25,40,0.6)` |
| Card | `rgba(35,35,50,0.8)` |
| Primary | `#8b5cf6` (purple) |
| Primary hover | `#7c3aed` |
| Primary light | `#a78bfa` |
| Text primary | `#fff` / `rgba(255,255,255,0.9)` |
| Text secondary | `rgba(255,255,255,0.8)` |
| Text muted | `rgba(255,255,255,0.6)` |
| Border | `rgba(255,255,255,0.06)` |
| Success | `#22c55e` |
| Warning | `#eab308` |
| Error | `#f87171` for text and icons; `#dc2626` (`--color-error-strong`) under white text |
| Info | `#60a5fa` |
| Accents | Teal `#14b8a6`, Orange `#f97316`, Pink `#ec4899`, Blue `#3b82f6` |

## Typography
Font: **Inter** (400/500/600/700), with **IBM Plex Sans Arabic** as the fallback for Arabic glyphs (`--font` stack) — Latin text, SKUs and digits stay in Inter.
| Element | Size / weight |
|---|---|
| Page title | 24px / 700 |
| Section heading | 18px / 600 |
| Card title | 16px / 600 |
| Body | 14px / 400 |
| **POS totals** | **32px / 700 (critical — largest text on any screen)** |
| Labels | 12px / 400, muted |
| Nav / button | 14px / 500 |

## Spacing & radius
- Scale: xs=8, sm=16, md=24, lg=32, xl=48px
- Sidebar width: 260px
- Radius: sm=8 (buttons/inputs), md=12 (cards), lg=16 (sidebar/modals)
- Ambient shadow: `0 0 60px rgba(139,92,246,0.06)`

## Components
- **Buttons** — Primary `#8b5cf6`, min 40px tall (56px in POS context); Secondary transparent + border; Ghost; Danger `#ef4444`. The Pay button on checkout must be the visually largest button on screen.
- **Inputs** — 40px height, 8px radius, primary-color focus border. POS search/barcode input is oversized and **auto-focused** on screen load.
- **Cards** — `rgba(35,35,50,0.8)`, 14px radius, 24px padding, optional 3px left accent (Teal/Green/Orange/Blue). Hover: `translateY(-2px)` + stronger shadow.
- **Sidebar** — 260px, `rgba(20,20,30,0.95)`, 16px radius, purple-tinted active nav item with left accent bar.
- **Tables** — 12px/600 muted headers, 14px body, icon-based row actions. No zebra striping in POS list views.
- **Modals** — 60% dark overlay, centered, 16px radius, max width 480–600px.
- **Badges** — pill-shaped: Success green, Warning yellow, Error red.
- **Icons** — Lucide/Feather style, 18–24px, muted when inactive, primary color when active.

## POS-specific rules (non-negotiable — POS is the flagship screen)
- Totals (Subtotal, Tax, Discounts, Grand Total) at 32px bold, fixed position, high contrast
- Scanning a product gives instant visual appearance in the cart + a green flash for success feedback
- Payment method buttons (Cash/Card/Wallet) are large and visually distinct from everything else on screen
- Barcode input is dedicated, always auto-focused, resolves directly to a variant
- Stock status badges: In stock = Success green, Low = Warning yellow, Out = Danger red

## Accessibility
- WCAG AA — minimum 4.5:1 contrast ratio for text, 3:1 for a form field's edge (`--border-input`)
- The first Tab stop is "Skip to content"; every screen has an `h1` and its own tab title (a route's `title` is a translation key, `core/i18n/page-title.strategy.ts`)
- A dialog with steps passes `[dialogStep]` to `appDialog`, so focus follows the step
- Motion stops when the device asks for it, the background included
- On a touch screen (`pointer: coarse`) buttons are at least 44 px
- Checked by `e2e/accessibility.spec.ts`
- POS must be fully keyboard-operable (cashiers may use a wedge scanner + keyboard, not a mouse)
- ARIA labels required on icon-only buttons and on live status updates (e.g. scan success, stock warnings)

## RTL & bilingual layout (Arabic)
The whole UI mirrors in Arabic (`<html dir="rtl">`). Rules for every new screen:
- Use **CSS logical properties** only: `margin-inline-start/end`, `padding-inline-*`, `inset-inline-start/end`, `border-inline-start/end`, `border-start-start-radius`…, `text-align: start/end`. Never `left`/`right`.
- The 3px accent border on cards/nav items is `border-inline-start` — it moves to the right in Arabic.
- Directional icons (chevrons, arrows, sign-out) get `class="flip-rtl"`; non-directional icons don't.
- Things logical properties can't express: `background-position` (select arrow) and `translateX` (toggles) need an explicit `[dir='rtl']` / `:host-context([dir='rtl'])` override.
- Emails, passwords, URLs and phone numbers are typed/shown LTR; phone cells use `dir="ltr"`.
- User data (names, categories, SKUs, notes) can be in either script: give its element `class="data"` (global rule: own direction per string, aligned with the page and its column header), wrap it in `<bdi>` when it sits inline among translated words, and pass it through `isolate()` when it is a translation param.
- Arabic uses Western digits so totals/SKUs look identical in both languages; numbers, dates and money always go through the locale pipes.
- Labels can be ~30% longer in either language — don't size buttons/pills to English text.
See [[Localization]].

## Note on `figma-assets/`
The SVGs in `figma-assets/` come from a **generic one-page-scroller template** (originally for a different project, "ExamAI"; its `TEMPLATE-REFERENCE.md` was removed 2026-12-21). They share the color/typography tokens above but describe a marketing-site layout, not the PMS app shell. The actual shell is `shared/components/shell/`, `sidebar/`, `topbar/` in the Angular app — see [[Frontend Architecture]].

## Related
[[Frontend Architecture]] · [[Localization]] · [[Core User Flows]] · [[POS & Checkout]]
