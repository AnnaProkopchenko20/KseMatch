# Release the basic event flow to Render

This releases the implemented event flow and backend measurement. Guided profile completion with an event return link, a measurement dashboard, and Google Analytics remain future work. Browsing needs no published profile; joining does.

## 1. Production configuration

Use the existing Render service and production Neon project. The owner has already applied the initial schema and restricted-role grants in dev/prod; password recovery does not require reapplying the schema.

In Render, select the existing service, open Environment, and add the following. Keep the existing Google and support settings. Keep ASPNETCORE_ENVIRONMENT=Production. Use **Save only** so configuration and the new code go live together. Under Settings, ensure the deployed branch is main and Auto-Deploy is Off while preparing this release.

| Key | Value |
|---|---|
| ConnectionStrings__KSEMatch | Production Npgsql connection; ksematch_app role; pooled host; SSL Mode=VerifyFull |
| DataProtection__CertificatePemBase64 | Entire production ksematch-session.crt.pem.base64 file |
| DataProtection__PrivateKeyPemBase64 | Entire production ksematch-session.key.pem.base64 file |
| DataProtection__CertificatePassword | Password chosen for the production certificate |
| EventFlow__SlackWorkspaceUrl | Confirmed https://WORKSPACE.slack.com origin |
| EventFlow__SlackWorkspaceId | Optional real KSE workspace ID beginning with T; enables the explicit Open in Slack app link |

Connection format (replace placeholders privately):

```text
Host=PRODUCTION-POOLED-HOST;Port=5432;Database=neondb;Username=ksematch_app;Password=PRODUCTION-PASSWORD;SSL Mode=VerifyFull;Maximum Pool Size=10;Minimum Pool Size=0;Timeout=20;Command Timeout=30
```

These commands copy each production file's contents to the clipboard. Run one, paste it into its Render value field, then run the other. Do not paste the values into chat or source files.

```powershell
Get-Content "$env:LOCALAPPDATA\KSEMatch\prod-secrets\ksematch-session.crt.pem.base64" -Raw | Set-Clipboard
Get-Content "$env:LOCALAPPDATA\KSEMatch\prod-secrets\ksematch-session.key.pem.base64" -Raw | Set-Clipboard
```

## 2. Commit the feature

Run from the repository root, one command at a time. Stop if a command fails. These commands preserve the existing login baseline and create five focused commits. They do not rewrite existing history. Review staged files with git diff --cached before each commit if you made other edits.

```powershell
git switch feature/basic-event-flow

git add src/KSEMatch.Application
git commit -m "feat(application): add profile participation and check-in rules"

git add src/KSEMatch.Infrastructure/Persistence src/KSEMatch.Infrastructure/Configuration/DatabaseSettings.cs src/KSEMatch.Infrastructure/Security/DatabaseKeyRepository.cs src/KSEMatch.Infrastructure/Security/KeyRingValidationService.cs src/KSEMatch.Infrastructure/KSEMatch.Infrastructure.csproj
git commit -m "feat(infrastructure): persist event flow and encrypted session keys"

git add src/KSEMatch.Infrastructure/Authentication src/KSEMatch.Infrastructure/DependencyInjection.cs src/KSEMatch.Web
git commit -m "feat(web): add event pages profiles and persistent account sessions"

git add tests
git commit -m "test: cover event rules authentication and session persistence"

git add .config .dockerignore .env.example .gitignore render.yaml scripts README.md docs
git commit -m "chore(release): document and configure Neon and Render deployment"

git status --short
git log -5 --oneline
git push -u origin feature/basic-event-flow
```

The five commits are an ordered feature series. The final complete feature is the tested release candidate. Keep source and tests together when merging; do not cherry-pick isolated intermediate commits into production.

## 3. Promote through dev to main

Run only after the complete feature is committed and git status is clean. Stop on any failed command or merge conflict; do not force push.

```powershell
git fetch origin
git switch dev
git pull --ff-only origin dev
git merge --no-ff feature/basic-event-flow -m "merge: integrate basic event flow"
git push origin dev

git switch main
git pull --ff-only origin main
git merge --no-ff dev -m "release: deploy basic event flow"
git push origin main
git rev-parse --short HEAD
```

In Render choose **Manual Deploy > Deploy latest commit**. Confirm it builds the main revision printed above. A Restart or Save and deploy of the old build does not incorporate the new source. Wait for the deployment to show Live; inspect build/startup logs if it fails.

## 4. Check the actual deployment

1. Open /healthz: expect healthy. This checks liveness, not PostgreSQL query behavior.
2. Sign in with a KSE account; open Events without completing a profile.
3. Save the chosen name and your own Slack member ID; verify the preview points to the correct workspace/account. Reload the page and confirm persistence.
4. Open an event, then inspect production UsageEvents with scripts/database/04-metrics.sql. Page-request records should appear under the real account's internal ID.
5. With a future or undated published event and a second willing KSE tester, join, check both interested profiles, open Slack, and withdraw. Do not infer successful messaging from the click alone.
6. Sign in with Remember this device, keep a profile form open, then use Render Manual Deploy > Restart service. Confirm the session and that unchanged form still work with the same database/certificate.
7. Check on a phone. Confirm personal Gmail is rejected and signed-out event/profile pages do not expose member data.

For the optional-detail update, apply 05-optional-event-details.sql as owner, then run 03-events-from-forms.sql in the intended project. The population script publishes all non-cancelled source IDs and leaves nine unknown schedules NULL. They appear with confirmation hints; the dated seminar appears in Past. Do not invent dates.

The automated suite passed 104 tests; the separate real PostgreSQL integration case remains unrun until its development owner connection is supplied via scripts/Test-Postgres.ps1. Do not count the skipped case as passed.

After live checks pass, record the deployed main revision and results. An optional annotated release tag can then mark the verified production baseline.
