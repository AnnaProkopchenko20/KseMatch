# PostgreSQL and session setup

This is a .NET app. Do not run the Neon onboarding npm/neon.ts scaffold. Neon supplies PostgreSQL; Render still hosts the app and Google still authenticates users.

## 1. Empty projects

Create two Free PostgreSQL 17 projects in AWS Frankfurt: `ksematch-dev` and `ksematch-prod`. Use each project's existing `production` database branch and `neondb` database. Neon branches are independent of Git branches. Do not enable Neon Auth, Data API, Functions, or Object Storage for this app.

On the current console, expand **Postgres database** in the left sidebar, then choose **SQL Editor**. Confirm the selected project/database:

```sql
SELECT current_database(), current_user, version();
```

Verify the project names in the console before applying SQL. Project and branch IDs are not connection strings or passwords.

## 2. Apply schema and grants

Review and run these files in order in the SQL Editor of **each intended project**:

1. `scripts/database/01-schema.sql`: generated idempotent EF migration SQL.
2. `scripts/database/02-runtime-role.sql`: creates restricted `ksematch_app` and grants only required access.
3. Optional `scripts/database/03-events-from-forms.sql`: imports and publishes the ten source announcements, leaving unknown times NULL. It preserves existing text/dates and cancels no events, but explicitly republishes non-cancelled source IDs on rerun. The dated seminar is already past.

**Existing databases created with the initial migration:** apply `scripts/database/05-optional-event-details.sql` first, then run the updated `03-events-from-forms.sql`. This removes the old complete-schedule rule and records the new EF migration; it does not recreate tables or remove data. The full 01-schema.sql already includes this migration for fresh databases.

Do not manually create application tables separately. Future schema changes must also be migrations. The running web app never performs migrations and should not receive owner credentials.

For an existing deployment updated through final feedback (migration 08), run `scripts/database/11-community-posting.sql` before deploying self-posting. It adds creator ownership, poster storage and tour preferences, and includes runtime grants/policies protecting curated rows. No extra service or environment variable is needed. See `docs/COMMUNITY_POSTING.md`.

For a newly created runtime role, the grants script assigns an unreported random bootstrap password. Under **Postgres database > Roles**, find the existing SQL-created `ksematch_app` and reset its password, saving the generated value privately. Do **not** use Add role: dashboard-created roles have broad Neon privileges. Rerunning the grants script preserves existing passwords.

**If an earlier version of the script created the role without a password**, Neon may report `cannot update password for role without password`. In that project's SQL Editor, select the owner role (`neondb_owner`) and run this once, then retry **Roles > ksematch_app > Reset password**:

```sql
DO $$
BEGIN
    EXECUTE format('ALTER ROLE ksematch_app WITH PASSWORD %L',
        replace(gen_random_uuid()::text || gen_random_uuid()::text, '-', ''));
END $$;
```

This recovery block replaces the role's password with an unreported random value; the subsequent Console reset provides the password to save and use. Run it separately in dev and prod, only when recovering this setup error. It preserves the role and its grants. Existing application credentials, if already configured, must be updated after a password change. Do not rerun the schema or recreate the role for this error.

Runtime access: read published event data, read/write account/participation data, and read/insert encrypted Data Protection keys. No schema changes, event editing, key deletion, or migration-history changes. Backend authorisation remains essential; SQL credentials are not distributed to users.

## 3. Copy application and maintenance connections

Click **Connect**. Select `neondb`, the intended branch and **ksematch_app**. Enable pooling. Use Npgsql's semicolon connection-string format, not a raw PostgreSQL URL:

```text
Host=YOUR-POOLED-HOST;Port=5432;Database=neondb;Username=ksematch_app;Password=YOUR-PASSWORD;SSL Mode=VerifyFull;Maximum Pool Size=10;Minimum Pool Size=0;Timeout=20;Command Timeout=30
```

The runtime uses validated TLS and disables Npgsql GSSAPI probing automatically, avoiding missing Kerberos-library noise in the Linux container. This does not disable TLS. Use the exact hostname from Neon. Keep passwords and complete connection strings out of Git and chat. Quote/escape a password containing semicolons or quotes using Npgsql connection-string rules. Do not add Trust Server Certificate or downgrade SSL validation.

Separately save an owner connection with pooling OFF for migrations/backups. This is not the Render runtime connection. The optional PostgreSQL integration test uses a development owner connection to create its own temporary database.

## 4. Create independent session certificates

Run from the repository root in **PowerShell 7.4+ (`pwsh`)**, using a private folder outside the repo. The helper uses modern .NET certificate APIs; Windows PowerShell 5.1 is not supported.

```powershell
./scripts/New-SessionCertificate.ps1 -OutputDirectory "$env:LOCALAPPDATA\KSEMatch\dev-secrets"
./scripts/New-SessionCertificate.ps1 -OutputDirectory "$env:LOCALAPPDATA\KSEMatch\prod-secrets"
```

Each prompts for a password and writes a public certificate PEM, a password-encrypted private-key PEM, and base64 versions of both. Save the encrypted private key and password securely, together with the certificate. PEM import uses the standard .NET API without persisting a Windows key-store entry. The certificate is separate from HTTPS/dev-certs and needs no public certificate authority. Do not regenerate it on each deploy. Retain old protecting certificates when planning rotation; deleting them can make the stored key ring unreadable.

