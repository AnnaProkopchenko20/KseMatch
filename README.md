# KSEMatch

A small MGMT303 student project: verified KSE Google sign-in, optional community profiles, curated events, interested peers, Slack handoff and outcome check-ins. Server-rendered Razor Pages; no SPA, Slack API token, user password system, or in-app chat.

## Start here

- [Current follow-up release](docs/EVENT_DISCOVERY_RELEASE.md): SQL steps and five clean commits for optional schedules, readable event discovery and Linux startup.
- [Design options](docs/DESIGN_OPTIONS.md): implemented light Hub-style cards plus compact/agenda alternatives.
- [Google OAuth setup](docs/GOOGLE_SETUP.md): existing client/settings and callback stay unchanged.
- [Neon, restricted roles and session certificates](docs/NEON_SETUP.md): apply database setup before enabling stored profiles.
- [Acceptance checks](docs/BASIC_EVENT_FLOW_TESTING.md): automated/manual tests and release gates.
- [Verification status](docs/VERIFICATION.md): what has actually been checked and what remains unverified.
- [Supplied event sources](docs/EVENT_SOURCES.md): source announcements with incomplete details allowed, without invented schedules.
- [PostHog setup and release](docs/POSTHOG_SETUP.md): optional backend analytics, migration, dashboard and external deletion runbook.
- [Post-event feedback release](docs/FEEDBACK_RELEASE.md): migration 08, personal reminders, outcome/experience form, analytics and evaluation.
- [Feedback design](docs/FEEDBACK_IMPLEMENTATION_PLAN.md): implemented rules and acceptance cases.

## Structure

| Project | Responsibility |
|---|---|
| KSEMatch.Application | Plain models, account eligibility, profile/interest/contact/check-in business rules, one use-case-specific storage interface |
| KSEMatch.Infrastructure | Google/cookie integration, PostgreSQL EF mappings/migrations/store, framework Data Protection key storage/protection |
| KSEMatch.Web | Razor pages, current-user mapping, HTTP boundary, configuration and composition |

Application has no ASP.NET, EF or NuGet dependencies. Tests are separate Application and Web integration projects. The existing Web project path and UserSecretsId are retained.

## Local run

Requires .NET 10. Keep OAuth credentials in the existing Web project's user-secrets, not source configuration. No actual credentials are included.

```powershell
dotnet restore KSEMatch.slnx --configfile NuGet.Config
dotnet dev-certs https --trust
dotnet run --project src/KSEMatch.Web --launch-profile https
```

Open https://localhost:7147. Trusting the certificate is normally a one-time setup.

Without ConnectionStrings:KSEMatch, the app remains in login-only mode: no app records are stored, event pages return an unavailable response, and in-memory keys invalidate sessions on restart. A stale browser form can then generate a missing-key diagnostic; refresh /login. Repeated failures without restart still need investigation.

With a database connection, startup requires a valid protecting certificate, existing migrated schema and readable key ring. There is no fallback to an empty ring for a wrong certificate. The running app never applies migrations or seeds public attendees.

## Configuration

Use colons for user-secrets keys, double underscores for environment variables.

| Environment variable | Purpose |
|---|---|
| Authentication__Google__ClientId | Google Web application OAuth client ID |
| Authentication__Google__ClientSecret | Matching secret |
| Authentication__Google__AllowedEmailDomain | kse.org.ua by default |
| Authentication__Google__AllowedHostedDomains | Permitted signed Workspace hd values; kse.org.ua by default |
| Site__ContactEmail | Real project contact; required when login is configured |
| Site__PublicOrigin | Public HTTPS origin; dev defaults to https://localhost:7147; Render derives it automatically |
| ConnectionStrings__KSEMatch | Restricted PostgreSQL runtime connection; SSL Mode=VerifyFull required |
| DataProtection__CertificatePemBase64 | Public certificate PEM encoded as base64; required with DB |
| DataProtection__PrivateKeyPemBase64 | Password-encrypted private-key PEM encoded as base64; required with DB |
| DataProtection__CertificatePassword | Encrypted private-key password; store separately from source |
| EventFlow__SlackWorkspaceUrl | Actual HTTPS workspace origin, not an app.slack.com/client path |
| Analytics__Enabled | false by default; enable explicit server-side PostHog events |
| PostHog__ProjectToken | PostHog project ingestion token, not a personal API key |
| PostHog__HostUrl | https://eu.i.posthog.com by default; match the project's region |
| Analytics__TestUserIds__0 | Optional internal tester account UUID to exclude from pilot results |
| PORT | Render's optional HTTP listening port |

