# Release: optional event details and readable discovery

This is the current follow-up to the basic-event-flow release already on main. It includes the previously uncommitted optional-date work, the light KSE Hub-inspired event layout, the whole-card link, the targeted description cleanup, and the Npgsql Linux startup fix.

## 1. Apply database changes

Use the SQL Editor as neondb_owner in the intended dev/prod project. Passwords and certificate values do not change.

If the optional-details migration was not applied yet, copy/run:

```powershell
Get-Content .\scripts\database\05-optional-event-details.sql -Raw -Encoding UTF8 | Set-Clipboard
```

It removes the old complete-schedule CHECK and records the new EF migration. Rerunning is safe. The initial migration is not rewritten, and existing rows are retained. Use this generated migration SQL rather than manually dropping a constraint without updating EF history.

To import/publish the Forms announcements, copy/run:

```powershell
Get-Content .\scripts\database\03-events-from-forms.sql -Raw -Encoding UTF8 | Set-Clipboard
```

This is data-only. It preserves existing text/dates and explicitly republishes non-cancelled source IDs, including earlier drafts. Do not rerun it if you intend to keep one of those source events hidden.

For the seminar description already stored in Neon, copy/run:

```powershell
Get-Content .\scripts\database\06-event-copy-cleanup.sql -Raw -Encoding UTF8 | Set-Clipboard
```

This data-only patch removes exactly the requested trailing sentence from the fixed seminar ID. It preserves other manual edits, dates and other events. New inserts already use the cleaned source description.

## 2. Record five focused commits

Starting state: main, with only this follow-up's modifications and nothing already staged. Run one command at a time and stop if one fails. These commands do not rewrite history.

```powershell
git switch -c feature/event-discovery-polish dev

git add src/KSEMatch.Application src/KSEMatch.Infrastructure/Persistence tests/KSEMatch.Application.Tests tests/TestSupport tests/KSEMatch.Web.IntegrationTests/PostgresPersistenceTests.cs scripts/database/01-schema.sql scripts/database/05-optional-event-details.sql
git commit -m "feat(events): support published events with incomplete schedules"

git add src/KSEMatch.Web tests/KSEMatch.Web.IntegrationTests/EventFlowHttpTests.cs
git commit -m "feat(ui): make event discovery scannable and cards fully clickable"

git add scripts/database/03-events-from-forms.sql scripts/database/06-event-copy-cleanup.sql docs/events-from-forms.json
git commit -m "fix(content): remove seminar editorial copy and publish source events"

git add src/KSEMatch.Infrastructure/DependencyInjection.cs tests/KSEMatch.Web.IntegrationTests/KeyRingSafetyTests.cs
git commit -m "fix(database): skip Kerberos probing for validated TLS connections"

git add README.md docs
git commit -m "docs: record design options verification and release steps"

git status --short
git log -5 --oneline
git push -u origin feature/event-discovery-polish
```

git status must be clean before promotion. The screenshots in docs/design are local test fixtures, not live-user records.

## 3. Promote feature to dev, then main

```powershell
git fetch origin
git switch dev
git pull --ff-only origin dev
git merge --no-ff feature/event-discovery-polish -m "merge: integrate event discovery improvements"
git push origin dev

git switch main
git pull --ff-only origin main
git merge --no-ff dev -m "release: publish readable event discovery"
git push origin main
git rev-parse --short HEAD
```

Use Render **Manual Deploy > Deploy latest commit** and confirm it builds that main revision. Keep existing production Google, Neon, certificate and Slack settings. The runtime now automatically sets GSS Encryption Mode=Disable while still requiring SSL Mode=VerifyFull, so this fix does not need new secrets or a Docker package installation.

The message about libgssapi_krb5.so.2 matches Npgsql 10's default optional GSSAPI/Kerberos probe. Npgsql documents that it handles the missing-library case and falls back; explicitly disabling the unused probe removes the source of that message. See the [official Npgsql security documentation](https://www.npgsql.org/doc/security.html#gss-session-encryption-gss-api). TLS server validation remains required and is asserted against the actual configured EF connection in the existing infrastructure configuration test.

## 4. Verify on Render

- Open /healthz and sign in with KSE Google.
- Open Events without a published profile; cards show clear When/Where, including unknown-value labels.
- Click an empty part of a card, and test keyboard Enter. Both open the same event.
- Confirm the venue is readable in full on desktop and a phone.
- Check the detail page's separate When, Where and About this event sections.
- Confirm the removed seminar sentence is gone after the SQL cleanup.
- Publish your profile and join an undated event; verify a second willing tester can appear and open Slack.
- Check a fresh startup's logs for the absence of the Kerberos probe message. Do not change SSL Mode to suppress errors.
- Preserve the existing production certificate; verify a restart retains a remembered session.

Local evidence: 105 runnable tests passed (59 Application, 46 Web/authentication/crypto); Release publish succeeded; 42 authenticated plus 9 signed-out page/viewport checks and blank-area/keyboard card navigation passed. The separate real PostgreSQL case remains skipped without a development owner connection. The native Linux/Render startup fix has not been verified in a live redeployment here; confirm the log after deploying.
