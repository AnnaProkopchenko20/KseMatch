# PostHog setup and release

The backend integration is implemented, disabled by default. Account/project registration and live deployment are still owner steps. The improved feedback form is also implemented locally; see [FEEDBACK_RELEASE.md](FEEDBACK_RELEASE.md) for its separate migration and deployment steps.

## 1. Apply the database change before deploying this code

As the migration owner, run `scripts/database/07-analytics-cleanup.sql` in each intended existing development/production database. It creates the durable analytics deletion queue and grants the runtime role SELECT/INSERT. Apply this even if analytics stays disabled: account deletion must remember external records from a previous enabled deployment.

For a fresh database, use the regenerated `01-schema.sql`, then `02-runtime-role.sql`. No app startup migrations, schema privileges or personal PostHog API key are needed.

## 2. Register PostHog yourself

1. Open https://eu.posthog.com/signup and register your own account. Use EU Cloud and create an organisation named KSEMatch.
2. Stay on the free plan without adding a payment card. Rename Default Project to KSEMatch. One project is sufficient; test events have environment/is_test properties.
3. Choose Product Analytics and C#/.NET or manual server-side installation. Enter the existing Render HTTPS origin if requested.
4. Skip browser scripts, session replay and additional products. No events appear until this backend is configured and run.
5. Open Settings > Project and copy the Project token / Project API key from Project variables. It is not the numeric project ID or a personal/secret API key.

## 3. Configure local development

Run from the repository root. Use the existing Web user-secrets project; do not initialise a different secrets ID.

```powershell
dotnet user-secrets set "PostHog:ProjectToken" "YOUR_PROJECT_TOKEN" --project src/KSEMatch.Web
dotnet user-secrets set "PostHog:HostUrl" "https://eu.i.posthog.com" --project src/KSEMatch.Web
dotnet user-secrets set "Analytics:Enabled" "true" --project src/KSEMatch.Web
```

All Development events have `is_test = true`. Set Analytics:Enabled false to stop capture; the disabled path does not instantiate the SDK. Database profiles/events still require the existing local database, certificate and Google configuration.

## 4. Configure Render with the reviewed code

| Environment variable | Value |
|---|---|
| Analytics__Enabled | true when ready to collect pilot data |
| PostHog__ProjectToken | Project ingestion token |
| PostHog__HostUrl | https://eu.i.posthog.com |
| Analytics__TestUserIds__0 | Optional production tester's internal account UUID |

Use indexed tester variables `__1`, `__2`, etc. Production test classification is server configured, never a query/form parameter. Save configuration without deploying the old revision, then deploy the reviewed code after the migration. Keep Google Calendar and new Slack functionality out of this release.

## 5. Verify ingestion and dashboard

1. Sign in; open Events and one published event. Inspect PostHog activity/events for login_succeeded, events_opened and event_opened with the same `ksematch:ACCOUNT-GUID` distinct ID.
2. Save a profile, join twice and withdraw twice. Expect one interest_joined and one interest_withdrawn; repeated unchanged clicks do not create another transition.
3. A contact_attempt only records the existing handoff. checkin_saved records a saved current-form submission, including edits, not a verified match or completed final feedback.
4. Check that email, Google subject, Slack ID, full URL, IP, first-contact date and free text are absent. No browser replay should appear.
5. Create a KSEMatch pilot dashboard. On every insight use `environment = production`, `is_test = false`, the actual pilot dates and Europe/Kyiv display timezone. Use unique users for reach, and hold event_id constant in event-opened -> interest-joined funnels. Use latest PostgreSQL check-ins for outcome distributions.
6. Verify a deployment restart preserves sessions and queued events reach PostHog. The SDK flushes after responses with queued captures and on shutdown, with a finite HTTP/flush budget. Crashes can still lose events; PostgreSQL remains authoritative.

## External deletion runbook (maintainer responsibility)

The app has a capture token only. It queues external cleanup atomically with local account removal. It does not call PostHog's deletion API or promise immediate external deletion.

1. Review pending requests using an owner/maintenance connection:

   ```sql
   SELECT "UserId", 'ksematch:' || "UserId"::text AS distinct_id, "RequestedAt"
   FROM ksematch."AnalyticsDeletionRequests"
   ORDER BY "RequestedAt";
   ```

2. Do not delete PostHog records while old requests/batches might still arrive. Process requests after a 24-hour quiet period. Restart the service before processing cleanup, and stop any old deployment that could retain a suspended queue; buffers from a stopped process cannot be sent later. A browser retry after deletion fails account validation; signing in anew receives a different internal UUID.
3. In PostHog Persons, locate the exact distinct ID and delete the person **and associated events**. Verify deletion processing completes, not merely that the person disappeared. If no matching person appears, check event ingestion and outstanding deletion status before declaring completion. A request from an account never exported can be closed after confirming absence.
4. Only after verification, delete that exact request using parameterised owner tooling or a manually reviewed exact UUID. The runtime role cannot remove requests. Do not bulk-clear the queue to hide pending work.
5. Include all PostHog persons/events in trial-end cleanup, within the project's existing 30-day request deadline. Account for PostHog's asynchronous event removal and provider backup expiry; neither is instantaneous. Keep only suitable aggregate assignment results. Before restoring a database backup, preserve/reapply account deletions and pending requests so cleaned-up identities are not resurrected/exported again.

Reference: https://posthog.com/docs/privacy/data-storage. Provider UI labels and processing times can change. Manual verification is required; there is no scheduled maintainer worker in this MVP.

## Validation and limits

The implementation uses PostHog.AspNetCore 2.10.1 (core 2.26.6), typed property allowlisting, an SDK BeforeSend scrubber, service decorators and an allowlisted Razor Page GET filter. SDK request-context enrichment and automatic exception capture are not enabled. Invalid enabled configuration fails startup; a later analytics outage does not undo user actions.

Automated tests use a simulated Google provider, recording analytics and a real PostHog SDK against a fake HTTP transport. They do not prove live PostHog ingestion or actual Render suspension behavior. The PostgreSQL migration/concurrency/deletion case requires the development owner test connection; do not count it as passed when skipped. See the current implementation plan for the verification results recorded during this change.