All verified users in the configured KSE email and Workspace domains are eligible. There is no teammate invitation list or automatic admin role. Account eligibility demonstrates Google account control, not current enrolment or trustworthy behaviour.

## Behaviour and data

- The backend validates Google code/PKCE/state/nonce and ID-token issuer/audience/signature/expiry, verified email and Workspace hd. Google access/refresh tokens are not retained.
- With storage enabled, a private account is provisioned from Google's stable issuer/subject. Emails are not copied to the database. A user separately chooses whether to publish a display name and Slack member ID to authenticated KSE members.
- Interested lists expose only published active profiles. Profile hiding withdraws active interests. Profile and participation writes use the actor from the protected session, not a posted userId.
- Repeated/concurrent interest requests are deduplicated in PostgreSQL. Accepted interest changes and their action records commit together.
- Slack links are built from the configured workspace and a validated member ID. Ownership is self-reported. Opening Slack is a contact attempt, not proof of a message; no Slack conversations are accessed.
- Check-in contact/agreement/attendance are self-reported. Unanswered outcomes remain nullable. Attendance cannot be reported before the known event end.
- Normal sessions have a fixed 12-hour maximum; optional remembered cookies last seven days. There is no sliding renewal. Persisted, certificate-protected keys preserve sessions and unchanged forms across restarts. Sign out all devices increments a checked session version; deletion removes the account and associated personal records.
- The stored key ring and protecting certificate are distinct secrets. Keep separate certificates for development and production; keep the production environment name stable. The initial migration from ephemeral keys signs users out once.
- Essential cookies are Secure, HttpOnly and host-only. Forms require antiforgery tokens; no Google refresh token or localStorage token is used. Revoking access at Google does not instantly invalidate an existing app cookie.
- No third-party analytics scripts. Optional server-side PostHog capture measures explicit sign-in, discovery and business actions, with no raw identity/contact values or request enrichment. Minimal linked PostgreSQL usage records remain authoritative for SQL reports. These records are pseudonymous personal data, not anonymous visitors. There is no anonymous acquisition tracking.
- Database failures do not produce success confirmations or a misleading empty list. /healthz bypasses database/session lookups and remains a process-liveness probe.
- Account deletion cascades interests, check-ins and linked usage, and atomically retains a minimal external analytics cleanup request. A maintainer verifies PostHog removal separately, then removes that request. Trial-end purge/backup expiry remains a documented maintainer task, not an implemented scheduler. See POSTHOG_SETUP.md before enabling analytics.

## Database migrations and events

For a new database, apply 01-schema.sql and 02-runtime-role.sql, then optionally 03-events-from-forms.sql; see NEON_SETUP.md. For an existing initial database, apply 05-optional-event-details.sql before the updated population script. The runtime role cannot edit curated events or alter schema. Published events may have unknown times, venue, description, link or image. Unknown details are displayed honestly; people can express interest and use Slack before the schedule is complete. Do not invent dates or attendees.

Before deploying the PostHog-ready code to an existing database, apply scripts/database/07-analytics-cleanup.sql as owner, even if tracking remains disabled. Account deletion now keeps a durable external cleanup request. See docs/POSTHOG_SETUP.md for registration, activation and the maintainer cleanup runbook.

Before deploying the final-feedback release, also apply scripts/database/08-post-event-feedback.sql as owner. It preserves legacy check-ins, enables contact-only respondents and grants the runtime role access to persisted reminder choices. Comments stay in PostgreSQL. scripts/database/09-feedback-metrics.sql reports latest final responses; configure tester exclusions and record a snapshot at the analysis cutoff.

Before deploying community posting, apply `scripts/database/11-community-posting.sql` as owner after migration 08. Users can share plans with unlimited interest and optional posters; a short guided tour replaces the need to read a long manual. No extra services, registration or environment variables are required. See [community posting](docs/COMMUNITY_POSTING.md) for release steps, limits and manual checks.

Before deploying date-only event display, apply [migration 13](scripts/database/13-event-scheduled-date.sql) as the database owner. It adds the optional calendar date and fills the confirmed dates for the Garage Sale and F1 viewing. For a fresh database, run it after importing the curated events.

