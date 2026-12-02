# Basic event flow: acceptance and release checks

## Automated checks

```powershell
dotnet restore KSEMatch.slnx --configfile NuGet.Config
dotnet test KSEMatch.slnx -c Release --no-restore
dotnet publish src/KSEMatch.Web/KSEMatch.Web.csproj -c Release --no-restore
```

Application tests contain no ASP.NET or EF dependencies. Business cases cover profiles, Slack ID/origin validation, publication, upcoming-event eligibility, idempotent interest, withdrawal after cancellation, contact attempts, check-in dates and unknown outcomes.

HTTP tests use the real Google OIDC/cookie/antiforgery pipeline with a test-only signed identity provider. Event-flow HTTP tests use a test-only memory store for user/ownership and rendering boundaries. The encrypted key repository restart test uses EF InMemory; it proves cookie/key protection and host continuity, not PostgreSQL SQL/transaction behaviour. All test identities and providers are confined to tests; the deployable app contains no sign-in bypass.

Run the separate real PostgreSQL test against a **development owner connection**:

```powershell
./scripts/Test-Postgres.ps1
```

It prompts without echoing the connection string, creates a uniquely named temporary database, applies migrations twice, checks identity provisioning and concurrent-interest deduplication, persists/restores encrypted keys, checks event summaries/check-ins, and verifies cascading deletion. It drops only its own generated database afterwards. The normal suite explicitly skips this case when KSEMATCH_TEST_POSTGRES is absent. A skipped case is not evidence that PostgreSQL has been verified.

## Manual acceptance

Use two KSE accounts in separate browser profiles; use personal Gmail for rejection. Use fabricated profiles in development first, then real accounts only with the privacy notice in place.

| Check | Expected result |
|---|---|
| Signed-out /events, /profile, /people/... | Redirect to login; no profile data |
| Personal Google account | Rejected by domain/Workspace policy |
| KSE login | Private account page; email visible only there |
| Save name + Slack member ID, publication unchecked | Profile stays hidden; cannot join an event |
| Publish profile | Explicit explanation of KSE-only visibility; preview opens correct workspace/profile |
| Invalid ID / URL in member-ID field | Validation message; nothing saved |
| Published event with no start/end/location/description | Visible without a profile; confirmation hints and readable fallbacks; a published user can join/contact |
| Known start without end | Join before start; moves to Past at start; attendance remains unavailable until end is confirmed |
| Join upcoming event twice | One interest; one initial joined action |
| Join same event with second account | Both appear in companion list |
| Follow person profile; Open Slack | Only chosen name/contact shown; correct Slack destination; no message sent automatically |
| Contact target withdrawn/hidden/disabled | Handoff rejected; stale list does not expose a new destination |
| Save another userId in forged form fields | Cannot edit the other user; actor always comes from session |
| Withdraw / hide profile | Removed from appropriate interested lists |
| Event cancelled or started | No new interests; withdrawal remains possible |
| Check in before end | Contact/agreement can be saved; attendance unavailable |
| Event ended; agreement=yes, attendance=no | Accepted (for example, companion cancelled) |
| Unanswered outcomes | Stored as unknown, never silently false |
| Ordinary login | No persistent cookie expiry; ticket max 12 hours |
| Remember this device | Persistent cookie max seven days, no sliding renewal |
| Restart/redeploy with same DB/certificate/environment | Session and an unchanged open form remain valid |
| Wrong/missing certificate | Clear startup failure; do not delete keys or generate a replacement |
| Sign out this browser | This browser loses access; Google stays signed in |
| Sign out all devices | Other existing app sessions rejected on their next request |
| Delete with wrong confirmation | No deletion |
| Confirm account deletion | Profile, interests, check-ins and linked usage removed; other sessions rejected |
| Database unreachable | Failure/retry response; never false success or a misleading empty list |
| /healthz during DB outage | Liveness response independent of database queries |
| Event card blank space / keyboard Enter | Native card link opens the event; date/time and full venue remain readable before opening |
| Render startup with TLS database configuration | No GSSAPI/Kerberos probe; VerifyFull remains enforced |
| 320px, 390px, 768px, 1440px | Readable forms/cards; no horizontal overflow |

Google/KSE access changes are not pushed instantly into an existing app session. Account disable/revocation in our database is separate. A website hostname change can require sign-in once even when the database is preserved.

## Event-source review

Review docs/EVENT_SOURCES.md and docs/events-from-forms.json. Published events can have missing years/times/venues/source links; leave unknown timestamps NULL and display confirmation hints. Add confirmed details when available. The imported seminar already belongs in past events. Do not invent future event dates or create fake public attendees to make a demo look active. Event images are low-resolution originals extracted from the supplied Forms export; readable details are repeated as normal text.

## Measurement review

Run scripts/database/04-metrics.sql as an authorised maintainer. Counts are signed-in server requests and accepted writes, not proof someone read content. Contact_attempt is a proxy, not a sent Slack message. First-contact dates and outcomes are self-reported; seven-day calculations have Kyiv calendar-day precision. Report eligible cohort size, response coverage and unknown outcomes alongside percentages. No anonymous acquisition/unique-visitor measurement or third-party analytics integration is included.

## Backup and retention rehearsal

Export development data with pg_dump using a direct connection. Restore into a different empty database and verify profile/interest/check-in counts and relationships. Do not test destructive restore against live data. Store real exports encrypted outside Git. For a move, pause writes for final export/cutover, reapply runtime grants, switch the secret and verify before reopening writes. Keep the session certificate separately backed up if retaining sessions on the same app hostname/environment.

Record the real-user trial's end date. A maintainer must perform the promised personal-data purge within 30 days and expire personal-data backups by that deadline. Do not purge the key ring along with user records. Deletions after a backup must be reapplied if it is restored. There is no automatic purge scheduler in this release.

## Release

Finish the real PostgreSQL check, live Google check, Slack preview, and two-account acceptance before merging dev into main. Render deploys main. Record the commit/deployment and results; a successful build alone does not establish correct live credentials or provider policy.
