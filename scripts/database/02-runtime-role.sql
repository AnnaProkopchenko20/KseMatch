-- Run as the migration owner AFTER 01-schema.sql, in the intended dev/prod project.
-- New roles receive an unreported random bootstrap password so Neon can reset it.
-- Existing roles/passwords are unchanged. Afterwards reset the password in Neon Roles
-- and save that generated value. Do not use the dashboard's Add role button.
DO $$
BEGIN
    IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'ksematch_app') THEN
        EXECUTE format(
            'CREATE ROLE ksematch_app LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOREPLICATION NOBYPASSRLS PASSWORD %L',
            replace(gen_random_uuid()::text || gen_random_uuid()::text, '-', ''));
    ELSIF EXISTS (SELECT FROM pg_roles WHERE rolname = 'neon_superuser' AND pg_has_role('ksematch_app', oid, 'MEMBER')) OR EXISTS
        (SELECT FROM pg_roles WHERE rolname = 'ksematch_app' AND (rolcreatedb OR rolcreaterole OR rolbypassrls)) THEN
        RAISE EXCEPTION 'Existing ksematch_app role is privileged; use a new restricted role rather than proceeding.';
    END IF;
    EXECUTE format('GRANT CONNECT ON DATABASE %I TO ksematch_app', current_database());
END $$;
REVOKE CREATE ON SCHEMA public FROM PUBLIC;
GRANT USAGE ON SCHEMA ksematch TO ksematch_app;
GRANT SELECT ON ksematch."Events" TO ksematch_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON ksematch."Users", ksematch."Interests", ksematch."CheckIns", ksematch."UsageEvents" TO ksematch_app;
GRANT SELECT, INSERT ON ksematch."DataProtectionKeys" TO ksematch_app;
GRANT SELECT, INSERT ON ksematch."AnalyticsDeletionRequests" TO ksematch_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON ksematch."FeedbackPromptStates" TO ksematch_app;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA ksematch TO ksematch_app;
-- No schema CREATE, event editing, migration-history editing, or key deletion grants.
