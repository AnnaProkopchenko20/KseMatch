START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203144209_AddPostEventFeedback') THEN
    ALTER TABLE ksematch."CheckIns" DROP CONSTRAINT "FK_CheckIns_Interests_UserId_EventId";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203144209_AddPostEventFeedback') THEN
    DROP INDEX ksematch."IX_UsageEvents_UserId";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203144209_AddPostEventFeedback') THEN
    ALTER TABLE ksematch."Events" ADD "OutcomeConfirmedEndedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203144209_AddPostEventFeedback') THEN
    ALTER TABLE ksematch."CheckIns" ADD "AttendanceOutcome" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203144209_AddPostEventFeedback') THEN
    ALTER TABLE ksematch."CheckIns" ADD "ExperienceRating" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203144209_AddPostEventFeedback') THEN
    ALTER TABLE ksematch."CheckIns" ADD "FeedbackRevision" integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203144209_AddPostEventFeedback') THEN
    ALTER TABLE ksematch."CheckIns" ADD "FeedbackSubmittedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203144209_AddPostEventFeedback') THEN
    ALTER TABLE ksematch."CheckIns" ADD "FeedbackUpdatedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203144209_AddPostEventFeedback') THEN
    ALTER TABLE ksematch."CheckIns" ADD "HelpfulnessRating" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203144209_AddPostEventFeedback') THEN
    ALTER TABLE ksematch."CheckIns" ADD "ImprovementComment" character varying(1000);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203144209_AddPostEventFeedback') THEN
    ALTER TABLE ksematch."CheckIns" ADD "LastFeedbackRequestId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203144209_AddPostEventFeedback') THEN
    CREATE TABLE ksematch."FeedbackPromptStates" (
        "UserId" uuid NOT NULL,
        "EventId" uuid NOT NULL,
        "SnoozedUntil" timestamp with time zone,
        "DismissedAt" timestamp with time zone,
        CONSTRAINT "PK_FeedbackPromptStates" PRIMARY KEY ("UserId", "EventId"),
        CONSTRAINT "FK_FeedbackPromptStates_Events_EventId" FOREIGN KEY ("EventId") REFERENCES ksematch."Events" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_FeedbackPromptStates_Users_UserId" FOREIGN KEY ("UserId") REFERENCES ksematch."Users" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203144209_AddPostEventFeedback') THEN
    CREATE INDEX "IX_UsageEvents_UserId_EventId_Action" ON ksematch."UsageEvents" ("UserId", "EventId", "Action");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203144209_AddPostEventFeedback') THEN
    CREATE INDEX "IX_CheckIns_EventId" ON ksematch."CheckIns" ("EventId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203144209_AddPostEventFeedback') THEN
    ALTER TABLE ksematch."CheckIns" ADD CONSTRAINT feedback_attendance_outcome CHECK ("AttendanceOutcome" BETWEEN 1 AND 4);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203144209_AddPostEventFeedback') THEN
    ALTER TABLE ksematch."CheckIns" ADD CONSTRAINT feedback_experience_rating CHECK ("ExperienceRating" BETWEEN 1 AND 5);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203144209_AddPostEventFeedback') THEN
    ALTER TABLE ksematch."CheckIns" ADD CONSTRAINT feedback_helpfulness_rating CHECK ("HelpfulnessRating" BETWEEN 1 AND 5);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203144209_AddPostEventFeedback') THEN
    ALTER TABLE ksematch."CheckIns" ADD CONSTRAINT feedback_revision CHECK ("FeedbackRevision" >= 0);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203144209_AddPostEventFeedback') THEN
    CREATE INDEX "IX_FeedbackPromptStates_EventId" ON ksematch."FeedbackPromptStates" ("EventId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203144209_AddPostEventFeedback') THEN
    ALTER TABLE ksematch."CheckIns" ADD CONSTRAINT "FK_CheckIns_Events_EventId" FOREIGN KEY ("EventId") REFERENCES ksematch."Events" ("Id") ON DELETE CASCADE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203144209_AddPostEventFeedback') THEN
    ALTER TABLE ksematch."CheckIns" ADD CONSTRAINT "FK_CheckIns_Users_UserId" FOREIGN KEY ("UserId") REFERENCES ksematch."Users" ("Id") ON DELETE CASCADE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203144209_AddPostEventFeedback') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261203144209_AddPostEventFeedback', '10.0.9');
    END IF;
END $EF$;
COMMIT;
-- Run as migration owner before deploying this release; requires migration 07.
GRANT SELECT, INSERT, UPDATE, DELETE ON ksematch."FeedbackPromptStates" TO ksematch_app;
