START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203183147_AddCommunityPosting') THEN
    ALTER TABLE ksematch."Users" ADD "TourVersion" integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203183147_AddCommunityPosting') THEN
    ALTER TABLE ksematch."Events" ADD "CreatedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203183147_AddCommunityPosting') THEN
    ALTER TABLE ksematch."Events" ADD "CreatorId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203183147_AddCommunityPosting') THEN
    ALTER TABLE ksematch."Events" ADD "Revision" integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203183147_AddCommunityPosting') THEN
    ALTER TABLE ksematch."Events" ADD "UpdatedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203183147_AddCommunityPosting') THEN
    CREATE TABLE ksematch."EventPosters" (
        "EventId" uuid NOT NULL,
        "Content" bytea NOT NULL,
        "ContentType" character varying(30) NOT NULL,
        "Width" integer NOT NULL,
        "Height" integer NOT NULL,
        CONSTRAINT "PK_EventPosters" PRIMARY KEY ("EventId"),
        CONSTRAINT poster_storage_limit CHECK (octet_length("Content") <= 2097152 AND "ContentType" = 'image/webp'),
        CONSTRAINT "FK_EventPosters_Events_EventId" FOREIGN KEY ("EventId") REFERENCES ksematch."Events" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203183147_AddCommunityPosting') THEN
    CREATE INDEX "IX_Events_CreatorId" ON ksematch."Events" ("CreatorId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203183147_AddCommunityPosting') THEN
    ALTER TABLE ksematch."Events" ADD CONSTRAINT "FK_Events_Users_CreatorId" FOREIGN KEY ("CreatorId") REFERENCES ksematch."Users" ("Id") ON DELETE CASCADE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203183147_AddCommunityPosting') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261203183147_AddCommunityPosting', '10.0.9');
    END IF;
END $EF$;
COMMIT;

-- Apply as migration owner after migration 08, before deploying community posting.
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
GRANT SELECT, INSERT, UPDATE, DELETE ON ksematch."EventPosters" TO ksematch_app;
COMMIT;