Before deploying the Slack account code, apply [migration 14](scripts/database/14-slack-accounts.sql) as the database owner, even if Slack connection will stay disabled. To enable it, register a Slack app with the redirect `https://ksematch.onrender.com/signin-slack` and obtain workspace approval if required. Set `Authentication__Slack__ClientId`, `Authentication__Slack__ClientSecret`, `EventFlow__SlackWorkspaceId`, and `EventFlow__SlackWorkspaceUrl` in Render. Keep the client secret in Render. Slack connection uses the OpenID identity scopes `openid` and `email`. It requests no bot permissions. Users sign in with Google and link Slack in My profile using the same verified KSE email. Check that connecting Slack on a phone returns to KSEMatch and that a linked Google account retains its posts and event history.

Before deploying event search and filters, apply [migration 15](scripts/database/15-event-categories.sql) as the database owner. It adds optional interest categories, classifies the existing curated events, and grants the runtime role permission to save the category on member posts.

Before deploying event interest emails, apply [migration 17](scripts/database/17-event-interest-emails.sql) as the database owner, even with sending disabled. Configure `Email__BrevoApiKey`, `Email__FromAddress`, and `Email__FromName` in Render. Set `Email__Enabled=true` only after testing the verified sender with a real delivery to your own KSE mailbox. Members opt in from My profile. The first join that increases the visible interested list from one person to two queues an email for the original participant if they opted in. The queue has a unique entry per recipient and event. The worker claims each entry once to avoid retrying ambiguous provider responses. A rejected or interrupted attempt can therefore result in a missed email.

To regenerate migration SQL after an intentional model change:

```powershell
dotnet tool restore
dotnet ef migrations script --idempotent --project src/KSEMatch.Infrastructure --startup-project src/KSEMatch.Web --output scripts/database/01-schema.sql
```

Tooling uses MigrationDbContextFactory and does not start the OAuth web app. KSEMATCH_MIGRATION_CONNECTION supplies an owner Npgsql connection if running database-update tooling; absent it, the design-only default is not a real deployment connection. Never use runtime credentials for migrations.

## Tests

```powershell
dotnet test KSEMatch.slnx -c Release --no-restore
dotnet test tests/KSEMatch.Application.Tests/KSEMatch.Application.Tests.csproj -c Release --no-restore
./scripts/Test-Postgres.ps1
dotnet publish src/KSEMatch.Web/KSEMatch.Web.csproj -c Release --no-restore
```

The last test script requires a DEVELOPMENT owner connection and creates its own temporary database. Ordinary tests skip that case explicitly if not configured. Simulated-provider/in-memory tests do not establish that live PostgreSQL SQL, the real Google consent screen, or the actual Slack workspace work. See the verification document before a release.

## Deploy to Render

The contents of this folder form the repository root. Use Web Service, connected GitHub repo, branch main, Docker runtime, Frankfurt, Free instance, Dockerfile ./Dockerfile, build context ., health path /healthz, no Docker Command override. Use On Commit auto-deploy in the dashboard if main is your release boundary; render.yaml deliberately keeps Blueprint auto-deploy off. Keep new work on feature branches/dev until reviewed and tested.

The image runs as a non-root .NET user on HTTP behind Render's HTTPS proxy. The app reads PORT and derives its canonical origin from RENDER_EXTERNAL_URL; arbitrary Host/forwarded headers are not trusted. Do not set a localhost public origin on Render.

Register the exact https://YOUR-SERVICE.onrender.com/signin-google redirect URI on the existing Google Web client. Configure OAuth/contact settings, then follow NEON_SETUP.md for production schema, restricted DB connection, certificate and Slack origin before enabling the event flow. Keep an existing localhost callback for development.

Render's free service can sleep and take time to wake. Configured persistent keys preserve valid sessions through process restarts; the database can also have a cold start. No always-on guarantee is implied. Docker CLI availability alone does not establish that the image has been built or run; consult verification status.

For local Docker behind your own HTTPS proxy, copy .env.example to ignored .env and use Docker Compose. Never expose its plain HTTP port directly to the public internet. Native dotnet HTTPS is the easiest local login test.

## Data portability

Standard PostgreSQL pg_dump/pg_restore preserve schema/data and internal account IDs. Use direct maintenance connections, pause writes for the final cutover, verify a restoration and reapply restricted grants. Keep dumps encrypted outside Git. For session continuity on the same hostname/environment, also preserve the encrypted key ring and separate protecting certificate. See NEON_SETUP.md for retention and restore responsibilities.
