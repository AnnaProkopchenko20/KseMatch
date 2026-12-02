-- DATA ONLY: no schema, role, or migration-history changes.
-- FIRST apply 05-optional-event-details.sql to an existing database.
-- Run as neondb_owner in the intended Neon project/database.
-- Imports the ten public announcements from the team's Forms, with unknown times left NULL.
-- Explicitly publishes these source IDs, including previously imported drafts.
-- Rerunning preserves existing text/dates and does not duplicate records, but republishes
-- non-cancelled source events. Do not rerun if you intend to keep one of these events hidden.
BEGIN;

INSERT INTO ksematch."Events" ("Id","Title","Description","Location","SourceUrl","ImagePath","StartsAt","EndsAt","IsPublished","IsCancelled") VALUES
('6598ef4b-4af8-55c2-80c4-550c37dcc800','F1 club: Abu Dhabi Grand Prix viewing','Student F1 club viewing of the final Abu Dhabi Grand Prix. Source lists 6 December, at the Feofaniia terrace or online. Start/end time and year need confirmation.','Feofaniia terrace / online','','',NULL,NULL,true,false),
('1229e702-077f-5418-b6f8-d02e0bc83b33','A second birth for the Sine-beta process','KSE Mathematics Seminar with Thomas Leble, Simons Professor in the Mathematics Department at KSE. A new proof of the existence of the Sine-beta point process using its statistical-physics interpretation.','KSE Campus Obolon, Obolonska Naberezhna 19, building 3, room [3.1]','https://forms.kse.ua/ssokseorgua/form/AsecondbirthfortheSinebetaprocess/formperma/_tPQjtaa01r2ZQXfb48l3OC9JPZhtUKdlSsLa_fx1-o','/images/events/sine-beta-seminar.png','2026-12-02T16:30:00+02:00','2026-12-02T17:30:00+02:00',true,false),
('5ec78ef1-f772-5c22-8e37-26f2ebe105c1','Cinema: Ebenezer','A gothic take on Dickens’ A Christmas Carol. The supplied card says in cinemas since 12 November and asks viewers to check showtimes. Choose and confirm a specific screening before publishing.','Cinemas across Kyiv','','/images/events/cinema-ebenezer.png',NULL,NULL,true,false),
('28a79249-ef1d-5d13-ab08-6804476de1f4','Temporarily Permanent exhibition','Five artists explore how to live through a war you can never get used to, through painting, sculpture and video art. Source says until 6 December, Wednesday-Sunday 11:00-18:00. Confirm a visit date and year before publishing.','Museum of the Ukrainian Diaspora, 40B Kniaziv Ostrozkykh St, Kyiv','','/images/events/temporarily-permanent.png',NULL,NULL,true,false),
('f46c6e73-2739-5caa-b5dd-c0f3a2763382','35 Years of Dignity. Unity','Orchestra concert featuring Shchedryk and music from a big band, jazz and folk. Source says 5 December (Saturday), 17:00. End time, year and organiser details need confirmation.','National Philharmonic of Ukraine, 2 Volodymyrskyi Descent, Kyiv','','/images/events/orchestra.png',NULL,NULL,true,false),
('f659d7d7-eda6-52f1-b972-f86c9fd0c5a4','Crystal Ice Rink','An outdoor ice rink with unlimited skating and skate rental included in the ticket, according to the supplied announcement. Source says daily until 1 February 2027. Select and confirm a visit time before publishing.','River Mall, 12 Dniprovska Embankment, Kyiv','','/images/events/ice-rink.png',NULL,NULL,true,false),
('6444f1ea-1d17-5203-91e3-19e85c060739','KSE Garage Sale','The event form lists 18 December at KSE and says more details will follow. Confirm year, time and exact location before publishing.','KSE — exact location to be confirmed','','',NULL,NULL,true,false),
('393fda48-3db7-51a9-8340-d8d32baf2a63','Underground Stand-Up','An informal evening of comedy. The supplied card lists 3, 5 and 6 December at 19:00. Confirm the year, end time and booking link before publishing this date.','Underground Standup Club, Zolotovoritska St, Kyiv','','/images/events/underground-standup.png',NULL,NULL,true,false),
('b51ff70e-741c-5b54-a494-5e61d738da65','Underground Stand-Up','An informal evening of comedy. The supplied card lists 3, 5 and 6 December at 19:00. Confirm the year, end time and booking link before publishing this date.','Underground Standup Club, Zolotovoritska St, Kyiv','','/images/events/underground-standup.png',NULL,NULL,true,false),
('f6069ff6-316d-5a9f-a0dc-b540846556e2','Underground Stand-Up','An informal evening of comedy. The supplied card lists 3, 5 and 6 December at 19:00. Confirm the year, end time and booking link before publishing this date.','Underground Standup Club, Zolotovoritska St, Kyiv','','/images/events/underground-standup.png',NULL,NULL,true,false)
ON CONFLICT ("Id") DO NOTHING;

-- Publish existing source drafts too; keep curated fields, participants and cancellations.
UPDATE ksematch."Events" SET "IsPublished" = true
WHERE NOT "IsCancelled" AND "Id" IN (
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
);

COMMIT;

-- Show source records and their current publication status.
SELECT "Id", "Title",
    CASE WHEN NOT "IsPublished" THEN 'Draft - hidden'
         WHEN "IsCancelled" THEN 'Cancelled'
         WHEN COALESCE("EndsAt", "StartsAt") <= now() THEN 'Published - past/started'
         WHEN "StartsAt" IS NULL THEN 'Published - date/time pending'
         ELSE 'Published - upcoming/ongoing' END AS "Status",
    "StartsAt" AT TIME ZONE 'Europe/Kyiv' AS "StartsAtKyiv",
    "EndsAt" AT TIME ZONE 'Europe/Kyiv' AS "EndsAtKyiv",
    "Location"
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
ORDER BY "IsPublished" DESC, "StartsAt" NULLS LAST, "Title", "Id";
