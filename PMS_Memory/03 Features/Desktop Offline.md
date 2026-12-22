---
tags: [feature, desktop, offline]
status: built
---

# Desktop Offline

**Built (PR #75, merged 2026-12-22).** One shop on one Windows PC, with no internet and no network. Plan: `docs/desktop-implementation-plan.md` (approved 2026-12-22, with all 10 decisions as recommended). Module README: `src/Backend/PMS.Application/Features/DesktopSystem/README.md`. Rules in `CLAUDE.md` → *Desktop offline edition*.

- **Approach:** the same code with a flag. The backend uses `Hosting:Mode=Desktop` (`appsettings.Desktop.json`) and the frontend the `desktop` build configuration. There is no fork and no `#if`. Only `IEditionInfo` and `IS_DESKTOP` say which edition is running, and `EditionIsolationTests` keeps it that way.
- **Stack:** Electron 45 (`src/Desktop`) and portable PostgreSQL 17, which the API starts and stops. The API listens on `127.0.0.1:5180` and serves the Angular build with a strict CSP.
- **Data folder:** `%ProgramData%\PMS` holds `pgdata`, `media`, `logs`, `backups`, `config` (secrets with DPAPI) and `temp`.
- **First run:** `/setup` sets up the one shop (registration is refused after that) or restores a backup. `/setup/recovery-key` shows the recovery key to print.
- **Recovery key:** it replaces email password resets (`/recover-password`) and also opens backups.
- **Backups:** `.pmsbak` files, encrypted with AES-256-GCM using a key derived from the recovery key. One is made each business day, plus manual ones and one before a restore or an update. The last 14 are kept, with an optional copy folder (such as a USB stick). A restore goes into a side database, then swaps in, and works on a new PC.
- **License:** a 14-day trial, then a permanent license tied to the PC: an activation code built from 3 hardware parts (2 must match), signed with ECDSA by `tools/PMS.LicenseTool`, which refuses any private key other than PMS's own (`PmsLicenseKey`). A failed activation tells a file that isn't a license (`LICENSE.INVALID`) from one made with another key or changed (`LICENSE.WRONG_KEY`), and a copy's BOM, line breaks or UTF-16 don't matter (fixed 2026-12-22 after the first real activation failed). After the trial, sales and every other change stop (`LICENSE.REQUIRED`), while reports, lists, backups and the license screen still work. The private key stays offline with the owner and is never in the repo.
- **Printing:** Settings → Printers sets a receipt printer and a label printer, which print silently through the Electron bridge. Without one chosen, the browser's print dialog opens.
- **Support:** Settings → Support exports the logs as a zip. Nothing is sent to a server.
- **Updates:** a new installer goes over the old one. Data is backed up before migrating, rolled back if a migration fails, and data from a newer version is refused.
- **Installer:** NSIS, per machine, built by `scripts/desktop/build-desktop.ps1`. On uninstall it asks before deleting the data. It has no code signing yet, so Windows SmartScreen shows a warning.
- **Tests:**
  - integration (`DesktopEditionTests`, `DesktopLocalPostgresTests`), unit (`LicensingTests`) and architecture (`EditionIsolationTests`);
  - Playwright `e2e/desktop/desktop.spec.ts` (en + ar), which runs in CI only;
  - an Electron smoke test on the packaged app, in the Windows CI job.
- **Left:**
  - test on a clean Windows PC and a real thermal printer;
  - add the two new CI checks to the ruleset;
  - code signing, later.
- **Mobile:** later (SQLite, MAUI or Capacitor).

Related: [[Offline Sync]] (today's browser offline POS, which keeps a till selling while the server is unreachable; a different problem), [[Implementation Status]].
