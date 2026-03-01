# ExamAI – Figma Implementation Spec

**Purpose:** Use this spec to build the ExamAI UI in Figma. All values are in pixels and ready to apply.

---

## 1. Color Palette

| Token | Hex | Usage |
|-------|-----|-------|
| **Primary** | `#2563EB` | CTAs, links, key metrics |
| **Primary Hover** | `#1D4ED8` | Button hover |
| **Background** | `#FFFFFF` | Main content, cards |
| **Background Alt** | `#F9FAFB` | Page background, subtle sections |
| **Text Primary** | `#111827` | Headings, body |
| **Text Secondary** | `#4B5563` | Supporting text |
| **Text Muted** | `#6B7280` | Captions, labels |
| **Border** | `#E5E7EB` | Card borders, dividers |
| **Success** | `#059669` | Success states |
| **Warning** | `#D97706` | Warnings |
| **Error** | `#DC2626` | Errors |

---

## 2. Typography

| Style | Font | Size | Weight | Line Height | Usage |
|-------|------|------|--------|-------------|-------|
| Display | Inter | 48px | Bold (700) | 1.2 | Hero, large headings |
| Page Title | Inter | 30px | Semibold (600) | 1.25 | Page headers |
| Section Title | Inter | 24px | Semibold (600) | 1.3 | Section headings |
| Card Title | Inter | 18px | Medium (500) or Semibold | 1.4 | Card/panel titles |
| Body | Inter | 16px | Regular (400) | 1.5 | Default text |
| Secondary | Inter | 14px | Regular | 1.5 | Muted, descriptions |
| Caption/Label | Inter | 12px | Medium (500) | 1.4 | Labels, small text |

---

## 3. Spacing Scale

| Token | Pixels | Usage |
|-------|--------|-------|
| 2 | 8px | Tight gaps, icon spacing |
| 4 | 16px | Card padding (small), grid gaps |
| 6 | 24px | Section gaps, card padding (default) |
| 8 | 32px | Page padding, large gaps |
| 12 | 48px | Major section spacing |
| 16 | 64px | Sidebar width (256px) |
| 18 | 72px | Sidebar width (288px) |

---

## 4. Layout Frames

### App Shell
- **Width:** 1440px (desktop)
- **Height:** Min 900px (full viewport)
- **Structure:** Horizontal flex: Sidebar (fixed) + Main (flexible)

### Sidebar
- **Width:** 256px (16rem) or 288px (18rem)
- **Height:** 100% of viewport
- **Padding:** 24px
- **Background:** #FFFFFF or #F9FAFB
- **Border right:** 1px #E5E7EB
- **Content:** Logo top, Nav list center, User/profile bottom

### Main Content
- **Flex:** Fills remaining width
- **Padding:** 32px
- **Overflow:** Scrollable vertically
- **Background:** #F9FAFB

---

## 5. Component Specs

### Card
- **Corner radius:** 8px (rounded-lg) or 12px (rounded-xl)
- **Shadow:** 0 1px 3px rgba(0,0,0,0.1) — or Figma drop shadow: Y 1, Blur 3, 10% opacity
- **Padding:** 16px (compact) or 24px (default)
- **Background:** #FFFFFF
- **Border (optional):** 1px #E5E7EB

### Primary Button
- **Height:** 40px (default) or 44px (large)
- **Padding X:** 16px or 24px
- **Corner radius:** 8px
- **Background:** #2563EB
- **Text:** 14px or 16px, Medium, #FFFFFF
- **Hover:** Background #1D4ED8

### Outline Button
- **Same dimensions as Primary**
- **Background:** Transparent
- **Border:** 1px #2563EB
- **Text:** #2563EB

### Nav Item (Sidebar)
- **Height:** 40px
- **Padding X:** 12px
- **Gap (icon + label):** 12px
- **Font:** 14px, Medium
- **Hover:** Background #F3F4F6

---

## 6. Grid

- **Column count:** 2, 3, or 4 (responsive)
- **Gap:** 16px or 24px between items
- **Section gap:** 24px between sections

---

## 7. Frame Structure for Key Screens

### Dashboard
1. **Page Title:** "Dashboard" — 30px, semibold
2. **Stats Row:** 4 cards, 1:1:1:1 grid, gap 24px
3. **Section:** "Recent Exams" — 24px title, mb 16px
4. **Card grid:** 3 columns, gap 24px, each card ~280px wide

### Sidebar Structure
1. Logo area — 48px height
2. Nav items — 40px each, 8px gap
3. User area — 64px height at bottom

---

## 8. Import Notes for Figma

1. **Create color styles** from the palette above.
2. **Create text styles** for each typography row.
3. **Create components** for Card, Primary Button, Outline Button, Nav Item.
4. **Use auto layout** with the spacing values for consistent padding/gaps.
5. **Use constraints** so main content stretches; sidebar stays fixed width.
