# Table headers — December 2026

One shared header style for every `.data-table` (`src/Frontend/src/styles.scss`), and tables that scroll
inside their card instead of widening the page.

- `before/` — master at `3126290`; `after/` — branch `fix/table-headers`.
- `desktop-{ar,en}-<screen>.jpg` at 1440×900; `phone-{ar,en}-products.jpg` at 390×844 shows the card
  that used to be cut off at the screen edge.
- The check that keeps it this way is `src/Frontend/e2e/tables.spec.ts`.
