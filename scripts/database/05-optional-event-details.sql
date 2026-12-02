START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202223850_AllowIncompleteEventDetails') THEN
    ALTER TABLE ksematch."Events" DROP CONSTRAINT published_event_has_times;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261202223850_AllowIncompleteEventDetails') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261202223850_AllowIncompleteEventDetails', '10.0.9');
    END IF;
END $EF$;
COMMIT;

