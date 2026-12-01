-- Least-privilege database role for the running API (optional hardening, see docs/security.md).
--
-- Today the API connects as the database owner, because it applies EF Core migrations on start-up. With this role,
-- the API can read and write rows but cannot change or drop tables; only the owner (used for migrations) can.
-- A stolen API connection string then cannot destroy the schema or create objects.
--
-- Run once as the owner (Neon: SQL Editor, or `psql "$DATABASE_URL_UNPOOLED" -f api/db/least-privilege.sql`),
-- after replacing the password placeholder. Then:
--   1. Render: set DATABASE_URL_UNPOOLED to a URL with user businesstwin_app, and Database__MigrateOnStartup=false.
--   2. Apply migrations with the owner URL when the schema changes, e.g. from your machine:
--        dotnet ef database update -p api/BusinessTwin.Api --connection "<owner connection string>"

CREATE ROLE businesstwin_app LOGIN PASSWORD 'REPLACE_WITH_A_LONG_RANDOM_PASSWORD';

GRANT CONNECT ON DATABASE neondb TO businesstwin_app;
GRANT USAGE ON SCHEMA public TO businesstwin_app;

-- Data only: no CREATE, ALTER, DROP, TRUNCATE or REFERENCES.
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO businesstwin_app;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO businesstwin_app;

-- Tables and sequences that future migrations create (as the owner) get the same rights automatically.
ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO businesstwin_app;
ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT USAGE, SELECT ON SEQUENCES TO businesstwin_app;

-- The migrations history table is read at start-up even when migrations do not run; it must not be writable.
REVOKE INSERT, UPDATE, DELETE ON "__EFMigrationsHistory" FROM businesstwin_app;

-- Safety limits for this role: a runaway query or an idle open transaction cannot hold the database.
ALTER ROLE businesstwin_app SET statement_timeout = '15s';
ALTER ROLE businesstwin_app SET idle_in_transaction_session_timeout = '30s';
