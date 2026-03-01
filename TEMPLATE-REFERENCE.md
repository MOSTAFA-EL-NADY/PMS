# Template Design Reference — Dark Theme One-Page Scroller

**Use this document** as a reference to create any new project using this template design. Copy the structure, adapt the content, and customize the styling for your product.

**Reference implementation:** `ExamAI-onepage.html`

---

## 1. Design System

### Color Palette (Dark Theme)

| Token | Hex / RGBA | Usage |
|-------|------------|-------|
| **Background** | `#0a0a0f` | Page background |
| **Card/Panel BG** | `rgba(25, 25, 40, 0.6)` | Main content panels |
| **Sidebar BG** | `rgba(20, 20, 30, 0.95)` | Sidebar, navigation |
| **Primary** | `#8b5cf6` | CTAs, buttons, accents |
| **Primary Hover** | `#7c3aed` | Button hover state |
| **Primary Light** | `#a78bfa` | Highlights, active states |
| **Text Primary** | `#fff` / `rgba(255,255,255,0.9)` | Headings, primary text |
| **Text Secondary** | `rgba(255,255,255,0.8)` | Descriptions |
| **Text Muted** | `rgba(255,255,255,0.6)` | Secondary labels |
| **Border** | `rgba(255,255,255,0.06)` | Card borders |
| **Success** | `#22c55e` | LIVE badge, success states |
| **Accent Teal** | `#14b8a6` | Card accent |
| **Accent Green** | `#22c55e` | Card accent |
| **Accent Orange** | `#f97316` | Card accent |
| **Accent Yellow** | `#eab308` | Card accent |
| **Accent Pink** | `#ec4899` | Card accent |
| **Accent Blue** | `#3b82f6` | Card accent |

### Typography

| Style | Font | Size | Weight | Usage |
|-------|------|------|--------|-------|
| Hero headline | Inter | `clamp(36px, 6vw, 56px)` | 700 | Main hero title |
| Page title | Inter | 28px | 700 | Section headings |
| Hero subtext | Inter | 18px | 400 | Hero description |
| Card title | Inter | 16px | 600 | Card headings |
| Body | Inter | 14–16px | 400 | Default text |
| Caption | Inter | 12–13px | 400 | Labels, secondary |
| Nav / Button | Inter | 14px | 500 | Navigation, buttons |

**Font import:**
```html
<link href="https://fonts.googleapis.com/css2?family=Inter:wght@400;500;600;700&display=swap" rel="stylesheet">
```

### Spacing Scale

| Token | Value | Usage |
|-------|-------|-------|
| xs | 8px | Icon gaps, tight spacing |
| sm | 16px | Nav gaps, small padding |
| md | 24px | Section spacing, card padding |
| lg | 32px | Page padding, major gaps |
| xl | 48px | Hero padding |
| sidebar | 260px | Sidebar width |

---

## 2. Page Structure (One-Page Scroller)

```
├── #particle-canvas (fixed, full viewport)
├── .glow-overlay (fixed, radial gradients)
└── .page
    ├── #hero — Section 1: Landing
    │   ├── .header (logo, nav, login/signup)
    │   └── .hero (headline, badge, CTA, floating cards)
    │
    └── #dashboard — Section 2: App/Dashboard
        ├── .sidebar (logo, premium, nav items)
        └── .main
            └── .main-panel
                ├── Welcome / title
                └── .cards-grid
```

- **Section 1 (Hero):** `min-height: 100vh`, centered content.
- **Section 2 (Dashboard):** `min-height: 100vh`, sidebar + main content.
- **Smooth scroll:** `html { scroll-behavior: smooth; }`
- **Section IDs:** `#hero`, `#dashboard` for anchor links.

---

## 3. Components

### Header (Top Nav)
- **Layout:** `display: flex; justify-content: space-between; align-items: center`
- **Padding:** 16px 48px
- **Logo:** Icon (32×32) + text, 20px, weight 600
- **Nav links:** 32px gap, 15px font, `rgba(255,255,255,0.9)`
- **Login button:** `rgba(255,255,255,0.08)` bg, 1px border
- **Sign up button:** `#8b5cf6` bg, 8px radius
- **Responsive:** Hide nav on mobile

### Hero Section
- **Layout:** `flex: 1`, `flex-direction: column`, centered
- **Headline:** Large (clamp 36–56px), bold
- **Accent underline:** Gradient `#8b5cf6` → `#a78bfa` on specific words
- **Badge:** Pill shape, dark bg, green dot + stats
- **CTA button:** Purple, 14–16px padding, arrow icon
- **Scroll hint:** Small text + chevron at bottom

### Floating Cards (Hero Background)
- **Style:** `rgba(30, 30, 45, 0.8)`, `backdrop-filter: blur(8px)`
- **Shape:** 12px radius, 1px border `rgba(255,255,255,0.08)`
- **Content:** Document icon + 3 line placeholders
- **Position:** Absolute, placed around hero (e.g. 8%, 10%, 15%, 20%, 25%)

