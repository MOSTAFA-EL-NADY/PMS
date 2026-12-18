---
tags: [feature, desktop, offline, planned]
status: not-started
---

# Desktop Offline

**Not started.** Starts after the barcode follow-ups, and only on the owner's word. Full plan: `docs/desktop-offline-plan.md`.

- **Target:** one shop and one computer, with no internet and no network.
- **Approach:** the web app stays the base, and desktop is a mode of the same code (`Hosting:Mode=Desktop` plus a `desktop` Angular build). No fork.
- **Stack:** Electron plus portable PostgreSQL. Not SQLite, because the code relies on `xmin`, `UPDATE … RETURNING`, `timezone()`, `pg_trgm` and 20 Npgsql migrations.
- **API:** serves Angular on `127.0.0.1` and migrates at start-up with no demo data.
- **Secrets:** protected with DPAPI in `%ProgramData%\PMS`.
- **Other:** local fonts instead of Google Fonts; offline detection by whether the API is reachable; a longer token.
- **Phases:**
  1. Desktop mode in the API
  2. Prepare the frontend
  3. Setup from `/register`
  4. Portable Postgres
  5. Electron and direct printing
  6. Backup/restore
  7. NSIS installer
  8. Tests
  9. Updates from a USB stick
- **Mobile:** later (SQLite, MAUI or Capacitor).

Related: [[Offline Sync]] (today's browser offline POS, which keeps a till selling while the server is unreachable — a different problem), [[Implementation Status]].
