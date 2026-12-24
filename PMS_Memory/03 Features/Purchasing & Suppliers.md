---
tags: [feature, purchasing, suppliers]
status: done
---

# Purchasing & Suppliers

**Status: 🟢 built 2026-11-07 (branch `feature/purchasing-suppliers`)** — suppliers, purchase orders and receiving against a PO, on the real API, localized (EN/AR), covered by unit, integration and e2e tests. **Not built:** receiving without a PO ("manual receipt"), printed/emailed POs, vendor catalog sync, supplier returns, landed costs, supplier performance metrics, permissions.

## What it does
- **Suppliers** (`/suppliers`): paged list with search (name, contact, email, phone — any language) and an active/inactive filter; add/edit dialog; activate/deactivate. No hard delete: a deactivated supplier stays on its orders but can't get new ones. Name is unique per tenant **ignoring case**. The list shows each supplier's order count (drafts and cancelled excluded) and the cost of everything received, computed in SQL (no stored counters). The mock's rating and category columns were dropped.
- **Purchase orders** (`/purchases`, `/purchases/new`, `/purchases/:id`, `/purchases/:id/edit`): status tiles (also the status filter), search ("PO-12", a number or the supplier name), supplier and store filters, paged list. The editor picks items by name/SKU/barcode and pre-fills each line's cost from the variant's `CostPrice`; "Save draft" or "Save and order". The detail page shows ordered/received/remaining per line, receipt history, and the actions the status allows.
- **Receiving**: a dialog per delivery; quantities default to what's left, costs to the ordered cost. One transaction: receipt + lines, the order's received quantities/total/status, stock into the **order's store** (opening a stock row if the store never had the item), one `Receipt` audit row per item (`ReferenceType = GoodsReceipt`), and `ProductVariants.CostPrice` set to the cost just received.

## Purchase invoice — goods received without a PO (2026-12-17, PR #30)
Phase 1 of the "enter the supplier's invoice" plan. For goods already in hand, the user enters the supplier's invoice instead of ordering first.
- **Screen:** `/purchases/invoice` (the PO editor in invoice mode, route data `mode: 'invoice'`). The primary button on `/purchases` is now **Purchase invoice**, with **New PO** beside it. The screen has a supplier, a store, the **supplier's invoice number** (optional) and notes, and the lines.
- **Telling the two apart:** the two screens share most of the form. Each button on the list has a line under it saying when to use it (`purchases.newHint`, `purchases.invoice.newHint`), which is also the link's accessible description. The invoice screen opens with a green notice (`role=note`) saying the goods go into stock at the chosen store on save (`purchases.invoice.noticeTitle`, param `store`). The PO editor has no such notice.
- **Saving:** **Save and receive** asks first. One transaction then creates the order and sends and receives it in full: stock goes in, a `Receipt` audit row is written, the last cost becomes `CostPrice`, and the total is owed to the supplier. The detail page shows the invoice number. From there the order is an ordinary Received PO, so it can be paid.
- **Scanning (invoice and PO editor):** the scan box takes a barcode, or a SKU in any case, then Enter. A known item adds a line at its last cost, or one more unit of an existing line. A code no item has opens **New item**: name, category (a new category can be added inline), selling price, this purchase's cost, and barcode/SKU prefilled with the code. It creates the product through `POST /api/product` and puts it on the invoice. The scan box gets the focus back after each scan, and an `aria-live` line reads out what was added.
- **Rules:**
  - The invoice number is unique **per supplier**: same supplier → `PURCHASE.INVOICE_NUMBER_TAKEN` (param `number`); another supplier may print the same number. It is trimmed, and blank means none.
  - Resending the same client `id` records once.
  - Quantities are whole numbers. There is no purchase tax; totals are recorded as entered.
  - Creating an item from a scan needs the same rights as adding a product, which today means any signed-in user.
