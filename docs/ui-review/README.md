# UI/UX review — December 2026

Full review of every screen in English and Arabic (RTL) at desktop (1440×900), tablet (820×1180) and phone widths, against WCAG 2.1 AA and the existing dark design system.

- `before/` and `after/` hold the same key screens, captured by `.github/workflows/ui-screens.yml`
  (`desktop-ar-*` and `tablet-en-*`). The workflow replays `e2e/localization.spec.ts` with
  `UI_SHOTS` set; `before-ref.txt` is the commit captured as "before".
- What changed and why is in `PMS_Memory/06 Status/Implementation Status.md` (UI/UX review pass) and in the pull request.

Re-run: push to a `claude/ui-*` branch (or run the workflow by hand). Every screenshot also goes to the run's `ui-screens` artifact.
