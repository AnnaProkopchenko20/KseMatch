START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204162104_AddSlackAccounts') THEN
    ALTER TABLE ksematch."Users" ADD "SlackTeamId" character varying(32);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204162104_AddSlackAccounts') THEN
    ALTER TABLE ksematch."Users" ADD "VerifiedSlackMemberId" character varying(32);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204162104_AddSlackAccounts') THEN
    CREATE UNIQUE INDEX "IX_Users_SlackTeamId_VerifiedSlackMemberId" ON ksematch."Users" ("SlackTeamId", "VerifiedSlackMemberId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261204162104_AddSlackAccounts') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261204162104_AddSlackAccounts', '10.0.9');
    END IF;
END $EF$;
COMMIT;
