#!/usr/bin/env bash
# PostgreSQL 17 (server binaries + client tools) from the PostgreSQL project's own apt repository,
# for the desktop edition's tests: they run initdb/pg_ctl/pg_dump/pg_restore like the desktop app.
# The cluster the package starts is stopped: the tests make their own.
set -euo pipefail
sudo apt-get update -qq
sudo apt-get install -y -qq postgresql-common
sudo /usr/share/postgresql-common/pgdg/apt.postgresql.org.sh -y
sudo apt-get install -y -qq postgresql-17
sudo systemctl stop postgresql || true
/usr/lib/postgresql/17/bin/pg_dump --version
