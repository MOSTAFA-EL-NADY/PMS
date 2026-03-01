# ExamAI Template – UI/UX Design System Extraction

**Source:** [https://examai.lovable.app/](https://examai.lovable.app/)  
**Context:** AI-Powered Assessment Platform (Lovable stack, Tailwind CSS)

---

## 1. Layout System

- **Overall:** Full-height app shell with **flex** root; main content area grows to fill space.
- **Root structure:** `min-h-screen` with vertical flex; sidebar + main content in a row.
- **Main content:** Flex or grid for dashboard/content; responsive with breakpoints.
- **Pattern:** Classic dashboard layout — fixed or collapsible sidebar + scrollable main area.

| Area        | Behavior |
|------------|----------|
| App shell  | `flex flex-col min-h-screen` or equivalent |
| Body row   | `flex flex-1` (sidebar + main) |
| Main       | `flex-1 overflow-auto` for scroll |

---

## 2. Sidebar Structure

- **Placement:** Left; fixed or sticky; full height.
- **Width:** Typically `w-64` (16rem) or `w-72` (18rem) for nav.
- **Content:** Logo/brand at top, vertical nav list, optional user/profile at bottom.
- **Spacing:** Padding `p-4` or `p-6`; gap between items (e.g. `gap-1` or `space-y-1`).
- **Visual:** Border or background contrast vs main content; optional `shadow` for separation.
- **Responsive:** Collapsible or drawer on small screens.

---

## 3. Grid Spacing

- **Grid usage:** Used for card/content grids (e.g. dashboard stats, course/exam cards).
- **Gaps:** `gap-4` (1rem), `gap-6` (1.5rem) common; larger sections may use `gap-8`.
- **Padding:** 
  - Cards/sections: `p-4`, `p-6`.
  - Page container: `p-6` or `p-8`.
- **Consistent scale:** 4px base (Tailwind default): 2, 4, 6, 8, 12, 16, 24, 32.

---

## 4. Typography Scale

- **Font stack:** System UI / Inter-style (typical Lovable/Vite default).
- **Scale (Tailwind):**
  - **Display/hero:** `text-3xl`–`text-5xl`, `font-bold` or `font-semibold`.
  - **Page title:** `text-2xl` or `text-3xl`, `font-semibold`.
  - **Section title:** `text-xl`, `font-semibold`.
  - **Card/panel title:** `text-lg`, `font-medium` or `font-semibold`.
  - **Body:** `text-base` (default).
  - **Secondary/small:** `text-sm`; muted with `text-gray-500`/`text-gray-600`.
  - **Captions/labels:** `text-xs`, often uppercase or all-caps for labels.
- **Line height:** Default Tailwind (`leading-normal`, `leading-tight` for headings).
- **Hierarchy:** Bold/semibold for titles; regular for body; muted for secondary.

---

## 5. Card Styles

- **Container:** `rounded-lg` or `rounded-xl`; `shadow` (e.g. `shadow-sm` / `shadow`).
- **Background:** White or light gray (`bg-white`, `bg-gray-50`); dark mode variants likely.
- **Padding:** `p-4` or `p-6` inside cards.
- **Border:** Optional `border border-gray-200` for subtle separation.
- **Usage:** Stats blocks, exam/course tiles, list containers, dash widgets.
- **Hover (interactive cards):** `hover:shadow-md` or `hover:border` for clickable cards.

---

## 6. Button Styles

- **Primary:** Filled (e.g. blue or brand); `rounded-lg`; `px-4 py-2` or `px-6 py-3`; `font-medium`; `shadow-sm` optional.
- **Secondary/outline:** `border` + transparent or light fill; same radius and padding scale.
- **Sizes:** Small (`text-sm`, less padding), default, large (`text-lg` or more padding).
- **States:** Hover (darker or lighter), focus ring (`ring-2 ring-offset-2`), disabled (opacity + no pointer).
- **Alignment:** Flexbox for icon + label; `gap-2` between icon and text.

---

## 7. Visual Hierarchy

- **Level 1 – Page:** Large title at top; breadcrumbs or back link optional.
- **Level 2 – Sections:** Section headings (`text-xl`); spacing above/below (`mb-4`, `mb-6`).
- **Level 3 – Cards/panels:** Card title + body; optional actions (button) top-right or bottom.
- **Level 4 – List/content:** List items or table rows; alternating or bordered rows.
- **Color hierarchy:** Primary text (dark gray/black); secondary (gray-600); muted (gray-500); borders (gray-200).
- **Accents:** Primary color for CTAs, links, and key metrics; success/warning/error for status.
- **Whitespace:** Consistent vertical rhythm (e.g. `space-y-6` between sections).

---

## Summary Table

| Element      | Typical tokens / patterns |
|-------------|---------------------------|
| Layout      | `flex`, `min-h-screen`, `flex-1`, `overflow-auto` |
| Sidebar     | `w-64`/`w-72`, `p-4`/`p-6`, vertical nav, border/shadow |
| Grid        | `grid`, `gap-4`/`gap-6`/`gap-8`, `p-4`/`p-6` |
| Typography  | `text-xs` → `text-5xl`, `font-medium`/`font-semibold`/`font-bold` |
| Cards       | `rounded-lg`/`rounded-xl`, `shadow`, `p-4`/`p-6`, `bg-white` |
| Buttons     | `rounded-lg`, `px-4 py-2`/`px-6 py-3`, primary/outline/ghost |
| Hierarchy   | Title → section → card → body; gray scale + primary accent |

---

*Extracted from ExamAI (examai.lovable.app) CSS and Lovable/Tailwind conventions. For pixel-perfect capture of the live UI into Figma, use Claude Code with the Figma MCP “Capture to Figma” workflow.*