- **Endpoints:**
  - `POST /api/purchase-orders/invoices` with `{ id?, supplierId, storeId, supplierInvoiceNumber?, notes?, lines }` → `PurchaseOrderDto` (Received).
  - `GET /api/purchase-orders/variants/lookup?code=` → `PurchasableVariantDto`; the barcode match wins; an inactive item, another tenant's item or no match → 404 `PURCHASE.ITEM_NOT_FOUND` (param `code`).
- **Code:**
  - Slices `RecordPurchaseInvoice`, `LookupPurchasableVariant`.
  - The stock-in / audit / last-cost posting moved into `Common/ReceiptStockPosting`, shared with `ReceivePurchaseOrder`.
  - Domain `PurchaseOrder.ReceiveInFull`.
  - Line rules shared via `PurchaseOrderRules.ValidateLines` + `IPurchaseLinesRequest`.
- **Data:** `PurchaseOrders.SupplierInvoiceNumber` `varchar(50)` null, with a filtered unique index `(TenantID, SupplierId, SupplierInvoiceNumber)` where the number is not null (migration `AddSupplierInvoiceNumber`).
- **Next phases (planned, not built):**
  - 2: built 2026-12-18, see the next section.
  - 3: built 2026-12-18, see "Phase 3" below.
  - 4: ETA e-invoice JSON import.
  - 5: OCR (deferred).
- **Tests:**
  - Unit: +2 `PurchaseOrderTests`.
  - Integration: `PurchaseInvoiceTests` (7) covers the full receive, the per-supplier uniqueness, retry, coded refusals with stock unchanged, lookup, an item created from a scan and invoiced, and tenant isolation.
  - e2e: `purchase-invoice.spec.ts` (ar/en × desktop/phone), plus the invoice screen, new-item dialog and confirmation in the localization audit.
  - Screenshots: `docs/ui-review/purchase-invoice/`.

## Phase 2 — new selling prices, internal barcodes, shelf labels (2026-12-18, PR #31)

- **New selling price on an invoice:** a line whose cost differs from the item's current cost shows a choice under it: keep the price (default), the suggested price, or another price.
  - Suggested = current price × new cost ÷ old cost, rounded to the cent (keeps the margin ratio); none when the old cost or price is 0.
  - A warning shows when the chosen price is below the new cost; "another price" must be > 0 (client key `purchases.editor.errors.newPrice`).
  - `RecordPurchaseInvoiceRequest.PriceUpdates: [{ variantId, sellingPrice }]` is applied in the invoice's transaction, after the stock posting. A retry with the same id returns the recorded invoice and changes no price.
  - Validator codes: `PURCHASE.PRICE_UPDATE_NOT_ON_INVOICE` (param `variantId`), `PURCHASE.DUPLICATE_PRICE_UPDATE`, `PURCHASE.PRICE_UPDATE_INVALID`.
  - The confirmation says how many selling prices change.
