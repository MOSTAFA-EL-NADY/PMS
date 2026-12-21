---
tags: [conventions, rules]
---

# Coding Rules & Conventions

Source: `CLAUDE.md`, `docs/PMS Rules.md`. These are enforced expectations for this codebase, not suggestions — treat violations as bugs to flag.

## Working agreement — plan first (mandatory)
No feature, behaviour change, refactor or bug fix is implemented until the user has approved a written proposal: goal & scope, approach (with alternatives), code details per layer (files, types, signatures, endpoint contracts, schema/migrations), data flow & edge cases, localization, tests, docs, and open questions. Wait for an explicit go-ahead; a question or correction means revise and ask again. If the plan has to change materially during implementation, stop and re-confirm. Exempt: questions/explanations, read-only investigation, running tests/builds, requested git/PR actions, trivial edits dictated exactly. Full text: `CLAUDE.md` → "Working Agreement".

## Backend
- All APIs must be **async**
- All list queries **must support pagination** — return `ApiResponse<PagedResult<T>>` (`PMS.SharedKernel/Common/`)
- Use **`Select` projections** — never return full EF entities from a query handler
- **`AsNoTracking()`** for all read-only queries
- Avoid N+1 queries — check for missing `.Include()`/projection issues in list handlers
- **Explicit transactions required** for Sales, Returns, and Stock Adjustments (non-negotiable — these are the three places where partial writes would corrupt financial/inventory state)
- **Optimistic concurrency** on `InventoryStock` via PostgreSQL `xmin` — never write `QuantityOnHand` without going through the concurrency-checked path
- **Never access `ApplicationDbContext` directly from the Application layer** — go through `IGenericRepository`/`IUnitOfWork`
- **No business logic in Controllers** — controllers only dispatch MediatR commands/queries (see [[Backend Architecture]])
- Centralized exception middleware — never expose stack traces in production responses; log all unhandled exceptions
- FluentValidation for all commands (wired via a MediatR pipeline behavior)
- Serilog for structured logging (console + JSON file + Seq when `Diagnostics:SeqUrl` is set, wired 2026-12-21). Log ids, codes and counts — never a password, token, email, phone, request body, query string or headers; expected refusals are Information without a stack trace (see CLAUDE.md → Logging)
- Use database indexes deliberately — see [[Database Schema]] indexing strategy before adding a new hot-path query
- Generic Repository pattern — don't hand-roll a one-off repository when the generic one covers the case

## Code quality
- No duplicate logic
- No database logic inside the Application layer
- Keep methods small
- Meaningful naming over comments
- No half-finished implementations — if a feature is scaffolded ahead of time (e.g. `SaleTransactionDto` exists before POS is built), that's fine, but don't leave dead/unreachable code paths

## Frontend
- **Standalone components only** — no NgModules (see [[Frontend Architecture]])
- **NgRx** is the specified pattern for cart/session/store-context state — but it isn't implemented yet; don't assume a store exists, check [[Implementation Status]]
- **POS module must load and be interactive first** — treat this as a hard constraint on any routing/bundling change
- Offline mode target: IndexedDB via an Angular service, batch sync on reconnect (see [[Offline Sync]])

## Localization (every feature, front and back)
Full rules and the definition-of-done checklist: [[Localization]]. In short:
- **API returns codes, never user-facing text** — add to `ErrorCodes`, throw `BusinessRuleException`/`NotFoundException`, `.WithErrorCode(...)` on custom validation rules. Statuses/types go out as stable codes.
- **No UI string literals** — every label/placeholder/title/aria-label/message is a key in both `en.json` and `ar.json`; `npm run i18n:check` must pass.
- **Show API errors with `ErrorMessageService.message(e)`**, never `e.message`.
- **Format with the locale pipes** (`appDate`, `appNumber`, `money`, `appPercent`) — never `toFixed`/`toLocaleString`/hard-coded `$`/Angular `date`.
- **RTL-safe CSS** — logical properties only (`*-inline-start/end`), `flip-rtl` on directional icons.
- **User data in any language** — no `a-z`-only regexes; use `\p{L}\p{M}\p{N}`.
- **Tests** — new screens/dialogs go into `e2e/localization.spec.ts`; feature flows (with Arabic data) into `e2e/features.spec.ts`.

## Database
- PostgreSQL, ACID, designed for 20k+ SKUs
- Heavy indexing on SKU/Barcode/CustomerID-style lookup fields
- JSONB where it genuinely helps flexible metadata (e.g. `Promotions.RuleConditions`) — not a default choice
- See [[Multi-Tenancy]] for the tenant-isolation rules that override everything else here

## Error handling strategy
- Centralized exception middleware only — don't add per-controller try/catch for generic error translation
- Consistent error response shape: `ApiResponse<T>.Fail(code, devMessage)` → `errors: [{ code, devMessage, field?, params? }]` (see [[Localization]])
- Never leak stack traces in production
- Log all unhandled exceptions

## Documentation convention
**Every backend module should have a README covering: endpoints, database tables used, and business rules enforced.** This doesn't exist yet for any module as of the last check — if asked to document a module, this is the expected shape (not a full architecture doc, just endpoints/tables/rules).

## Related
[[Backend Architecture]] · [[Frontend Architecture]] · [[Localization]] · [[Database Schema]] · [[Implementation Status]]
