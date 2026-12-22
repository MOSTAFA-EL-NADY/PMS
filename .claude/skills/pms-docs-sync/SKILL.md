---
name: pms-docs-sync
description: Bring the PMS_Memory vault, module READMEs and PMS-Project-Status.xlsx up to date after a change to what is implemented. Use before reporting a feature, fix, endpoint, entity, route, error code or translation change as done, or when asked to sync the docs or the status workbook.
argument-hint: "[base branch, default master]"
---

Base branch: `$ARGUMENTS` (use `master` if that is empty).

`CLAUDE.md` holds the rules ("Knowledge Base Sync", "Project Status Workbook", "Module
Documentation Convention"). This is the order to apply them in. Where the two differ, `CLAUDE.md`
wins.

## 1. See what changed

- Committed: `git diff <base>...HEAD --stat`
- Not committed: `git status --short` and `git diff HEAD --stat`

Read the changed code where the file names don't say what it does. Document only what the code
shows: a finished backend does not finish the frontend.

If nothing changed what is implemented (formatting, a test-only change, tooling), say so and stop.

## 2. Vault notes (`PMS_Memory/`)

- Pick the notes with the table in "Knowledge Base Sync". Feature notes are in `03 Features/`.
- Always check `06 Status/Implementation Status.md`. It is the narrative authority.
- Keep edits small and factual: flip a status, add an endpoint or table, correct a gap. Don't
  restructure a note that isn't stale.

## 3. Module README

If a module's endpoints, permissions, tables, business rules, error codes or calculations changed,
update `src/Backend/PMS.Application/Features/<Module>/README.md`.

## 4. Status workbook

Edit `scripts/build-project-status.py`, never the `.xlsx`. The file is long: search it for the
module or feature name instead of reading all of it.

- `ROWS`: `(Module, Feature, Backend, Frontend, Localized, Priority, Blocked By, Notes)`.
  `Backend` and `Frontend` are `D`, `P`, `M`, `N` or `NA` (Done, Partial, Mock UI, Not started, N/A).
- Change only the layer that changed. A feature that works but isn't localized is `P`, not `D`.
- A new feature gets its own row. A new risk or caveat goes in `RISKS`.

Then regenerate from the repository root:

```bash
python scripts/build-project-status.py
```

Check that it printed `saved:`, that the feature row count moved only as expected, and that the row
you edited reads as intended. It needs `openpyxl`.

## 5. Report

List each file updated and what changed in it, and anything you deliberately left alone (for example
a PR that isn't merged yet). Don't commit unless the user asks.