## 5. Local configuration

Use the existing Web project's **Manage User Secrets** support in your IDE to add these values alongside the existing Google settings. Do not replace the whole secrets file or put secrets in appsettings.json:

```json
{
  "ConnectionStrings:KSEMatch": "DEVELOPMENT restricted Npgsql connection",
  "DataProtection:CertificatePemBase64": "contents of DEVELOPMENT .crt.pem.base64",
  "DataProtection:PrivateKeyPemBase64": "contents of DEVELOPMENT .key.pem.base64",
  "DataProtection:CertificatePassword": "development certificate password",
  "EventFlow:SlackWorkspaceUrl": "https://ACTUAL-KSE-WORKSPACE.slack.com"
}
```

Use the actual Slack workspace URL. On desktop, click the workspace name in Slack; its URL appears beneath it. Users supply their own member ID via Profile > More > Copy member ID. Profile links are constructed from these values. Slack ownership is self-reported, not verified by Google.

Missing Slack configuration blocks profile publication, not database setup. Missing/invalid certificate or insecure configured DB connection prevents startup; there is no silent production key fallback. Leaving the database connection entirely absent preserves the login-only mode, with temporary keys and no event storage.

```powershell
dotnet restore KSEMatch.slnx --configfile NuGet.Config
dotnet test KSEMatch.slnx -c Release --no-restore
dotnet run --project src/KSEMatch.Web --launch-profile https
```

## 6. Render configuration

Apply the production migration/grants first. Add these Environment variables to the existing Render service and redeploy after merging the reviewed release into main:

| Variable | Value |
|---|---|
| `ConnectionStrings__KSEMatch` | Production **restricted**, pooled Npgsql connection |
| `DataProtection__CertificatePemBase64` | Production .crt.pem.base64 contents |
| `DataProtection__PrivateKeyPemBase64` | Production .key.pem.base64 contents |
| `DataProtection__CertificatePassword` | Production certificate password |
| `EventFlow__SlackWorkspaceUrl` | Confirmed KSE Slack workspace origin |

Keep existing Google credentials, contact email and callback configuration. Keep `ASPNETCORE_ENVIRONMENT=Production` stable; the environment name separates key-ring purposes. `Site__PublicOrigin` is still derived from Render unless a custom domain is configured.

The initial switch away from old memory-only keys signs existing users out once. Subsequent restarts should preserve valid sessions. Normal cookies expire after 12 hours; Remember this device persists for seven days with no sliding renewal. Sign out all devices increments the account's session version. Revoking Google access does not instantly revoke an existing app session.

## 7. Curate events

The source export and six extracted images are documented in `docs/EVENT_SOURCES.md`. Drafts stay out of member pages, but publication does not require a complete schedule. Leave unknown timestamps NULL and unknown text fields empty. The following example shows how to add confirmed details later; do not copy its dates as real data:

```sql
-- Replace the ID and confirmed values; do not use invented dates.
UPDATE ksematch."Events"
SET "StartsAt" = TIMESTAMPTZ '2026-12-06 18:00:00+02',
    "EndsAt" = TIMESTAMPTZ '2026-12-06 20:00:00+02',
    "Location" = 'REPLACE WITH CONFIRMED VENUE',
    "SourceUrl" = 'https://REPLACE-WITH-OFFICIAL-SOURCE',
    "IsPublished" = true
WHERE "Id" = 'REPLACE-WITH-EVENT-UUID';
```

The timestamps above illustrate syntax only. Keep the JSON/SQL source record IDs stable. Undated events remain in Upcoming, after dated events. Without an end time, a known start moves an event to Past at that start; new interests close then. Slack handoffs remain available to published interested members until a known end or cancellation. Attendance reporting requires a known end or explicitly confirmed completion; contact/agreement can be reported earlier. To cancel an event, set IsCancelled=true; members can still withdraw. Publishing does not mean official organiser registration. Curated rows have CreatorId NULL; maintain them as the database owner. Members can separately publish their own unlimited-interest plans and posters from Post a plan.

## 8. Verification, backup and retention

Follow `docs/BASIC_EVENT_FLOW_TESTING.md`. Run `scripts/Test-Postgres.ps1` with a development owner connection; it creates and drops a uniquely named temporary database, never uses existing application tables. It is skipped by ordinary tests unless explicitly configured.

Export using standard pg_dump (custom format), a direct owner connection and a compatible client version. Restore into a separate empty database with pg_restore and verify counts/relationships. Keep exports encrypted and outside Git. Passwords should come from a protected PostgreSQL password file or a masked prompt, not a literal command saved in shell history. Reapply restricted-role grants on the destination. Preserve internal IDs; changing the website hostname can still require sign-in once.

No automatic backup or trial-end purge scheduler is implemented. A maintainer must record the trial end date, purge identifiable rows within 30 days afterwards, and expire personal-data backups by the same deadline. Delete Users (cascades interests, check-ins and linked usage); do not delete DataProtectionKeys as a privacy purge. Retain only suitable aggregate assignment results, and reapply post-backup deletion requests after restoring an older backup.

Monitor Neon's free compute/storage/transfer usage, including poster bytes stored in PostgreSQL. Account deletion now also cascades owned posts, posters and other members' attached participation records. Keep scale-to-zero; `/healthz` does not query the DB. Real user writes and signed-in account checks can wake it. The app is not an always-on service guarantee.
