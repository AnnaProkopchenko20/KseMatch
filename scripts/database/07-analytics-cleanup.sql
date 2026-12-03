START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203140529_AddAnalyticsDeletionRequests') THEN
    CREATE TABLE ksematch."AnalyticsDeletionRequests" (
        "UserId" uuid NOT NULL,
        "RequestedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_AnalyticsDeletionRequests" PRIMARY KEY ("UserId")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203140529_AddAnalyticsDeletionRequests') THEN
    CREATE INDEX "IX_AnalyticsDeletionRequests_RequestedAt" ON ksematch."AnalyticsDeletionRequests" ("RequestedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203140529_AddAnalyticsDeletionRequests') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261203140529_AddAnalyticsDeletionRequests', '10.0.9');
    END IF;
END $EF$;
COMMIT;

-- Run this upgrade as the migration owner before deploying the analytics code,
-- even when Analytics__Enabled stays false. Requires the optional-details migration.
-- Runtime can enqueue/read requests; only maintainers remove verified requests.
GRANT SELECT, INSERT ON ksematch."AnalyticsDeletionRequests" TO ksematch_app;
