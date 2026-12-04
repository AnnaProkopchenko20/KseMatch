-- DATA ONLY: reviewed against the user's current 10-row curated-event export.
-- Run in Neon SQL Editor as the migration/database owner, not ksematch_app.
-- Read this file as UTF-8 when copying it. It contains the exact old mojibake.
-- Only Description, Location, UpdatedAt and Revision change.
-- All IDs, dates, completion flags, publication/cancellation, sources, images,
-- user posts, interests, check-ins and usage records are preserved.
-- Changed unexpected text/identity causes an exception and transaction rollback.
-- Already-clean rows are accepted on rerun and are not updated again.
BEGIN;
CREATE TEMP TABLE _ksematch_curated_copy (
    id uuid PRIMARY KEY, title text NOT NULL,
    old_description text NOT NULL, old_location text NOT NULL,
    new_description text NOT NULL, new_location text NOT NULL
) ON COMMIT DROP;
INSERT INTO _ksematch_curated_copy VALUES
('f46c6e73-2739-5caa-b5dd-c0f3a2763382'::uuid, '35 Years of Dignity. Unity',
 'Orchestra concert featuring Shchedryk and music from a big band, jazz and folk. 5 December 2026 at 17:00 (Kyiv). End time and organiser details are still to be confirmed.',
 'National Philharmonic of Ukraine, 2 Volodymyrskyi Descent, Kyiv',
 'An orchestra concert featuring Shchedryk, big band music, jazz and folk.',
 'National Philharmonic of Ukraine, 2 Volodymyrskyi Descent, Kyiv'),
('1229e702-077f-5418-b6f8-d02e0bc83b33'::uuid, 'A second birth for the Sine-beta process',
 'KSE Mathematics Seminar with Thomas Leble, Simons Professor in the Mathematics Department at KSE. A new proof of the existence of the Sine-beta point process using its statistical-physics interpretation.',
 'KSE Campus Obolon, Obolonska Naberezhna 19, building 3, room [3.1]',
 'KSE Mathematics Seminar with Thomas Leble, Simons Professor in the Mathematics Department at KSE. A new proof of the existence of the Sine-beta point process using its statistical-physics interpretation.',
 'KSE Campus Obolon, Obolonska Naberezhna 19, building 3, room 3.1'),
('5ec78ef1-f772-5c22-8e37-26f2ebe105c1'::uuid, 'Cinema: Ebenezer',
 'A gothic take on Dickensâ€™ A Christmas Carol. The supplied card says in cinemas since 12 November and asks viewers to check showtimes. Choose and confirm a specific screening before publishing.',
 'Cinemas across Kyiv',
 'A gothic take on Dickens'' A Christmas Carol. Check Kyiv cinema listings for screening dates and times.',
 'Cinemas across Kyiv'),
('f659d7d7-eda6-52f1-b972-f86c9fd0c5a4'::uuid, 'Crystal Ice Rink',
 'An outdoor ice rink with unlimited skating and skate rental included in the ticket, according to the supplied announcement. Source says daily until 1 February 2027. Select and confirm a visit time before publishing.',
 'River Mall, 12 Dniprovska Embankment, Kyiv',
 'Outdoor skating at River Mall, open daily until 1 February 2027. The announced ticket includes unlimited skating and skate rental.',
 'River Mall, 12 Dniprovska Embankment, Kyiv'),
('6598ef4b-4af8-55c2-80c4-550c37dcc800'::uuid, 'F1 club: Abu Dhabi Grand Prix viewing',
 'Student F1 club viewing of the final Abu Dhabi Grand Prix. Source lists 6 December, at the Feofaniia terrace or online. Start/end time and year need confirmation.',
 'Feofaniia terrace / online',
 '6 December: watch the Abu Dhabi Grand Prix with the KSE F1 club at the Feofaniia terrace or online. Check the club announcement for the start time and joining details.',
 'Feofaniia terrace / online'),
('6444f1ea-1d17-5203-91e3-19e85c060739'::uuid, 'KSE Garage Sale',
 'The event form lists 18 December at KSE and says more details will follow. Confirm year, time and exact location before publishing.',
 'KSE â€” exact location to be confirmed',
 '18 December: a community garage sale at KSE. Time and the exact location will be announced.',
 'KSE (exact location to be announced)'),
