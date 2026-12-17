# Quantity stepper — December 2026

One quantity control for whole numbers, `<app-number-stepper>` (`src/Frontend/src/app/shared/components/number-stepper`):
− and + around the field, disabled at the bounds (a typed value out of range is flagged, not changed,
except in the return wizard, which clamps), the browser's own spinner hidden on every number field.
The POS cart line uses the same look and keeps its own logic (− at 1 removes the line, shown as a bin).

- `before/` — master at `51a326e`; `after/` — branch `feature/qty-stepper`.
- `{desktop,phone}-{ar,en}-{return-wizard,inventory-adjust,po-editor,pos-cart}.jpg`.
- `after/*-settings-loyalty.jpg` shows Settings → Loyalty, the thresholds and points typed with no browser arrows, taken while hovering one field. Large values like 500 or 2000 are typed, so they have no − / +. There is no `before/` shot of this screen.
- The check that keeps it this way is `src/Frontend/e2e/stepper.spec.ts`. It also opens every screen with a number field (settings: taxes and loyalty, the product form, the expense form, the promotion form) and fails if any field draws the browser spinner.
