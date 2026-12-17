#!/bin/sh
set -eu
export PGPASSWORD="$(cat /run/pilot-db/migrator-password)"
psql --no-psqlrc --set ON_ERROR_STOP=1 --single-transaction --file /schema.sql \
    --command 'REVOKE INSERT, UPDATE, DELETE ON TABLE "__EFMigrationsHistory" FROM minicrm_runtime;'