- **Internal barcodes:** `POST /api/product/barcodes/internal` → `{ barcode }`, the tenant's next free EAN-13 `200` + 9-digit sequence + check digit (GS1 in-store range). Counter `Tenants.LastInternalBarcodeNumber` (atomic `UPDATE … RETURNING`); codes already on a variant (typed by hand) are skipped, up to 20 tries, then `PRODUCT.BARCODE_GENERATION_FAILED`. Nothing is saved by the call. A "Generate barcode" button sits by the barcode box in the New item dialog, and in the product form's variant row while its barcode is empty; typing or scanning a code works as before.
- **Shelf labels:** "Print labels" on any order with received units (primary once fully received). The dialog is shared with the Products screen since 2026-12-21 (`shared/components/label-print/`, keys `labels.*`, see [[Product Catalog]]). One label per unit received by default; each count can change, 0 skips, at most 1,000 per print.
  - Sizes: roll 50 × 25 mm (one per page) or A4 3 × 8 (70 × 37 mm); the choice is kept on the device (`localStorage` `pms.labelSize`).
  - A sticker shows name, options, selling price (locale `money`) and the barcode as bars with its digits; an item without a barcode prints its SKU as Code 128 (nothing drawn if the SKU isn't ASCII).
  - Bars are drawn by `shared/barcode/barcode-encoder.ts` (EAN-13, UPC-A, Code 128 B/C; output checked against python-barcode) into `<app-barcode>` SVG: no library, no network, so it works offline. Printing copies the rendered sheet into a throwaway iframe and calls `window.print()`; the preview in the dialog uses the same CSS at real size.
  - `PurchaseOrderLineDto` now carries `Barcode`, `SellingPrice`, `Attributes`; `PurchasableVariantDto` carries `SellingPrice`.
- **Tests:** unit `Ean13Tests` (11); integration `InternalBarcodeTests` (4) and +2 in `PurchaseInvoiceTests`; e2e `barcode-labels.spec.ts` (ar/en desktop + an Arabic phone run), and the price choice and labels dialog in the localization audit.

## Barcode follow-ups (2026-12-18, PR #32)

- **Attributes in the New item dialog:**
  - While adding a new category, the user can add attribute rows (name and this item's value; add/remove; up to `CATEGORY_LIMITS.maxAttributesOnCreate` = 10).
  - A chosen category that has attributes shows one value field per attribute.
  - The values are saved on the item (`attributeValues`), so its labels print them.
  - The category is created once: a retry after a failed product save reuses it.
  - Client errors: `purchases.quickCreate.errors.attributeName` (a value with no name) and `attributeDuplicate`.
  - Backend: `POST /api/category` takes optional `attributes: [{ label, key? }]` (see [[Product Catalog]]).
- **Label layout:**
  - Name and options lines are tall enough for Arabic descenders.
  - The bars take the space left and never cover text.
  - The digits are centred under the bars and always LTR.
  - The price has its own line.
  - A long Code 128 SKU wraps instead of ending in "…".
  - Bar drawing is unchanged.
  - The print job's title is ASCII, `labels-PO-000123` (`labelFileTitle`; the order number is padded to `LABEL_PRINTING.fileNumberDigits`), so a saved PDF gets that name. The page title comes back after printing. The unused `purchases.labels.printTitle` key is gone.
- **Dropped:** "the PDF won't open". It opens.
- **Tests:**
  - Unit: `CreateCategoryValidationTests` (5).
  - Integration: `CategoryAttributesTests` (5).
  - e2e: `label-layout.spec.ts` (6). It measures each printed sticker for roll and A4 in ar and en, and runs a new category with two Arabic attributes through to the labels. Against the old CSS, the measurements fail: the Arabic name is cut, the digits are off-centre and the price overlaps the digits.

## Phase 3 — import the supplier's invoice from Excel/CSV (2026-12-18, branch `feature/purchase-invoice-import`, pushed, no PR yet)

- **Where:** "Import from file" beside the scan box on `/purchases/invoice` only (not the PO editor). It needs the supplier chosen first (`purchases.import.needSupplier`).
- **The file is read in the browser.** The server never receives it, only the codes.
  - `.xlsx`: fflate unzips only the workbook, its rels, the shared strings and the worksheets, and refuses a zip that would unpack past 20 MB before expanding it. `DOMParser` reads the XML; the first sheet is read. A password-protected workbook (OLE file) gets its own message.
  - `.csv`: UTF-8 (BOM or not) if it decodes strictly, else Windows-1256 (Arabic Excel's "CSV"). The delimiter (`,` `;` Tab) is detected; quoted fields may hold delimiters, quotes and line breaks.
  - Limits (`INVOICE_IMPORT`): 2 MB, 1,000 data rows (+ a header row). `fflate` moved from devDependencies to dependencies; no new package.
  - Numbers: Arabic-Indic digits, `٫` `٬`, `1,250.50` / `1.250,50` / `12,5`, a currency word around them. Codes get Western digits.
- **Step 1, columns:** supplier code, barcode, SKU, item name, quantity (required), unit cost (required), and at least one code column. Guessed from English or Arabic headers (letter variants and diacritics folded); the choice is kept per supplier on the device (`localStorage` `pms.importMapping.<supplierId>`). "The first row holds column names" can be unticked. A preview shows the first 5 rows with the chosen columns marked. "Download the Excel template" writes an `.xlsx` (write-excel-file, lazy) with the headers in the user's language, right-to-left in Arabic.
- **Step 2, review every row:** one `POST …/invoices/import/match` for all rows with a code. Each row shows its file row number, code, item, quantity, unit cost and a status chip, with a status rail on the inline-start edge. Filters: needs a decision (the default when any), ready, not found, not sold anymore, two costs, bad number, skipped.
  - Not found / inactive: **Find item** (search inline) or **New item** (the New item dialog, prefilled with the row's name, cost, barcode and SKU or supplier code). Every undecided row with the same supplier code gets the same item.
  - Bad quantity (not a whole number 1–100,000) or cost: only **Skip**. Any row can be skipped and brought back.
  - **An item at two costs** (in the file, or in the file and already on the invoice): marked; the user picks one of the costs or the weighted average (decided 2026-12-18). Same cost: the quantities just add up.
  - "Next" waits until every row is decided ("N rows need a decision").
- **Step 3, add:** lines, units, total, codes to save, rows skipped, the codes with their items. The lines are merged per item; one already on the invoice gets the units and the chosen cost. An invoice still takes at most 500 lines: past that, "Add" is refused with a message (decided 2026-12-18; the file limit is 1,000 rows).
- **Supplier item codes (`SupplierItemCodes`):** learned only when the invoice is saved, from rows whose item the user picked or created (`RecordPurchaseInvoiceRequest.SupplierItemCodes: [{ variantId, code }]`). A code already learned moves to the item picked this time. A removed line drops its code; changing the supplier after an import drops them all (`purchases.import.codesCleared`). Case is ignored (decided 2026-12-18). No screen to manage them yet (decided).
- **Matching:** `POST /api/purchase-orders/invoices/import/match` `{ supplierId, rows: [{ supplierCode?, barcode?, sku? }] }` → one `{ status: Matched|NotFound|Inactive, matchedBy?: SupplierCode|Barcode|Sku, item? }` per row, in order. Supplier code (this supplier's only) → barcode (exact) → SKU (any case); an active item wins over an inactive one further up. Three set queries whatever the row count; read-only; not paged (a lookup of at most 1,000 codes). 400 `PURCHASE.IMPORT_TOO_MANY_ROWS` (param `max`), `PURCHASE.IMPORT_ROW_NO_CODE` (param `row`), `SUPPLIER.INACTIVE`; 404 `SUPPLIER.NOT_FOUND`.
- **Recording with codes:** `PURCHASE.SUPPLIER_CODE_NOT_ON_INVOICE` (param `variantId`), `PURCHASE.DUPLICATE_SUPPLIER_CODE` (param `code`). A unique-index race while saving (two invoices learning one new code, or the same invoice number at once) is now a 409; a retry with the same id gets the coded answer.
- **Code:** slice `MatchInvoiceImport`; `Common/ImportMatchCodes`; `PurchaseLimits.MaxImportRows`; entity `SupplierItemCode`; frontend `features/purchases/invoice-import/` (`xlsx-reader`, `csv-reader`, `import-numbers`, `import-rows` — pure — `import-template`, `invoice-import-dialog`); `QuickProductDialog` takes a `prefill`.
- **Design:** Superdesign drafts (project "PMS — Invoice import from file"), built with the frontend-design guidance in the existing dark system.
- **Tests:** unit `InvoiceImportValidationTests` (8); integration `PurchaseInvoiceImportTests` (6: match order, inactive/not found, learning and moving codes, retry learns nothing, coded refusals, 1,000/1,001 rows, inactive supplier, tenant isolation); e2e `invoice-import.unit.spec.ts` (13, Node: numbers, CSV encodings, column guessing, rows, conflicts, result, template) and `purchase-invoice-import.spec.ts` (ar/en desktop + ar phone: xlsx → new item, hand match, cost choice, skip → received, codes then match by themselves; a Windows-1256 CSV), plus the dialog's three steps in the localization audit.
- **Not built:** a screen to manage supplier codes, import in the PO editor, ETA e-invoice JSON/QR (phase 4), OCR (phase 5).

## Paying suppliers (2026-11-07, branch `feature/po-payments`)
Deliberately simple: it tracks numbers only — what was paid to each supplier and what is still owed. No payment methods, references or statement page.
- **On a PO** (detail page, "Payment" card): record any number of payments (amount, date, optional note); **Pay the remaining X** fills in the whole rest; each payment can be **removed** if entered by mistake (it stays in the history, struck through, with who removed it and when).
- **Amount to pay** = the order total while goods are still coming (Ordered, PartiallyReceived); what actually arrived once the order is Received or Closed — an order closed short is only owed for what came. Drafts and cancelled orders aren't paid (`PURCHASE.NOT_PAYABLE`).
- **Remaining** = amount to pay − paid. A payment can't exceed what's left (`PURCHASE.PAYMENT_EXCEEDS_REMAINING`, param `remaining`); a payment date can't be after **today at the order's branch** (its `Stores.TimeZone`, since 2026-12-20; no slack day any more), checked in the handler; a payment without a date is dated that day.
- **Payment status** (derived, never stored): `Unpaid`, `PartiallyPaid`, `Paid`, `Overpaid`. **Overpaid** can't come from a payment — only from paying in full and then receiving goods cheaper than ordered, or closing short after paying; the supplier then owes the difference (shown as "credit").
- An order with payments can't be cancelled (`PURCHASE.HAS_PAYMENTS`) — remove them first.
- **Suppliers list:** an **Owed** column (sum of remaining over sent, not cancelled orders; negative = credit) linking to `/purchases?supplierId=…&owedOnly=true`, and an "Owed only" filter. **PO list:** Paid / Remaining / payment-status columns and a payment filter (any status code, or "still to pay").
- Concurrency: `PaidTotal` lives on the PO row (xmin) — two people paying the same remainder at once: one wins, the other gets 409. Resending a payment with the same client id records it once.
- Endpoints: `POST /api/purchase-orders/{id}/payments` `{ id, amount, paidOn?, note? }`, `POST /api/purchase-orders/{id}/payments/{paymentId}/remove`; `GET /api/purchase-orders?paymentStatus=&owedOnly=`; `GET /api/suppliers?owedOnly=`. Use cases `RecordPurchasePayment`, `RemovePurchasePayment`; SQL filters in `Common/PurchasePaymentFilters` restate `PurchaseOrder.AmountToPayOf` — keep them in step.

## Rules
- Life cycle: `Draft` (editable) → `Ordered` (lines locked) → `PartiallyReceived` → `Received` (automatic once every line is complete). `Closed` = partially received and the rest won't come (reason required). `Cancelled` = Draft or Ordered with nothing received.
- **Over-receipt is refused** (`PURCHASE.OVER_RECEIPT`) — extra units go in through a stock adjustment.
- **Note rule (deliberate change from the original spec):** a note is required only when a received **cost differs** from the ordered cost (`PURCHASE.NOTE_REQUIRED`) and a **reason** when closing short. Partial deliveries on their own need no note — the spec's "comment whenever actual ≠ expected" would make the normal case a chore.
- **Cost rule (weighted average, 2026-12-18):** a delivery moves `CostPrice` to the weighted average of the units on hand in **all stores** and the units received: `(onHand × cost + qty × unitCost) / (onHand + qty)`, rounded to 4 places (`WeightedAverageCost.Blend`, Domain). With nothing on hand (or negative stock) the delivery's cost is taken as is. The primary variant's average also becomes `Products.BaseCost` (the product form's default cost), which receipts never touched before. Runs in `Common/Inventory/InventoryCostAveraging`, called by `ReceiptStockPosting` (PO receipt, purchase invoice, Excel import) **before** stock rows change, inside the same transaction. Sales keep the cost of their moment (`SalesOrderLines.UnitCost`), so past profit never changes. `GoodsReceiptLines.UnitCost` keeps each delivery's own cost. Before this, the last received cost simply replaced `CostPrice` (old stock ignored) and `BaseCost` stayed at its first value.
- **New item dialog** (2026-12-18 fixes): the body scrolls when a new category's attribute rows push the prices and the Save button down (root cause: its `<form>` wraps `.modal-body` + `.modal-footer`, so the body never got a bounded height; fixed globally by `.modal-panel > form` in `styles.scss`, plus `90dvh` for phones). The SKU is built from the item's name and its attribute values in order (`بنطلون ميلتون` + L + كحلي → `بنطلون-ميلتون-L-كحلي`, every word in its place since 2026-12-19, `shared/utils/sku.ts`), or is the scanned code when no value is filled; a SKU typed by hand is kept, clearing the box brings the built one back; an imported row's SKU is kept.
- **New item without a scan (2026-12-24, NEW-02):** with nothing scanned and no attribute values, the SKU is built from the item's name (`شاي أخضر` → `شاي-أخضر`); it used to stay empty and the save was refused. A scanned code is still the SKU when there are no attribute values. e2e `dialog-defaults.spec.ts`.
- PO numbers are **sequential per tenant** (`Tenants.LastPurchaseOrderNumber`, same atomic `UPDATE … RETURNING` as receipt numbers), shown as `PO-12`.
- Idempotent receipts: the client sends the receipt id; resending it returns the order unchanged.
- Concurrency: `xmin` on `PurchaseOrders`. The receive handler saves the order update **first** inside its transaction so a concurrent receipt waits on the row lock and gets **409** — instead of racing to insert the same new `InventoryStock` row (a unique-index violation → 500). Found by `ConcurrentReceipts_NeverOverReceive`.
- Inactive suppliers/stores: refused on create, edit and submit (`SUPPLIER.INACTIVE`, `PURCHASE.STORE_INACTIVE`); receiving also needs the store active.
- Permissions: none yet — any signed-in user can create, send, receive, close and cancel (as with void and returns).

## Endpoints
- `GET /api/suppliers?search&isActive&page&pageSize`, `GET /api/suppliers/{id}`, `POST /api/suppliers`, `PUT /api/suppliers/{id}`, `PUT /api/suppliers/{id}/active` `{ isActive }`
- `GET /api/purchase-orders?search&status&supplierId&storeId&page&pageSize`, `GET /api/purchase-orders/totals` (count per status, same filters minus status), `GET /api/purchase-orders/variants?search` (item picker with `costPrice`), `GET /api/purchase-orders/{id}`
- `POST /api/purchase-orders` (draft), `PUT /api/purchase-orders/{id}` (draft only), `POST …/{id}/submit`, `POST …/{id}/cancel`, `POST …/{id}/close` `{ reason }`, `POST …/{id}/receipts` `{ id, note?, lines: [{ lineId, quantity, unitCost }] }`

Application: `Features/Purchasing/` — CreateSupplier, UpdateSupplier, SetSupplierActive, GetSuppliers, GetSupplier, CreatePurchaseOrder, UpdatePurchaseOrder, SubmitPurchaseOrder, CancelPurchaseOrder, ClosePurchaseOrder, ReceivePurchaseOrder, GetPurchaseOrders, GetPurchaseOrderTotals, GetPurchaseOrder, GetPurchasableVariants; `Common/` holds the projection, filters, guards, status codes and `PurchaseLimits`. Domain rules live in `PurchaseOrder` (`SetDetails/SetLines/Submit/Cancel/Close/Receive`).

## Data model (migration `AddPurchasing`)
See [[Database Schema]] §7 — `Suppliers`, `PurchaseOrders`, `PurchaseOrderLines`, `GoodsReceipts`, `GoodsReceiptLines`, `Tenants.LastPurchaseOrderNumber`.

## Localization
- Status codes are the enum names → `purchases.status.*` (`Draft`, `Ordered`, `PartiallyReceived`, `Received`, `Closed`, `Cancelled`; the mock's `Pending`/`Partial` keys are gone). Supplier status uses `common.active`/`inactive`.
- Namespaces: `purchases.*` (incl. `editor`, `detail`, `receive`, `closeDialog`, `submitDialog`, `cancelDialog`), `suppliers.*` (incl. `form`). Errors: `SUPPLIER.*`, `PURCHASE.*`.
- Supplier names, contacts, notes, receipt notes and close reasons are data, any language; phone/email render LTR. PO numbers show as `PO-12` in both languages.
- Unit costs keep up to 4 decimals → new `unitMoney` pipe (`LocaleFormatService.unitMoney`); totals via `money`; expected dates are calendar dates (`yyyy-MM-dd`) turned into local dates (`localDate`) so they never shift a day.

## Tests
- Payments: unit `PurchasePaymentTests` (7) — partial → paid, the cap, drafts/cancelled, closed short, overpaid after cheaper goods, removing, cancel blocked; integration (5 more in `PurchasingTests`) — paid/remaining on the order and supplier "owed" across orders, codes, closed short, idempotent + concurrent payments, filters and tenant isolation; e2e — the audit covers the payment card, dialog (with an error), history and remove dialog; `features.spec.ts` pays part, follows the supplier's Owed link, pays the rest.
- Unit: `PurchaseOrderTests` (11) — draft editing, status flow, partial → received, over-receipt, foreign line, note rule, close/cancel rules.
- Integration: `PurchasingTests` (13, PostgreSQL) — supplier CRUD with Arabic data, case-insensitive names per tenant, validation codes, numbering and draft editing, partial receipts (stock, audit, cost price, supplier totals), over-receipt rollback, idempotent receipts, concurrent receipts (one wins, others 409/400), close/cancel, inactive supplier/store and bad lines, tenant isolation, list/search/status counts, item picker.
- e2e: localization audit covers `/suppliers` (+ add dialog), `/purchases/new`, PO detail, receive dialog (incl. the note-required state), close dialog and the list; `features.spec.ts` runs an Arabic supplier → PO → partial receipt → stock check.

## Related
[[Inventory Management]] · [[Product Catalog]] (cost/price resolution) · [[Database Schema]] §7 · [[Localization]] · [[Implementation Status]]

## Reports
Supplier reports (2026-11-21) read this data: the **Suppliers** tab on `/reports` shows per supplier what was received and paid in a period, what is owed now and its age since delivery, delivery time and on-time share, and cost changes between deliveries — see [[Reports & Analytics]].

## Buying above the selling price (2026-12-19)
- PO editor: a line whose unit cost is above the price the item will sell for shows "The selling price will be below this unit cost." under the cost box (`buysAbovePrice`). An invoice that changes the cost already warns in its price choice (`sellsBelowCost`); the two never show together.
- New item dialog: the same warning when the selling price typed is below this purchase's cost. Both warn only. See [[Product Catalog]] for the products-page side.

## Regression fixes (2026-12-22)

- **Regression B05, B08, B13 (2026-12-22):** a receipt locks its branch before posting stock; the same receipt or payment sent twice at the same moment is saved once; two suppliers with one name at the same moment: the second gets `SUPPLIER.NAME_TAKEN`.
