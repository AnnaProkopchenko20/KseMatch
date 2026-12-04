START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204200409_AddInterestEmails') THEN
    ALTER TABLE ksematch."Users" ADD "InterestNotificationEmail" character varying(254);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204200409_AddInterestEmails') THEN
    CREATE TABLE ksematch."EventInterestEmails" (
        "RecipientId" uuid NOT NULL,
        "EventId" uuid NOT NULL,
        "CreatedAt" timestamp with time zone NOT NULL,
        "AttemptedAt" timestamp with time zone,
        CONSTRAINT "PK_EventInterestEmails" PRIMARY KEY ("RecipientId", "EventId"),
        CONSTRAINT "FK_EventInterestEmails_Events_EventId" FOREIGN KEY ("EventId") REFERENCES ksematch."Events" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_EventInterestEmails_Users_RecipientId" FOREIGN KEY ("RecipientId") REFERENCES ksematch."Users" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204200409_AddInterestEmails') THEN
    CREATE INDEX "IX_EventInterestEmails_CreatedAt" ON ksematch."EventInterestEmails" ("CreatedAt") WHERE "AttemptedAt" IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204200409_AddInterestEmails') THEN
    CREATE INDEX "IX_EventInterestEmails_EventId" ON ksematch."EventInterestEmails" ("EventId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204200409_AddInterestEmails') THEN
    DO $grant$
    BEGIN
        IF EXISTS (SELECT FROM pg_roles WHERE rolname = 'ksematch_app') THEN
            GRANT SELECT, INSERT, UPDATE ("AttemptedAt") ON ksematch."EventInterestEmails" TO ksematch_app;
        END IF;
    END $grant$;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204200409_AddInterestEmails') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261204200409_AddInterestEmails', '10.0.9');
    END IF;
END $EF$;
COMMIT;
