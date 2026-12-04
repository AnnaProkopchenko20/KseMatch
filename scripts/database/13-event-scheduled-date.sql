-- Run as database owner before deploying date-only event display.
-- Run after importing curated rows on a fresh database. Safe to rerun.
BEGIN;

ALTER TABLE ksematch."Events" ADD COLUMN IF NOT EXISTS "ScheduledDate" date;

UPDATE ksematch."Events" AS e
SET "ScheduledDate" = d.day
FROM (VALUES
    ('6598ef4b-4af8-55c2-80c4-550c37dcc800'::uuid, DATE '2026-12-06'),
    ('6444f1ea-1d17-5203-91e3-19e85c060739'::uuid, DATE '2026-12-18')
) AS d(id, day)
WHERE e."Id" = d.id AND e."CreatorId" IS NULL
  AND e."ScheduledDate" IS NULL AND e."StartsAt" IS NULL AND e."EndsAt" IS NULL;

INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
VALUES ('20261204153027_AddEventScheduledDate', '10.0.9')
ON CONFLICT ("MigrationId") DO NOTHING;

SELECT "Title", "ScheduledDate", "StartsAt"
FROM ksematch."Events"
WHERE "Id" IN ('6598ef4b-4af8-55c2-80c4-550c37dcc800', '6444f1ea-1d17-5203-91e3-19e85c060739')
ORDER BY "ScheduledDate";

COMMIT;
