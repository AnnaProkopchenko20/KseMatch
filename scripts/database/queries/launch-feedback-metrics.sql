-- READ ONLY. Fill launch_at and tester/event exclusions before running.
-- Cohort: known participants of published, non-cancelled events whose feedback
-- opens within [launch_at, current cutoff]. Missing ends use next Kyiv midnight.
-- The fallback is a feedback threshold, not confirmed event completion.
-- Current-state snapshot, NOT a reconstruction of a past cutoff. Save aggregates.
-- Reviewed against the schema; not executed against production during this audit.
WITH settings AS (
    SELECT NULL::timestamptz AS launch_at, -- REQUIRED: e.g. actual launch with +02:00
           CURRENT_TIMESTAMP AS as_of,
           ARRAY[]::uuid[] AS excluded_user_ids,
           ARRAY[]::uuid[] AS excluded_event_ids
), scheduled_events AS (
    SELECT e."Id", least(e."OutcomeConfirmedEndedAt", coalesce(e."EndsAt",
        (date_trunc('day', e."StartsAt" AT TIME ZONE 'Europe/Kyiv') + interval '1 day') AT TIME ZONE 'Europe/Kyiv')) AS feedback_opens_at
    FROM ksematch."Events" e CROSS JOIN settings s
    WHERE e."IsPublished" AND NOT e."IsCancelled"
      AND NOT (e."Id" = ANY(s.excluded_event_ids))
), completed_events AS (
    SELECT e."Id" FROM scheduled_events e CROSS JOIN settings s
    WHERE e.feedback_opens_at >= s.launch_at AND e.feedback_opens_at <= s.as_of
), participants AS (
    SELECT i."UserId", i."EventId" FROM ksematch."Interests" i CROSS JOIN settings s
    WHERE i."JoinedAt" <= s.as_of
    UNION
    SELECT u."UserId", u."EventId" FROM ksematch."UsageEvents" u CROSS JOIN settings s
    WHERE u."Action" = 'contact_attempt' AND u."OccurredAt" <= s.as_of
), eligible AS (
    SELECT p."UserId", p."EventId"
    FROM participants p JOIN completed_events e ON e."Id" = p."EventId"
    JOIN ksematch."Users" u ON u."Id" = p."UserId" CROSS JOIN settings s
    WHERE NOT u."IsDisabled" AND NOT (u."Id" = ANY(s.excluded_user_ids))
), latest AS (
    SELECT e."UserId", e."EventId", c."FeedbackSubmittedAt", c."AttendanceOutcome",
           c."ExperienceRating", c."HelpfulnessRating", c."Contacted", c."Agreed"
    FROM eligible e CROSS JOIN settings s
    LEFT JOIN ksematch."CheckIns" c ON c."UserId" = e."UserId" AND c."EventId" = e."EventId"
        AND c."FeedbackSubmittedAt" <= s.as_of AND c."AttendanceOutcome" BETWEEN 1 AND 4
), summary AS (
    SELECT count(*) AS eligible_user_events,
           count(DISTINCT "UserId") AS eligible_people,
           count("FeedbackSubmittedAt") AS final_responses,
           count(*) FILTER (WHERE "FeedbackSubmittedAt" IS NOT NULL AND "AttendanceOutcome" = 3) AS with_ksematch,
           count(*) FILTER (WHERE "FeedbackSubmittedAt" IS NOT NULL AND "Contacted") AS reported_contact,
           count(*) FILTER (WHERE "FeedbackSubmittedAt" IS NOT NULL AND "Agreed") AS reported_agreement,
           count("ExperienceRating") FILTER (WHERE "FeedbackSubmittedAt" IS NOT NULL AND "AttendanceOutcome" = 3) AS experience_n,
           round(avg("ExperienceRating") FILTER (WHERE "FeedbackSubmittedAt" IS NOT NULL AND "AttendanceOutcome" = 3), 2) AS experience_mean,
           count("HelpfulnessRating") FILTER (WHERE "FeedbackSubmittedAt" IS NOT NULL) AS helpfulness_n,
           round(avg("HelpfulnessRating") FILTER (WHERE "FeedbackSubmittedAt" IS NOT NULL), 2) AS helpfulness_mean
    FROM latest
), outcomes AS (
    SELECT o.code, o.label, count(l."FeedbackSubmittedAt") AS responses
    FROM (VALUES (1,'did_not_attend'),(2,'attended_alone'),(3,'with_ksematch_company'),(4,'with_other_company')) o(code,label)
    LEFT JOIN latest l ON l."AttendanceOutcome" = o.code AND l."FeedbackSubmittedAt" IS NOT NULL
    GROUP BY o.code, o.label
)
SELECT CASE WHEN s.launch_at IS NULL THEN 'SET launch_at BEFORE REPORTING'
            WHEN s.launch_at > s.as_of THEN 'LAUNCH IS IN THE FUTURE'
            ELSE 'Current-state snapshot; exclusions must be reviewed' END AS report_status,
       s.launch_at, s.as_of, s.launch_at AT TIME ZONE 'Europe/Kyiv' AS launch_kyiv,
       s.as_of AT TIME ZONE 'Europe/Kyiv' AS cutoff_kyiv,
       cardinality(s.excluded_user_ids) AS excluded_users_configured,
       cardinality(s.excluded_event_ids) AS excluded_events_configured,
       a.*,
       round(100.0 * a.final_responses / nullif(a.eligible_user_events,0),1) AS feedback_response_percent,
       round(100.0 * a.with_ksematch / nullif(a.final_responses,0),1) AS together_percent_of_respondents,
       (SELECT jsonb_agg(jsonb_build_object('outcome',o.label,'responses',o.responses,
           'percent',round(100.0*o.responses/nullif(a.final_responses,0),1)) ORDER BY o.code) FROM outcomes o) AS outcome_distribution
FROM settings s CROSS JOIN summary a;
