# PMS Frontend

Angular 20 (standalone components) UI for the Product Management System. **Bilingual: English and Arabic (RTL).** Project-wide rules live in the repo-root `CLAUDE.md`; the localization reference is `PMS_Memory/01 Architecture/Localization.md`.

## Development server

```bash
npm install
npm start            # ng serve → http://localhost:4200
```

The app talks to the API at `https://localhost:5002/api` (see `src/environments/environment.development.ts`). Start it from the repo root with `dotnet run --project src/Backend/PMS.Api --launch-profile https` (PostgreSQL must be running; migrations apply on startup in Development).

## Build

```bash
npm run build        # production build → dist/
```

## Localization (English / Arabic)

- Translations: `public/i18n/en.json` and `public/i18n/ar.json` — **every** UI string must exist in both.
- In templates: `<ng-container *transloco="let t">` + `t('feature.key')` (never name a loop variable `t`). In code: `TranslocoService.translate()`.
- API errors arrive as codes: show them with `ErrorMessageService.message(e)`; add new codes under `errors.*`.
- Format with the locale pipes from `shared/pipes/locale-format.pipes.ts` (`appDate`, `appNumber`, `money`, `appPercent`).
- RTL: CSS logical properties only (`margin-inline-start`, `inset-inline-end`…); add `class="flip-rtl"` to directional icons.
- User data is never translated and may be in any language.

```bash
npm run i18n:check   # fails if en/ar keys differ or a backend ErrorCodes value has no translation
```

## Tests

```bash
npm test             # unit tests (Karma) — none written yet
npm run e2e          # Playwright end-to-end suite (e2e/)
npm run e2e -- --ui  # interactive mode
```

`npm run e2e` starts the API and the dev server if they aren't already running (needs PostgreSQL). It runs:
- `e2e/localization.spec.ts` — renders every route and dialog in English and Arabic and fails on untranslated text or raw keys (plus a self-test of the scanner).
- `e2e/features.spec.ts` — walks every implemented feature as an Arabic-speaking admin with Arabic data (register, categories, products & variants, stores, inventory, translated errors, per-user language).

Each run registers throwaway `e2e-*@example.test` tenants in the dev database. The HTML report is written to `e2e-report/`.

**Cold start after a dependency change:** the first page load after `npm install` adds a package makes the dev server re-optimize dependencies and reload, which can push the first test past its timeout. Re-run, or open http://localhost:4200 once before running the suite.

**When you add a screen or dialog**, add it to `localization.spec.ts`; when you add a feature, add its happy path and one error path to `features.spec.ts`.