### Sidebar
- **Width:** 260px
- **Background:** `rgba(20, 20, 30, 0.95)`, `backdrop-filter: blur(12px)`
- **Border:** 1px `rgba(255,255,255,0.06)`
- **Radius:** 16px (dashboard section)
- **Content:** Logo, Premium button, nav list
- **Nav item:** 12px padding, 10px radius, active = purple tint
- **Responsive:** Collapse to icon-only on mobile

### Main Panel
- **Background:** `rgba(25, 25, 40, 0.6)`
- **Border:** 1px `rgba(255,255,255,0.06)`
- **Radius:** 16px
- **Padding:** 32px
- **Shadow:** `0 0 60px rgba(139, 92, 246, 0.08)`

### Cards
- **Base:** `rgba(35, 35, 50, 0.8)`, 14px radius, 24px padding
- **Accent:** Optional left border (3px) — teal, green, orange, yellow, pink, blue
- **Hover:** `translateY(-2px)`, stronger shadow
- **Featured card:** Larger, purple gradient bg, spans 2 cols × 2 rows
- **Mini cards:** Darker bg, 10px radius, for nested content

### Buttons
| Type | Background | Border | Text |
|------|------------|--------|------|
| Primary | `#8b5cf6` | none | white |
| Primary Hover | `#7c3aed` | none | white |
| Secondary | transparent | 1px rgba(255,255,255,0.2) | white |
| Premium | `linear-gradient(135deg, #8b5cf6, #7c3aed)` | none | white |

---

## 4. Dynamic Background

### Particle Canvas
- **Element:** `<canvas id="particle-canvas">`
- **Position:** `fixed`, full viewport, `z-index: 0`
- **Particles:** ~180 dots, purple/blue/white
- **Motion:** Drift with velocity, bounce on edges
- **Glow:** Radial gradient on larger particles

### Glow Overlay
- **Position:** `fixed`, full viewport, `z-index: 1`, `pointer-events: none`
- **Effect:** Radial gradients for purple/blue haze at corners and center
- **Example:** `radial-gradient(ellipse 80% 50% at 50% -20%, rgba(120, 80, 200, 0.2), transparent)`

---

## 5. How to Create a New Project

### Step 1: Copy the base
Copy `ExamAI-onepage.html` and rename it (e.g. `MyProject-onepage.html`).

### Step 2: Replace content placeholders

| Placeholder | Replace With |
|-------------|--------------|
| Page title | Your product name |
| Logo text | Your brand |
| Hero headline | Your main value prop |
| Hero description | Your tagline |
| LIVE badge | Your stat (or remove) |
| Nav items | Your menu items |
| Welcome message | Your dashboard greeting |
| Cards | Your features/actions |

### Step 3: Customize colors (optional)
- Change `#8b5cf6` / `#7c3aed` for your primary color.
- Update particle `colors` array in the script.
- Adjust glow overlay `rgba` values.

### Step 4: Add/remove sections
- Add more sections after `#dashboard` with `min-height: 100vh`.
- Add IDs and nav links for smooth scrolling.
- Reuse `.main-panel` and `.cards-grid` patterns.

### Step 5: Swap logo
Replace the SVG graduation cap with your logo (keep ~32×32 for header, 40×40 for hero).

---

## 6. Responsive Breakpoints

| Breakpoint | Changes |
|------------|---------|
| 1024px | Cards 2-col; dashboard stacks vertically |
| 768px | Hide main nav; sidebar icon-only; cards 1-col; hide float cards |

---

## 7. File Checklist for New Project

- [ ] Copy `ExamAI-onepage.html`
- [ ] Update `<title>` and meta
- [ ] Replace logo SVG
- [ ] Update hero headline and description
- [ ] Replace nav links and anchors
- [ ] Replace dashboard welcome text
- [ ] Replace cards with your features
- [ ] Adjust colors if needed
- [ ] Test scroll, links, responsiveness
- [ ] Add your own scripts (e.g. forms, routing) if required

---

## 8. Quick Reference: Key CSS Classes

| Class | Purpose |
|-------|---------|
| `.section-hero` | Full-height hero section |
| `.section-dashboard` | Full-height dashboard section |
| `.header` | Top nav bar |
| `.hero` | Hero content area |
| `.sidebar` | Left nav panel |
| `.main-panel` | Main content container |
| `.cards-grid` | Grid of feature cards |
| `.card` | Single card |
| `.card.create-exam` | Featured/large card |
| `.btn-cta` | Primary CTA button |
| `.btn-primary` / `.btn-signup` | Primary button |
| `.btn-login` | Secondary/outline button |
| `.float-card` | Hero background decoration |
| `.live-badge` | Stats badge |
| `.scroll-hint` | Scroll indicator |

---

*Use this reference with `ExamAI-onepage.html` to quickly spin up new projects with the same design and structure.*
