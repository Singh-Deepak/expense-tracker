-- Creates the restricted database user the deployed API runs as.
-- Run ONCE against the production database, connected as the owner (the Neon default role), for example:
--   psql "<owner connection string>" -v app_password="<a new strong password>" -f tools/db/create-app-role.sql
-- The owner is only used for migrations (GitHub workflow). If the API is ever compromised, this role
-- cannot drop tables, change the schema or create users: it can only read and write rows.

CREATE ROLE expense_app_prod LOGIN PASSWORD :'app_password' NOSUPERUSER NOCREATEDB NOCREATEROLE;

GRANT CONNECT ON DATABASE :"DBNAME" TO expense_app_prod;
GRANT USAGE ON SCHEMA public TO expense_app_prod;

-- Tables that already exist, and tables future migrations will create (as the current user).
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO expense_app_prod;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO expense_app_prod;
ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO expense_app_prod;
ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT USAGE, SELECT ON SEQUENCES TO expense_app_prod;
