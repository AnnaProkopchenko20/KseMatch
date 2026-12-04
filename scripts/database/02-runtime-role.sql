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
-- Curated rows (CreatorId IS NULL) stay owner-managed. Actor ownership is
-- additionally enforced in application SQL; RLS is not an actor identity system.
BEGIN;
ALTER TABLE ksematch."Events" ENABLE ROW LEVEL SECURITY;
DROP POLICY IF EXISTS event_read ON ksematch."Events";
CREATE POLICY event_read ON ksematch."Events" FOR SELECT TO ksematch_app USING (true);
DROP POLICY IF EXISTS event_create ON ksematch."Events";
CREATE POLICY event_create ON ksematch."Events" FOR INSERT TO ksematch_app WITH CHECK ("CreatorId" IS NOT NULL);
DROP POLICY IF EXISTS event_edit ON ksematch."Events";
CREATE POLICY event_edit ON ksematch."Events" FOR UPDATE TO ksematch_app USING ("CreatorId" IS NOT NULL) WITH CHECK ("CreatorId" IS NOT NULL);
REVOKE INSERT, UPDATE, DELETE ON ksematch."Events" FROM ksematch_app;
GRANT INSERT ("Id", "CreatorId", "Title", "Description", "Location", "SourceUrl", "ImagePath", "StartsAt", "EndsAt", "IsPublished", "IsCancelled", "CreatedAt", "UpdatedAt", "Revision") ON ksematch."Events" TO ksematch_app;
GRANT UPDATE ("Title", "Description", "Location", "SourceUrl", "ImagePath", "StartsAt", "EndsAt", "IsCancelled", "OutcomeConfirmedEndedAt", "UpdatedAt", "Revision") ON ksematch."Events" TO ksematch_app;
DO $grant$
BEGIN
    IF EXISTS (SELECT FROM information_schema.columns WHERE table_schema = 'ksematch' AND table_name = 'Events' AND column_name = 'Category') THEN
        GRANT INSERT ("Category"), UPDATE ("Category") ON ksematch."Events" TO ksematch_app;
    END IF;
END $grant$;
GRANT SELECT, INSERT, UPDATE, DELETE ON ksematch."EventPosters" TO ksematch_app;
COMMIT;
GRANT SELECT, INSERT, UPDATE, DELETE ON ksematch."Users", ksematch."Interests", ksematch."CheckIns", ksematch."UsageEvents" TO ksematch_app;
GRANT SELECT, INSERT ON ksematch."DataProtectionKeys" TO ksematch_app;
GRANT SELECT, INSERT ON ksematch."AnalyticsDeletionRequests" TO ksematch_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON ksematch."FeedbackPromptStates" TO ksematch_app;
DO $grant$
BEGIN
    IF to_regclass('ksematch."EventInterestEmails"') IS NOT NULL THEN
        GRANT SELECT, INSERT, UPDATE ("AttemptedAt") ON ksematch."EventInterestEmails" TO ksematch_app;
    END IF;
END $grant$;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA ksematch TO ksematch_app;
-- No schema CREATE, curated-event editing, event DELETE, migration-history editing, or key deletion grants.
