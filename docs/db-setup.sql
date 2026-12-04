-- ITABIS: fresh database setup (run once, on an empty server).
-- Run this yourself in pgAdmin (Query Tool). The AI agent never runs it.
--
-- Run as a PostgreSQL superuser (usually "postgres").
-- The app connects as itabis_app only: no superuser, no create-database, no create-role.
--
-- Before running: replace <CHOOSE_A_STRONG_PASSWORD> in step 1.
-- Never commit the real password. It belongs only in dotnet user-secrets (see README).
--
-- Steps 1 to 3 run while connected to the default "postgres" database.
-- Step 4 runs once in "itabis" and once in "itabis_test".

-- 1. Application login.
CREATE ROLE itabis_app
    LOGIN
    PASSWORD '<CHOOSE_A_STRONG_PASSWORD>'
    NOSUPERUSER NOCREATEDB NOCREATEROLE NOINHERIT;

-- 2. The two databases, owned by itabis_app.
--    IMPORTANT: CREATE DATABASE cannot run inside a transaction block, so run these
--    two statements ONE AT A TIME (select one statement, run it, then the next).
CREATE DATABASE itabis
    OWNER itabis_app
    ENCODING 'UTF8'
    TEMPLATE template0;

CREATE DATABASE itabis_test
    OWNER itabis_app
    ENCODING 'UTF8'
    TEMPLATE template0;

-- 3. Only the owner (and superusers) may connect. Other logins get no access at all.
REVOKE ALL ON DATABASE itabis FROM PUBLIC;
REVOKE ALL ON DATABASE itabis_test FROM PUBLIC;

-- 4. Connect to "itabis" and run the next line. Then connect to "itabis_test"
--    and run it again. EF Core migrations run as itabis_app and create tables
--    in the public schema, so it must own that schema.
ALTER SCHEMA public OWNER TO itabis_app;

-- Optional check, connected as itabis_app to each database:
--   SELECT current_user, current_database();
-- Expected: itabis_app | itabis   (and itabis_app | itabis_test)
