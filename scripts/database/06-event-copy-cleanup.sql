-- DATA ONLY. Removes only the requested editorial sentence from the seminar.
-- Existing manual proofreading, event dates and other events are preserved.
BEGIN;
UPDATE ksematch."Events"
SET "Description" = btrim(replace("Description",
    'The supplied announcement gives 2 December 2026, 16:30-17:30.', ''))
WHERE "Id" = '1229e702-077f-5418-b6f8-d02e0bc83b33'
  AND position('The supplied announcement gives 2 December 2026, 16:30-17:30.' IN "Description") > 0;
COMMIT;

SELECT "Id", "Title", "Description"
FROM ksematch."Events"
WHERE "Id" = '1229e702-077f-5418-b6f8-d02e0bc83b33';
