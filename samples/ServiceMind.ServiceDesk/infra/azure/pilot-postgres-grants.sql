-- Run as the database owner through a private network connection.
-- First create the separate LOGIN roles and set their passwords using psql \password.
\set ON_ERROR_STOP on
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
GRANT CONNECT, CREATE ON DATABASE servicemind TO servicemind_migrate;
GRANT CONNECT ON DATABASE servicemind TO servicemind_web;
GRANT USAGE, CREATE ON SCHEMA public TO servicemind_migrate;
GRANT USAGE ON SCHEMA public TO servicemind_web;
ALTER DEFAULT PRIVILEGES FOR ROLE servicemind_migrate IN SCHEMA public
    GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO servicemind_web;
ALTER DEFAULT PRIVILEGES FOR ROLE servicemind_migrate IN SCHEMA public
    GRANT USAGE, SELECT ON SEQUENCES TO servicemind_web;
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO servicemind_web;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO servicemind_web;
