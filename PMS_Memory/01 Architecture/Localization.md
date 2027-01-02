---
tags: [architecture, localization, i18n, rtl]
---

# Localization (Arabic / English)

PMS is **bilingual: English and Arabic (RTL)**. Every screen, message, status and number format follows the **signed-in user's** language. **User data is never translated** and may be entered in **any language**.

**Status: 🟢 done** — backend, frontend, every screen, formatting, any-language data, and an e2e suite that enforces it. See [[Implementation Status]].

## Decisions (agreed 2026-10-03)
| Topic | Decision |
|---|---|
| UI translation | **Transloco** runtime JSON (`src/Frontend/public/i18n/{en,ar}.json`) — one build, instant switching |
| API messages | **Codes only.** The API returns `{ code, devMessage, field?, params? }`; the UI translates `code`. `devMessage` is English, for logs/Swagger only — never shown |
| Data | **No data translation.** Names, categories, attribute keys/values, SKUs, store names… are stored and shown exactly as typed, in any script |
| Whose language | **Per user** (`Users.PreferredLanguage`), not per tenant. Before sign-in: last choice on the device → browser language |
| Receipts | **Printed receipts are English-only** — `features/pos/receipt/receipt.component.ts` is the one template with literal English labels (hidden on screen, printed via an iframe, `lang="en" dir="ltr"`, formatted with `LocaleFormatService.receiptMoney/receiptDate`). Product/store names still print as entered |
| Reports | Follow the **user's** language |
| Digits | Arabic UI uses **Western digits** (`ar-EG-u-nu-latn`) — SKUs, prices and totals read the same everywhere |
| Currency | One per tenant (`Tenants.CurrencyCode`), sent to the UI as `user.currencyCode` |

