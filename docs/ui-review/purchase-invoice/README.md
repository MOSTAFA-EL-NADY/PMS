# Purchase invoice (phase 1): December 2026

This feature lets you enter a supplier's invoice for goods already in hand. You scan each item or type its SKU.

- A code no item has opens **New item**.
- **Save and receive** creates the order and receives it in full in one step. The stock goes in, each item's cost becomes the weighted average of the stock on hand and what was received, and the total is owed to the supplier.

## Screenshots

- `before/`: master at `51a326e`. `after/`: branch `feature/purchase-invoice`.
- Each screen is taken at 1440×900 (desktop) and 390×844 (phone), in Arabic (RTL) and English.

| File | Screen |
|---|---|
| `*-purchases.jpg` | The purchases list. It now has **Purchase invoice** as the main action, and **New PO** next to it. A line under each button says when to use it: "Order from the supplier, receive later" and "Goods are here — they go into stock now". |
| `*-purchases_new.jpg` | The purchase order editor. It gains the scan box and **+ New item**. |
| `*-purchases_invoice.jpg` | The invoice screen when empty. A green notice above the form says that on save the goods go into stock at the chosen store right away, and names the store. It has the supplier invoice number instead of an expected date, and the scan box is focused. |
| `*-purchases_invoice-lines.jpg` | The invoice after scanning one item twice and another once. The quantity is 2, at each item's last cost. |
| `*-purchases_invoice-new-item.jpg` | The **New item** dialog for an unknown barcode. The scanned code fills in the barcode and SKU. |

## Tests

- e2e: `src/Frontend/e2e/purchase-invoice.spec.ts` runs the whole flow in ar and en, on desktop and phone. The invoice screens are also part of `e2e/localization.spec.ts`.
- API: `tests/PMS.Api.IntegrationTests/PurchaseInvoiceTests.cs`.
