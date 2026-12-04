-- DATA ONLY. Run as the database owner in the intended Neon database.
-- December is interpreted as 2026 from this prototype's dated seminar,
-- winter-2026/27 announcements and the concert's Saturday 5 December.
-- The three otherwise identical stand-up rows are assigned 3 / 5 / 6 December
-- in their original import order. Review that mapping before running.
-- Fill missing values only; retain manually curated times, visibility,
-- cancellations, completion markers, interests, check-ins and feedback.
-- Unknown ends remain NULL. No automatic feedback-opening time is invented.
BEGIN;

WITH dates (id, starts_at, ends_at, old_note, new_note) AS (
    VALUES
    ('1229e702-077f-5418-b6f8-d02e0bc83b33'::uuid,
     '2026-12-02 16:30:00+02'::timestamptz, '2026-12-02 17:30:00+02'::timestamptz,
     NULL::text, NULL::text),
    ('f46c6e73-2739-5caa-b5dd-c0f3a2763382'::uuid,
     '2026-12-05 17:00:00+02'::timestamptz, NULL::timestamptz,
     'Source says 5 December (Saturday), 17:00. End time, year and organiser details need confirmation.',
     '5 December 2026 at 17:00 (Kyiv). End time and organiser details are still to be confirmed.'),
    ('393fda48-3db7-51a9-8340-d8d32baf2a63'::uuid,
     '2026-12-03 19:00:00+02'::timestamptz, NULL::timestamptz,
     'The supplied card lists 3, 5 and 6 December at 19:00. Confirm the year, end time and booking link before publishing this date.',
     'This listing is for 3 December 2026 at 19:00 (Kyiv). End time and booking details are still to be confirmed.'),
    ('b51ff70e-741c-5b54-a494-5e61d738da65'::uuid,
     '2026-12-05 19:00:00+02'::timestamptz, NULL::timestamptz,
     'The supplied card lists 3, 5 and 6 December at 19:00. Confirm the year, end time and booking link before publishing this date.',
     'This listing is for 5 December 2026 at 19:00 (Kyiv). End time and booking details are still to be confirmed.'),
    ('f6069ff6-316d-5a9f-a0dc-b540846556e2'::uuid,
     '2026-12-06 19:00:00+02'::timestamptz, NULL::timestamptz,
     'The supplied card lists 3, 5 and 6 December at 19:00. Confirm the year, end time and booking link before publishing this date.',
     'This listing is for 6 December 2026 at 19:00 (Kyiv). End time and booking details are still to be confirmed.')
)
UPDATE ksematch."Events" AS e
SET "StartsAt" = COALESCE(e."StartsAt", d.starts_at),
    "EndsAt" = CASE
        WHEN e."EndsAt" IS NULL AND (e."StartsAt" IS NULL OR e."StartsAt" = d.starts_at)
        THEN d.ends_at ELSE e."EndsAt" END,
    "Description" = CASE
        WHEN e."StartsAt" IS NULL AND d.old_note IS NOT NULL
        THEN replace(e."Description", d.old_note, d.new_note)
        ELSE e."Description" END
FROM dates AS d
WHERE e."Id" = d.id AND NOT e."IsCancelled"
  AND (e."StartsAt" IS NULL OR
       (e."EndsAt" IS NULL AND d.ends_at IS NOT NULL AND e."StartsAt" = d.starts_at))
  AND (e."EndsAt" IS NULL OR COALESCE(e."StartsAt", d.starts_at) <= e."EndsAt")
RETURNING e."Id", e."Title",
    e."StartsAt" AT TIME ZONE 'Europe/Kyiv' AS "StartsAtKyiv",
    e."EndsAt" AT TIME ZONE 'Europe/Kyiv' AS "EndsAtKyiv";

COMMIT;

-- Review every imported record, including those still without a specific slot.
-- F1: 6 December, no start time supplied.
-- Garage sale: 18 December, no start time supplied.
-- Cinema: a release date is not a chosen screening.
-- Exhibition/rink: opening period/hours are not a chosen group visit slot.
-- StartsAt is a timestamp: do not encode a date-only value as midnight, since
-- that would display an invented time and close new interest at midnight.
SELECT "Id", "Title",
    "StartsAt" AT TIME ZONE 'Europe/Kyiv' AS "StartsAtKyiv",
    "EndsAt" AT TIME ZONE 'Europe/Kyiv' AS "EndsAtKyiv",
    CASE WHEN "IsCancelled" THEN 'Cancelled'
         WHEN "OutcomeConfirmedEndedAt" <= now() OR COALESCE("EndsAt", "StartsAt") <= now() THEN 'Past / started'
         WHEN "StartsAt" IS NULL THEN 'Specific start time still needed'
         ELSE 'Upcoming' END AS "ScheduleStatus",
    "IsPublished", "Description"
FROM ksematch."Events"
WHERE "Id" IN (
    '6598ef4b-4af8-55c2-80c4-550c37dcc800',
    '1229e702-077f-5418-b6f8-d02e0bc83b33',
    '5ec78ef1-f772-5c22-8e37-26f2ebe105c1',
    '28a79249-ef1d-5d13-ab08-6804476de1f4',
    'f46c6e73-2739-5caa-b5dd-c0f3a2763382',
    'f659d7d7-eda6-52f1-b972-f86c9fd0c5a4',
    '6444f1ea-1d17-5203-91e3-19e85c060739',
    '393fda48-3db7-51a9-8340-d8d32baf2a63',
    'b51ff70e-741c-5b54-a494-5e61d738da65',
    'f6069ff6-316d-5a9f-a0dc-b540846556e2'
)
ORDER BY "StartsAt" NULLS LAST, "Title", "Id";