## Backend
- `PMS.SharedKernel/Common/ErrorCodes.cs` — catalogue of every error code (e.g. `PRODUCT.SKU_TAKEN`, `VALIDATION.MAX_LENGTH`). **Codes are a public contract**; renaming one breaks the UI.
- Throw `BusinessRuleException` (400) / `NotFoundException` (404) with a code and `(key, value)` params. Permission failures come from the pipeline, never a handler: 403 `AUTH.FORBIDDEN` (`params.permission`) and 401 `AUTH.USER_DISABLED`, both translated under `errors.AUTH.*`. Never `InvalidOperationException` for business rules (it becomes 500 `COMMON.UNEXPECTED`).
- FluentValidation: custom rules add `.WithErrorCode(ErrorCodes.X)`; built-ins map to `VALIDATION.*` with params (`maxLength`, `comparisonValue`…) via `ValidationErrorMapper`. Messages are pinned to English (they're only `devMessage`).
- `Users.PreferredLanguage` (`en`/`ar`), returned by login/register/`/me`; changed with `PUT /api/auth/me/preferences`.
- **Any-language data:** never restrict input to `a-z` — use `\p{L}\p{M}\p{N}` (letters, combining marks such as Arabic diacritics, digits). `AttributeKey.Normalize` and tenant slug generation already do.
- Details: [[Backend Architecture]] → *Error contract*.

## Frontend
- `core/i18n/language.service.ts` — active language; sets `<html lang dir>`; loads before first render; saves the user's choice to the server.
- `core/i18n/error-message.service.ts` — `errors.message(e)` turns any API failure into translated text (`errors.<CODE>` + `fields.<name>`). `ApiService` normalizes every failure to `ApiRequestError`.
- `core/i18n/locale-format.service.ts` + `shared/pipes/locale-format.pipes.ts` — `appDate` (`date`/`dateTime`/`time`/`dayMonth` for chart axes), `appNumber`, `money` (tenant currency), `appPercent` (`signed` for trends); `LOCALE_PIPES` imports all four.
- `shared/components/language-switcher` — topbar + login/register.
- **RTL:** CSS logical properties only (`margin-inline-start`, `inset-inline-end`, `border-inline-start`, `text-align: start`…). Direction-specific icons get `class="flip-rtl"`. Emails/passwords/URLs/phones type LTR. Font: Inter + IBM Plex Sans Arabic.
- **Data in any script (2026-12-19):** User data (names, categories, SKUs, notes) gets `class="data"` (global in `styles.scss`: each string takes its own direction, alignment pinned to the page) or, inline next to translated words, `<bdi>`; a name passed into a translation goes through `isolate()` (`shared/utils/bidi.ts`). Checked by `e2e/bidi-alignment.spec.ts`. Never `unicode-bidi: plaintext` alone: it makes `text-align: start` follow the string, so an English name drifts to the left of an Arabic table.
- Templates: `<ng-container *transloco="let t">` + `t('key')`. **Never name a loop variable `t`.**
- Details: [[Frontend Architecture]] → *Localization*.

## ✅ Localization checklist for every NEW feature (definition of done)
A feature isn't done until all of these hold:

**Backend**
- [ ] Every failure path returns an **`ErrorCodes` code** (add new constants there), with params for any value the message needs — no user-facing text in the API.
- [ ] Status / type / reason fields are sent as **stable codes** (`"Completed"`, `"wrongSize"`), never display labels.
- [ ] Text inputs accept **any script** — no `a-z`/`A-Z` regexes on user data; use `\p{L}\p{M}\p{N}`. Add a multilingual round-trip test (see `MultilingualDataTests`).
- [ ] Amounts are numbers, dates are ISO/UTC — never pre-formatted strings.

**Frontend**
- [ ] Every label, button, placeholder, `title`, `aria-label`, empty/loading state and client-side validation message is a **translation key** in **both** `en.json` and `ar.json` (namespace = feature name).
- [ ] Each new `ErrorCodes` value has an `errors.*` translation in both files.
- [ ] API errors are shown via `ErrorMessageService.message(e)` — never `e.message`.
- [ ] Codes from the API are translated (`t('feature.status.' + code)`); data is shown as-is.
- [ ] Dates/numbers/money/percents use the **locale pipes** — never `toFixed`, `toLocaleString`, `$`, or Angular's `date`/`currency`.
- [ ] Layout uses **logical CSS properties**; arrows/chevrons get `flip-rtl`; checked in Arabic (RTL).
- [ ] User data shown as typed carries `class="data"` (or `<bdi>` inline, `isolate()` inside a translation), so an English name reads and lines up correctly on an Arabic page and vice versa.
- [ ] Forms that validate themselves use `novalidate` (browser bubbles ignore the app language).
- [ ] Filters keep **stable option values** separate from translated labels.

**Verification**
- [ ] `npm run i18n:check` passes (key parity + every backend code translated).
- [ ] New routes/dialogs are added to `e2e/localization.spec.ts`; the feature's happy path + one error path go in `e2e/features.spec.ts` with Arabic data.
- [ ] `npm run e2e` and `dotnet test` pass.

- **Error reference (2026-12-21):** an unexpected server error (`COMMON.UNEXPECTED` with a `traceId`) is shown as `errors.COMMON.UNEXPECTED_WITH_REFERENCE` with `{{ reference }}` (passed through `isolate()`), so the user can quote it; without a reference the old message stays. Log lines are English and hold codes and ids, never translated text.

## Feature-specific localization notes (for upcoming work)
- [[POS & Checkout]] — on-screen POS + Sales history fully localized; **printed receipts English-only** (built); amounts via `money`; payment methods as codes (`cash`/`card`/`wallet`); order status as codes (`sales.status.*`); void errors `SALE.NOT_VOIDABLE`, `SALE.VOID_WINDOW_EXPIRED` (param `hours`). The e2e scanner ignores text under hidden ancestors (`checkVisibility`) and treats 8-hex sale numbers as technical tokens.
- [[Reports & Analytics]] — reports render in the user's language; server-generated exports (PDF/Excel) need their own translation strategy because the "codes only" rule has no UI to resolve codes.
- [[Returns & Refunds]] — built: reasons and conditions are codes (`returns.reasons.*`, `returns.conditions.*`); errors `RETURN.*` (`WINDOW_EXPIRED` param `days`, `QUANTITY_EXCEEDS_REMAINING` params `sku, sold, returned, requested`, …); the note is data in any language; the **printed return slip is English-only** like receipts (`pos/receipt/print-receipt.ts` is shared). Return numbers show as `R-12` (`returns.number`, same in both languages).
- [[Purchasing & Suppliers]] — built 2026-11-07: PO statuses are the enum names (`purchases.status.Draft` … `Cancelled`); namespaces `purchases.*` / `suppliers.*`; errors `SUPPLIER.*`, `PURCHASE.*` (`OVER_RECEIPT` params `sku, ordered, received, requested`, `NOTE_REQUIRED` param `sku`, `NAME_TAKEN` param `name`); supplier text, receipt notes and close reasons are data; PO numbers show as `PO-12` in both languages. Payments: `purchases.payment.*`, `purchases.paymentStatus.{Unpaid,PartiallyPaid,Paid,Overpaid}`, `suppliers.owed*`; errors `PURCHASE.NOT_PAYABLE`, `PAYMENT_EXCEEDS_REMAINING` (param `remaining`), `HAS_PAYMENTS`, `PAYMENT_NOT_FOUND`, `PAYMENT_ALREADY_REMOVED`, `PAYMENT_DATE_IN_FUTURE`, `INVALID_PAYMENT_STATUS_FILTER`. Purchase invoice (2026-12-17): `purchases.invoice.*`, `purchases.scan.*`, `purchases.quickCreate.*`; errors `PURCHASE.INVOICE_NUMBER_TAKEN` (param `number`) and `PURCHASE.ITEM_NOT_FOUND` (param `code`). The supplier invoice number is data, in any script. Phase 2 (2026-12-18): `purchases.priceSuggest.*`, `purchases.labels.*`, `products.barcode.*`; errors `PRODUCT.BARCODE_GENERATION_FAILED`, `PURCHASE.PRICE_UPDATE_NOT_ON_INVOICE` (param `variantId`), `PURCHASE.DUPLICATE_PRICE_UPDATE`, `PURCHASE.PRICE_UPDATE_INVALID`. Printed labels follow the user's language and direction (the page `dir` goes to the print frame); names print as typed, the barcode digits stay LTR. Arabic uses "إزالة" for removing everywhere so a button's aria-label contains its visible text (the audit caught "حذف" vs "إزالة"). New **`unitMoney` pipe** (`LocaleFormatService.unitMoney`) for unit costs/prices with up to `PRICE_SCALE` (4) decimals; calendar dates from the API (`yyyy-MM-dd`, e.g. `expectedDate`) go through `localDate()` before `appDate` so they never shift a day.
- [[Inventory Management]] — page redesign 2026-12-18: namespace `inventory.overview.*` (tiles, `value.*`, `slow.*`, `top.*`, `categories.*`, `stores.*`); `inventory.totalSkus` removed; `inventory.overview.runningOut.*` removed 2026-12-18 with its section; `inventory.notStocked` for a row never stocked at that branch. Counts use `appNumber` (also inside translated sentences such as "of {{count}} products"), values `money`, margin `appPercent`. No new error codes: the endpoint reuses `VALIDATION.INVALID` and `STORE.NOT_FOUND`. Product, category and branch names are data.
- [[Reports & Analytics]] — built 2026-11-21: namespaces `dashboard.*` and `reports.*` (periods, tabs, kpi, stats, sort codes, columns, stock); errors `REPORT.INVALID_RANGE`, `RANGE_TOO_LONG` (param `maxDays`), `INVALID_SORT` (`sort`). Reports return numbers, ISO dates and codes; trend days come back as `yyyy-MM-dd` in the **branch's time zone** (the main zone for all branches, decided by the server since 2026-12-20) and are passed to `appDate:'dayMonth'` as calendar dates. Category/product/store names are data. Exports (2026-11-21) are generated **in the browser in the user's language** (Excel via write-excel-file, RTL sheets for Arabic; PDF via the browser print dialog), so no server-side translation is needed.
- Time zones — built 2026-12-20: keys `settings.general.timeZone` / `timeZoneHint` / `timeZoneSaved`, `stores.timeZone` / `timeZoneHint`; error `COMMON.INVALID_TIMEZONE` (param `timeZone`). Zone options read "localized name — IANA id (GMT offset)" (`LocaleFormatService.timeZoneLabel`); the IANA id is data. Dates are shown in the business's zone (the branch's for its sales and returns), not the computer's; the scanner's IANA pattern covers multi-part ids (`America/Argentina/Buenos_Aires`).
- Invoice import (phase 3, 2026-12-18): namespace `purchases.import.*` (steps, file, columns, fields, filters, status, matchedBy, actions + actionLabels, search, conflict, summary, errors); errors `PURCHASE.IMPORT_TOO_MANY_ROWS` (param `max`), `IMPORT_ROW_NO_CODE` (param `row`), `SUPPLIER_CODE_NOT_ON_INVOICE` (param `variantId`), `DUPLICATE_SUPPLIER_CODE` (param `code`). Match status and "matched by" travel as codes (`Matched/NotFound/Inactive`, `SupplierCode/Barcode/Sku`). File content (names, codes) is data in any script; codes render LTR; numbers in a file may use Arabic-Indic digits and `٫ ٬`. The Excel template's headers follow the user's language (and the import recognises both). The audit's scanner now treats `Excel` and `CSV` as technical words.
- Barcode follow-ups (PR #32): error `CATEGORY.DUPLICATE_ATTRIBUTE` (param `key`); keys `purchases.quickCreate.{attributes, attributeName, attributeNameN, attributeValue, attributeValueN, removeAttribute, addAttribute, attributesHint, errors.attributeName, errors.attributeDuplicate}`; `purchases.labels.printTitle` removed (the print job's title is ASCII `labels-PO-…`, not translated). Label digits are LTR in both languages; attribute names and values are data.
- Shelf labels from the Products screen (2026-12-21): the label dialog moved to `shared/components/label-print/`, so its keys moved from `purchases.labels.*` to a namespace of its own, `labels.*` (+ `subtitlePurchase`, `subtitleProducts`, `nothingToPrint`, `branch`, `which`, `scopeAll/Filtered/Changed`, `wasPrice`, `product`, `fileTitle`); Products adds `products.printLabels`, `priceChangedSince`, `clearPriceChanged`, `priceChangedOn`, `wasPrice`. The "price changed since" day is a day in the business's main zone. No new error codes.
- Cashier report (2026-12-19): `reports.tabs.cashiers`, `reports.cashiers.*` (kpi, columns, figures, export, `ownOnly`, `hint`, `empty`), export sheet `reports.export.sheets.cashiers`; no new error codes (the range errors are the shared `REPORT.*`). Cashier names are data.
- Supplier reports (2026-11-21): `reports.suppliers.*` (kpi, columns, aging buckets, cost changes), `reports.tabs.suppliers`, export sheets `suppliers` / `aging` / `costChanges`; supplier and item names are data.
- [[Pricing, Discounts & Promotions]] — built 2026-12-16: namespaces `pricing.*` (`type.*` `percentage`/`fixed`/`buyXGetY`, `scope.*` `all`/`categories`/`products`, `status.*` `active`/`scheduled`/`expired`/`inactive`, `form.*`), `pos.discount.*`, `sales.discount.*` (sources `promotion`/`line`/`order`), `reports.stats.discounts`, `reports.profit.discountsGiven`; errors `PROMOTION.NOT_FOUND`, `INVALID_TYPE` (`type`), `INVALID_SCOPE` (`scope`), `INVALID_PERIOD`, `TARGET_REQUIRED`, `INVALID_BUY_GET` (`max`), `INVALID_VALUE` (`max`), `DISCOUNT.EXCEEDS_PRICE` (`max`), `FREE_ITEM` (`max`), `FREE_SALE`, `INVALID_KIND` (`kind`), `INVALID_VALUE` (`max`). Promotion names and discount reasons are data. Receipt discount lines are English (`Sale discount 10%`, `You saved`); a promotion's name prints as entered.
- Paying with points (2026-12-16): `sales.payment.points`, `pos.points.*`, `settings.loyalty.redemption*` / `pointValue*` / `minRedeemPoints`, `customers.ledger.type.redeem` / `redeemReversal`, `returns.pointsRefunded` / `moneyRefunded`, `returns.wizard.donePoints`; errors `PAYMENT.POINTS_OFFLINE`, `POINTS_NEED_CUSTOMER`, `POINTS_INVALID`, `POINTS_NOT_REFUND_METHOD`, `LOYALTY.POINT_VALUE_INVALID` (`max`), `MIN_REDEEM_INVALID` (`max`), `REDEMPTION_DISABLED`, `BELOW_MIN_REDEEM` (`min`), `INSUFFICIENT_POINTS` (`balance`, `points`). Receipt prints `Points (N pts)`.
- [[Multi-Store & RBAC]] — users (2026-12-18, RBAC phase 2): namespaces `users.*` (`status`, `actions`, `notice`, `form`, `permissionGroups`, `disableDialog`, `resetDialog`), `permissions.*` (one label per permission key, nested by its dots), `auth.changePassword.*`, `nav.changePassword`; errors `AUTH.SESSION_CHANGED`, `PASSWORD_CHANGE_REQUIRED`, `WRONG_PASSWORD`, `PASSWORD_UNCHANGED`, `USER.NOT_FOUND`, `EMAIL_TAKEN` (param `email`), `LAST_ADMIN`, `CANNOT_DISABLE_SELF`, `ROLE_NOT_ALLOWED`, `STORE_REQUIRED`, `ROLE.NOT_FOUND`. Roles and permissions travel as codes/keys; user names are data in any script; emails render LTR.
- [[Expenses]] — built 2026-11-21: namespaces `expenses.*` (incl. `expenses.frequency.*` codes and `expenses.suggested.*` starter categories, shown in the user's language and saved as typed), `reports.profit.*`, `nav.expenses`; errors `EXPENSE.NOT_FOUND`, `RECURRING_NOT_FOUND`, `INVALID_FREQUENCY` (param `frequency`), `END_BEFORE_START`. Categories and notes are data in any language.
- [[CRM & Loyalty]] — built: customer names any-language; phone numbers rendered LTR and matched on digits in any script; tiers and ledger types as codes (`customers.tier.*`, `customers.ledger.type.*`); `errors.CUSTOMER.*` / `errors.LOYALTY.*`; receipt lines English.
- [[Offline Sync]] — translation JSON must be cached by the service worker; errors from queued syncs keep their codes.
- Emails/SMS (receipts, password reset) — no UI to translate codes; decide per message (likely user/customer language templates on the server).

- **Partial payments (2026-12-19):** codes `PAYMENT.PARTIAL_NEEDS_CUSTOMER`, `PAYMENT.POINTS_NOT_COLLECT_METHOD`, `SALE.ALREADY_PAID`, `SALE.NOT_COLLECTABLE`; payment status goes out as a code (`sales.paymentStatus.Paid|PartiallyPaid`); review reason `partial-without-customer`; namespaces `pos.partial.*`, `sales.collect.*`, `returns.wizard.owedFirst|doneCredited`, `reports.outstanding`. The receipt and slip stay English (`Paid`, `Balance due`, `Off balance due`).
- **Settings → General and Payment methods (2026-12-20/21):** namespaces `settings.general.business*` / `moneyTimeTitle` / `currencyHint`, `settings.security.*`, `settings.payments.*`, `settings.receipts.*` (`settings.comingSoon` removed: no placeholder left); the receipt preview is English like the printout and marked `data-english-only`, which the e2e scanner skips; error `PAYMENT.METHOD_DISABLED` (`method`); review reason `payment-method-disabled`. The business name and phone are data (`.data`, `dir="auto"` / `ltr` for the phone).

- [[Desktop Offline]] — built 2026-12-22 (PR #75): namespaces `setup.*` and `desktop.*` (backups, license, printers, support, recovery key), `settings.sections.{backups,license,printers,support}`, `permissions.system.manage`; errors `DESKTOP.*` (`NOT_AVAILABLE`, `SETUP_ALREADY_DONE`, `EMAIL_RESET_UNAVAILABLE`, `INVALID_RECOVERY_KEY`, `BACKUP_*`, `RESTORE_FAILED`) and `LICENSE.*` (`REQUIRED`, `INVALID`, `WRONG_KEY`, `OTHER_MACHINE`, `EXPIRED`). The activation code and recovery key are technical tokens shown in a monospace box. Backup file names are data. The printed recovery-key sheet is fixed text in both English and Arabic, like the printed receipt's labels.

- Platform admin panel (2027-01-02, PR A1): a second app with its own `projects/admin/public/i18n/{en,ar}.json` (namespaces `app`, `language`, `signIn`, `twoFactor`, `shell`, `home`, `account`, `fields`, `errors`) and its own language choice (`localStorage` `pms_admin_lang`; admins aren't `Users`, so no `PreferredLanguage`). New codes `PLATFORM.FORBIDDEN`, `TOTP_INVALID`, `TOTP_SETUP_NOT_STARTED`, `ACCOUNT_LOCKED` (param `minutes`) are translated there only; the shared `COMMON.*` / `AUTH.*` / `VALIDATION.*` codes the admin API sends are copied in. `npm run i18n:check` checks both apps (parity + codes each can receive). The authenticator code's six boxes stay LTR in Arabic; an admin's name is data and shows as typed. PR A2 added namespaces `common`, `pager`, `tenants`, `tenantUsers`, `roles`, `timeline`, `notes`, `userSearch` and codes `PLATFORM.TENANT_NOT_FOUND`, `TENANT_ALREADY_SUSPENDED`, `TENANT_NOT_SUSPENDED`, `TENANT_SUSPENDED`, `USER_INACTIVE`, `RESET_LIMIT_REACHED` (param `max`) there, and `AUTH.TENANT_SUSPENDED` in the shop app (the message a suspended shop's users see at sign-in). Shop names, user names and notes are data, shown as typed in any script.

## Testing
- `npm run i18n:check` — en/ar key parity and backend code coverage.
- `npm run e2e` (Playwright, `src/Frontend/e2e/`):
  - `localization.spec.ts` renders **every route and dialog** in en and ar and fails on text in the wrong language or raw keys (mock + seeded data allow-listed), plus a scanner self-test so it can't pass vacuously.
  - `features.spec.ts` walks every implemented feature as an Arabic-speaking admin with Arabic data, including translated server and client errors and the per-user language across reload and re-login.
- `dotnet test` — `ErrorContractTests`, `MultilingualDataTests`, `AttributeKeyTests`.

## Related
[[Backend Architecture]] · [[Frontend Architecture]] · [[Coding Rules & Conventions]] · [[Dark Theme Design System]] · [[Implementation Status]]

- **Emails are the one place the server writes user text** (2026-12-19): `AccountEmails` holds the password-reset email in English and Arabic (RTL HTML), picked by `Users.PreferredLanguage`. New codes: `AUTH.RESET_TOKEN_INVALID`, `COMMON.TOO_MANY_REQUESTS` (param `seconds`); keys `auth.forgot.*`, `auth.reset.*`, `auth.login.forgotPassword`.
