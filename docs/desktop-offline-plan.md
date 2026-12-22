# PMS desktop (offline) — plan

**Status: superseded.** The plan that was built is `docs/desktop-implementation-plan.md` (same code with a build flag, approved 2026-12-22, built in PR #75). This file stays as the reference for the comparisons (Electron vs Tauri, PostgreSQL vs SQLite, mobile later); its phase table and open questions are out of date, and there are now 33 migrations, not 20. Short version in the vault: `PMS_Memory/03 Features/Desktop Offline.md`.

## Goal

One shop, one computer, **no internet and no local network**. The whole of PMS (POS, catalog, inventory, purchasing, reports…) runs on that machine and keeps its data there.

Not in scope: several tills sharing one database, syncing with the cloud, and mobile (later, see the end).

## Principle: one code base, two modes

The web app (multi-tenant SaaS) stays the base. Desktop is a **mode of the same code**, not a fork:

| | Web (today) | Desktop |
|---|---|---|
| API | `PMS.Api` behind a web server | the same `PMS.Api`, `Hosting:Mode=Desktop` |
| Frontend | `ng build` | `ng build --configuration desktop` |
| Database | PostgreSQL server | portable PostgreSQL shipped with the app |
| Shell | browser | Electron |
| Tenancy | many tenants | one tenant, kept as is (TenantID stays everywhere) |

Desktop-only behaviour sits behind the mode switch: no feature is written twice.

## Key decisions

- **Electron + portable PostgreSQL**, not SQLite. The code depends on PostgreSQL in ways SQLite can't match:
  - `xmin` as the concurrency token;
  - `UPDATE … RETURNING` (atomic counters such as internal barcodes and receipt numbers);
  - `timezone()` in reports;
  - `pg_trgm` search;
  - 20 Npgsql migrations.

  Porting them would mean a second data layer to maintain.
- **The API serves the Angular app** on `127.0.0.1` only (static files from the API in Desktop mode). There is no separate web server, and nothing listens on the network.
- **Database migrations run at start-up**, with **no demo data**.
- **Secrets** (DB password, JWT key) are generated on first run, protected with **Windows DPAPI**, and stored in `%ProgramData%\PMS`. Nothing secret is in the installer.
- **Local fonts** are bundled instead of Google Fonts, so the app looks right with no internet.
- **Offline detection** checks whether the **API is reachable**, not `navigator.onLine`. On the desktop the API is local, so "offline" only means the local API is down.
- **Longer token lifetime** in Desktop mode. There is no refresh token, and a till shouldn't be signed out mid-shift.

## Phases

1. **Desktop mode in the API**:
   - `Hosting:Mode=Desktop`;
   - bind to 127.0.0.1;
   - serve the Angular build;
   - migrate at start-up with no seed data;
   - the longer token;
   - DPAPI secrets in `%ProgramData%\PMS`.
2. **Prepare the frontend**:
   - a `desktop` build configuration (API base URL, same origin);
   - local fonts;
   - offline detection from API reachability;
   - hide what makes no sense offline.
3. **First-run setup from `/register`**: the first start creates the shop (tenant, admin, first store) through the existing registration. After that, registration is closed.
4. **Portable PostgreSQL**:
   - ship the binaries;
   - `initdb` into `%ProgramData%\PMS\data` on first run;
   - start and stop it with the app, on a local port only.
5. **Electron shell and direct printing**:
   - the window, the start order (Postgres → API → UI) and the shutdown order;
   - printing receipts and labels straight to the chosen printer, with no print dialog.
6. **Backup and restore**: `pg_dump` / `pg_restore` from inside the app (scheduled plus on demand, to a folder or USB stick), and a restore that checks the file first.
7. **Installer (NSIS)**: install, uninstall that keeps the data, upgrades that keep the data and migrate it.
8. **Tests**:
   - the e2e suite against the Desktop mode;
   - first-run and upgrade paths;
   - backup/restore round trip;
   - running with no network adapter.
9. **Updates from a USB stick**: a signed update package applied from a file (no internet), with a backup taken first.

## Later: mobile

Mobile is a separate track. The decision on SQLite and on .NET MAUI or Capacitor will be made then.

## Risks / open questions

- Installer size (PostgreSQL + .NET runtime + Electron).
- Antivirus software flagging a local PostgreSQL service.
- The receipt printer's driver and the paper width for direct printing.
- What happens if the disk fills or the machine loses power mid-write (backups, PostgreSQL recovery).
- How updates are signed and checked when there is no internet.
