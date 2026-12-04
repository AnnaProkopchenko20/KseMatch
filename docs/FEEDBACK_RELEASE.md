# Release post-event feedback

The improved feedback flow is implemented locally. It uses the existing sign-in and PostHog configuration. No email, Calendar or new Slack integration is required.

## Database first

For an existing database with migration 07 applied, run `scripts/database/08-post-event-feedback.sql` as the owner in development and production before deploying this code. It adds final-response fields and prompt state, replaces the interest-only check-in foreign key with independent account/event keys, and adds constraints/indexes. The script includes the runtime grant for reminder choices.

For a new database use the regenerated 01-schema.sql and 02-runtime-role.sql. The running application does not apply migrations. Keep migration 07's analytics cleanup table and grant.

Copy the new upgrade to your clipboard:

```powershell
Get-Content -LiteralPath "C:\Year3Term1\MGMT303\KSEMatch\scripts\database\08-post-event-feedback.sql" -Raw -Encoding UTF8 | Set-Clipboard
```

Existing check-ins are preserved as legacy responses with no invented attendance outcome, rating or final submission time. They remain eligible for a final-feedback prompt. The new app prevents a partial check-in from overwriting a final response. Avoid reverting to an older app that lacks that protection once final responses exist.

## Event completion and visible behavior

After an event ends, people with historical interest or a recorded contact attempt see up to three personal prompts on Events; See all shows the rest. Later snoozes 24 hours, Dismiss stays dismissed, and the event-page link remains available. A final response suppresses the prompt. Pre-event plan updates do not suppress it.

The form asks about contact/agreement, attendance, optional experience/helpfulness ratings and an optional private comment. Contact-only people can respond without publishing a profile. Unknown answers remain unknown. Saves are versioned; duplicate POST retries do not inflate submissions, and stale edits ask the user to reload.

An event with only a start time does not automatically qualify as ended. If a maintainer has independently confirmed an undated/partially dated event has finished, use the owner connection to set an explicit completion marker (replace the UUID with the actual event ID):

```sql
UPDATE ksematch."Events"
SET "OutcomeConfirmedEndedAt" = now()
WHERE "Id" = 'ACTUAL_EVENT_UUID' AND "IsPublished" AND NOT "IsCancelled";
```

This does not invent a scheduled end time. It also closes new interest/contact handoffs and moves the event to Past. The runtime account cannot edit curated events. Cancelled events do not receive final-feedback prompts.

## Analytics and evaluation

In PostHog Activity, look for `feedback_submitted` after saving a final response. It includes `attendance_outcome`, optional `experience_rating`/`helpfulness_rating`, `feedback_revision` and `is_update`, plus the existing actor/event/environment/test properties. Initial submissions have is_update=false; edits have true. Comments and contact dates remain out of PostHog.

Keep production/test filters on every insight. Count initial submissions separately from edits. Use the latest PostgreSQL row per account/event for outcome and rating distributions, via `scripts/database/09-feedback-metrics.sql`; configure its cutoff/tester exclusions before reporting. Do not sum all historical positive analytics events after someone changes their answer. Two people reporting one meetup are two respondents, not two verified matches.

## Acceptance before deploying

Local verification: 147 tests passed (81 Application and 66 Web); the single real PostgreSQL case was skipped without its development connection. Release publish passed and EF reports no pending model changes. These checks do not establish live database migration behavior, live ingestion or a manual mobile/keyboard visual pass.

1. Verify migration/grants on a development database, including an existing legacy check-in and a contact-only user. The real PostgreSQL test covers revisions, concurrent saves, retries, prompt expiry and deletion cascades when its development connection is configured.
2. Sign in and open Events after an eligible event has ended. Test Give feedback, Later, Dismiss and the direct event-page link.
3. Submit did-not-attend, attended-alone and KSEMatch-company outcomes. Try optional ratings/comments; verify contact/agreement requirements and edited responses. Inspect a mobile viewport and keyboard navigation; the form requires no JavaScript.
4. Confirm the private comment is escaped on redisplay and absent from PostHog's raw event. Check that duplicate retries generate one revision/event.
5. Deploy the reviewed main revision after the SQL change. Confirm Render is Live and repeat one real flow. No live deployment or ingestion is established by the local fake-provider/transport tests.
