#!/bin/sh
set -eu
psql --username "$POSTGRES_USER" --dbname "$POSTGRES_DB" --set ON_ERROR_STOP=1 <<'SQL'
\set runtime_password `cat /run/pilot-db/runtime-password`
\set migrator_password `cat /run/pilot-db/migrator-password`
CREATE ROLE minicrm_migrator LOGIN PASSWORD :'migrator_password';
CREATE ROLE minicrm_runtime LOGIN PASSWORD :'runtime_password';
REVOKE CONNECT ON DATABASE minicrm FROM PUBLIC;
GRANT CONNECT ON DATABASE minicrm TO minicrm_migrator, minicrm_runtime;
ALTER SCHEMA public OWNER TO minicrm_migrator;
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
GRANT USAGE ON SCHEMA public TO minicrm_runtime;
ALTER DEFAULT PRIVILEGES FOR ROLE minicrm_migrator IN SCHEMA public
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO minicrm_runtime;
ALTER DEFAULT PRIVILEGES FOR ROLE minicrm_migrator IN SCHEMA public
    GRANT USAGE, SELECT ON SEQUENCES TO minicrm_runtime;
SQL
