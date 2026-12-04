-- Read-only evaluation of latest final responses. Run after migration 08.
-- Set the analysis cutoff and excluded internal tester UUIDs before reporting.
-- Eligibility is a user/event combination, not a verified pair or group.
-- as_of controls event eligibility. Run at the declared cutoff and save the
-- aggregate snapshot; overwritten older feedback revisions are not reconstructible.
-- Missing end: feedback opens after the start's Kyiv calendar day, not at start.
WITH settings AS (
    SELECT now() AS as_of, ARRAY[]::uuid[] AS excluded_user_ids
), participants AS (
    SELECT "UserId", "EventId" FROM ksematch."Interests"
    UNION
    SELECT "UserId", "EventId" FROM ksematch."UsageEvents" WHERE "Action" = 'contact_attempt'
), eligible AS (
    SELECT p."UserId", p."EventId"
    FROM participants p
    JOIN ksematch."Users" u ON u."Id" = p."UserId"
    JOIN ksematch."Events" e ON e."Id" = p."EventId"
    CROSS JOIN settings s
    WHERE NOT u."IsDisabled" AND NOT (u."Id" = ANY(s.excluded_user_ids))
      AND e."IsPublished" AND NOT e."IsCancelled"
      AND (e."EndsAt" <= s.as_of OR e."OutcomeConfirmedEndedAt" <= s.as_of
           OR (e."EndsAt" IS NULL AND e."StartsAt" <
               (date_trunc('day', s.as_of AT TIME ZONE 'Europe/Kyiv') AT TIME ZONE 'Europe/Kyiv')))
), latest AS (
    SELECT e.*, c."FeedbackSubmittedAt", c."AttendanceOutcome", c."ExperienceRating", c."HelpfulnessRating"
    FROM eligible e
    LEFT JOIN ksematch."CheckIns" c ON c."UserId" = e."UserId" AND c."EventId" = e."EventId"
)
SELECT count(*) AS eligible_user_events,
       count("FeedbackSubmittedAt") AS final_responses,
       round(100.0 * count("FeedbackSubmittedAt") / nullif(count(*), 0), 1) AS response_percent,
       count(*) FILTER (WHERE "FeedbackSubmittedAt" IS NOT NULL AND "AttendanceOutcome" = 3) AS attended_with_ksematch_company,
       round(100.0 * count(*) FILTER (WHERE "FeedbackSubmittedAt" IS NOT NULL AND "AttendanceOutcome" = 3)
         / nullif(count("FeedbackSubmittedAt"), 0), 1) AS together_percent_of_respondents,
       count("ExperienceRating") FILTER (WHERE "FeedbackSubmittedAt" IS NOT NULL) AS experience_rating_responses,
       round(avg("ExperienceRating") FILTER (WHERE "FeedbackSubmittedAt" IS NOT NULL), 2) AS mean_experience,
       count("HelpfulnessRating") FILTER (WHERE "FeedbackSubmittedAt" IS NOT NULL) AS helpfulness_rating_responses,
       round(avg("HelpfulnessRating") FILTER (WHERE "FeedbackSubmittedAt" IS NOT NULL), 2) AS mean_helpfulness
FROM latest;

-- Outcome distribution across the current final responses. Apply the same
-- event/user exclusions as above if this query is used in a formal report.
SELECT "AttendanceOutcome", count(*) AS responses
FROM ksematch."CheckIns"
WHERE "FeedbackSubmittedAt" IS NOT NULL
GROUP BY "AttendanceOutcome" ORDER BY "AttendanceOutcome";
-- 1 = did not attend; 2 = alone; 3 = KSEMatch company; 4 = other company.