('28a79249-ef1d-5d13-ab08-6804476de1f4'::uuid, 'Temporarily Permanent exhibition',
 'Five artists explore how to live through a war you can never get used to, through painting, sculpture and video art. Source says until 6 December, Wednesday-Sunday 11:00-18:00. Confirm a visit date and year before publishing.',
 'Museum of the Ukrainian Diaspora, 40B Kniaziv Ostrozkykh St, Kyiv',
 'Until 6 December, Wednesday-Sunday, 11:00-18:00. Painting, sculpture and video art by five artists exploring life during the war.',
 'Museum of the Ukrainian Diaspora, 40B Kniaziv Ostrozkykh St, Kyiv'),
('393fda48-3db7-51a9-8340-d8d32baf2a63'::uuid, 'Underground Stand-Up',
 'An informal evening of comedy. This listing is for 3 December 2026 at 19:00 (Kyiv). End time and booking details are still to be confirmed.',
 'Underground Standup Club, Zolotovoritska St, Kyiv',
 'An informal evening of stand-up comedy at Underground Standup Club.',
 'Underground Standup Club, Zolotovoritska St, Kyiv'),
('b51ff70e-741c-5b54-a494-5e61d738da65'::uuid, 'Underground Stand-Up',
 'An informal evening of comedy. This listing is for 5 December 2026 at 19:00 (Kyiv). End time and booking details are still to be confirmed.',
 'Underground Standup Club, Zolotovoritska St, Kyiv',
 'An informal evening of stand-up comedy at Underground Standup Club.',
 'Underground Standup Club, Zolotovoritska St, Kyiv'),
('f6069ff6-316d-5a9f-a0dc-b540846556e2'::uuid, 'Underground Stand-Up',
 'An informal evening of comedy. This listing is for 6 December 2026 at 19:00 (Kyiv). End time and booking details are still to be confirmed.',
 'Underground Standup Club, Zolotovoritska St, Kyiv',
 'An informal evening of stand-up comedy at Underground Standup Club.',
 'Underground Standup Club, Zolotovoritska St, Kyiv');

DO $guard$
BEGIN
    PERFORM 1 FROM ksematch."Events" e
        JOIN pg_temp._ksematch_curated_copy p ON p.id = e."Id" FOR UPDATE OF e;
    IF EXISTS (
        SELECT 1 FROM pg_temp._ksematch_curated_copy p
        LEFT JOIN ksematch."Events" e ON e."Id" = p.id
        WHERE e."Id" IS NULL OR e."CreatorId" IS NOT NULL OR e."Title" IS DISTINCT FROM p.title
           OR NOT ((e."Description" IS NOT DISTINCT FROM p.old_description AND e."Location" IS NOT DISTINCT FROM p.old_location)
                OR (e."Description" IS NOT DISTINCT FROM p.new_description AND e."Location" IS NOT DISTINCT FROM p.new_location))
    ) THEN
        RAISE EXCEPTION 'Curated event copy changed since export, a target is missing, or a target is user-owned. No cleanup committed. Refresh the export and review.';
    END IF;
END $guard$;

UPDATE ksematch."Events" e
SET "Description" = p.new_description,
    "Location" = p.new_location,
    "UpdatedAt" = CURRENT_TIMESTAMP,
    "Revision" = e."Revision" + 1
FROM pg_temp._ksematch_curated_copy p
WHERE e."Id" = p.id AND e."CreatorId" IS NULL
  AND (e."Description" IS DISTINCT FROM p.new_description OR e."Location" IS DISTINCT FROM p.new_location);

SELECT e."Id", e."Title", e."Description", e."Location",
       e."StartsAt" AT TIME ZONE 'Europe/Kyiv' AS "StartsAtKyiv",
       e."EndsAt" AT TIME ZONE 'Europe/Kyiv' AS "EndsAtKyiv",
       e."IsPublished", e."IsCancelled", e."OutcomeConfirmedEndedAt", e."Revision"
FROM ksematch."Events" e JOIN pg_temp._ksematch_curated_copy p ON p.id = e."Id"
ORDER BY e."Title", e."StartsAt", e."Id";
COMMIT;
