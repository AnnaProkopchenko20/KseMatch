-- Aggregate results only. Run as an authorised maintainer; no public analytics endpoint.
SELECT "Action", count(*) AS actions, count(DISTINCT "UserId") AS signed_in_users
FROM ksematch."UsageEvents" GROUP BY "Action" ORDER BY "Action";

-- A Slack link action is an ATTEMPT, not proof that a message was sent.
SELECT e."Title", count(*) FILTER (WHERE i."IsActive") AS currently_interested
FROM ksematch."Events" e LEFT JOIN ksematch."Interests" i ON i."EventId" = e."Id"
GROUP BY e."Id", e."Title" ORDER BY e."Title";

-- Seven-day first-contact cohort: dates are self-reported Kyiv dates, day-level precision.
-- Pending users do not enter the denominator. Missing reports remain unknown.
WITH cohort AS (
  SELECT u."Id", (u."FirstLookingAt" AT TIME ZONE 'Europe/Kyiv')::date AS started
  FROM ksematch."Users" u WHERE u."FirstLookingAt" <= now() - interval '7 days'
), outcomes AS (
  SELECT c."Id", EXISTS (SELECT FROM ksematch."CheckIns" f WHERE f."UserId" = c."Id"
     AND f."Contacted" AND f."FirstContactDate" BETWEEN c.started AND c.started + 7) AS reported_contact,
     EXISTS (SELECT FROM ksematch."CheckIns" f WHERE f."UserId" = c."Id") AS responded
  FROM cohort c
)
SELECT count(*) AS eligible_users, count(*) FILTER (WHERE responded) AS respondents,
  count(*) FILTER (WHERE reported_contact) AS reported_contact_within_7_days,
  round(100.0 * count(*) FILTER (WHERE reported_contact) / nullif(count(*), 0), 1) AS observed_cohort_contact_percent
FROM outcomes;

-- Agreement among contact-reporting respondents, per user (not per click).
WITH reports AS (
 SELECT "UserId", bool_or("Contacted") AS contacted, bool_or("Agreed") AS agreed,
   bool_or("AttendedTogether") AS attended
 FROM ksematch."CheckIns" GROUP BY "UserId"
)
SELECT count(*) FILTER (WHERE contacted) AS contacted_respondents,
 count(*) FILTER (WHERE contacted AND agreed IS NOT NULL) AS answered_agreement,
 count(*) FILTER (WHERE contacted AND agreed) AS reported_agreement,
 count(*) FILTER (WHERE attended IS NOT NULL) AS answered_attendance,
 count(*) FILTER (WHERE attended) AS reported_joint_attendance
FROM reports;
