# Sales trend chart — December 2026

The dashboard's "Sales Trend" and the sales report's "Revenue Trend" now share one chart,
`<app-trend-chart>` (`src/Frontend/src/app/features/reports/trend-chart`):

- a y-axis with a few round amounts, faint gridlines and a baseline; days without sales are a stub on it;
- day labels placed by their measured width, every n-th day counted back from today, so they never
  overlap at any width or in Arabic;
- a tooltip (date, amount, number of sales) on hover, tap or keyboard focus; one Tab stop, arrow keys
  follow the reading direction, Home/End jump; a spoken summary and a hidden table for screen readers.

- `before/` — master at `51a326e`; `after/` — branch `fix/sales-chart` (newest bar hovered).
- `{desktop,phone}-{ar,en}-{dashboard,reports}.jpg` — the chart's card.
- The check that keeps it this way is `src/Frontend/e2e/charts.spec.ts`.
