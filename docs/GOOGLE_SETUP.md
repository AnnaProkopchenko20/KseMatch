# Google login: quick setup

You need an **OAuth client ID and client secret**, not an API key, service account, or manually generated user token. The app automatically obtains and validates the temporary user tokens during sign-in. A database is not required for login-only mode. See [Neon setup](NEON_SETUP.md) before enabling stored profiles and persistent sessions.

## 1. Create or choose a Google Cloud project

Open [Google Cloud Console](https://console.cloud.google.com/), select the project picker, and create a project such as `KSEMatch sign-in pilot` if you do not already have one. Use an account you can administer. Do not use an unrelated existing application's credentials.

Open **Google Auth Platform**. In some Console layouts it is under **APIs & Services → OAuth consent screen**. Choose **Get started** if prompted.

## 2. Configure the consent screen

- **App name:** `KSEMatch`.
- **User support email:** an address your team actually monitors.
- **Audience:** normally **External** for a project you created yourself. This does not make KSEMatch open to non-KSE accounts: the backend enforces verified KSE email and Workspace-domain membership. Choose Internal only if your project belongs to the actual KSE Workspace organization and you are permitted to use that setting. Do not choose a single-person audience when teammates must test.
- **Developer contact:** your monitored email.
- Keep the pilot in **Testing** under **Audience**. With only `openid email`, Google exempts this login flow from the usual test-user-list requirement. You do not need to maintain a list of KSE users in either Google or the backend. Workspace administrator policies still apply.
- Under **Data Access**, include only `openid` and `https://www.googleapis.com/auth/userinfo.email` (the Console may label this as email). The application requests their OIDC equivalents `openid email`. No Gmail, Contacts, Drive, or Calendar API is needed; do not enable those scopes.
- When a deployed URL is available, use its home page and `/privacy` as the app and privacy URLs where the Console accepts them. If Google requires a domain you can verify and you do not control one, keep this a testing project rather than inventing ownership or publishing prematurely.

## 3. Create the OAuth client

Open **Google Auth Platform → Clients → Create client**:

- **Application type:** **Web application**.
- **Name:** `KSEMatch web pilot`.
- **Authorized JavaScript origins:** leave empty. This backend redirects users to Google; it does not use Google's browser JavaScript SDK.
- **Authorized redirect URIs:** add these exact URLs:

```text
https://localhost:7147/signin-google
https://YOUR-ACTUAL-SERVICE.onrender.com/signin-google
```

Add the Render URI after you know the real service hostname. No wildcard, no extra trailing slash, and no `/login` instead of `/signin-google`. A wrong URI produces `redirect_uri_mismatch`.

Create the client and copy its **Client ID** (usually ending in `.apps.googleusercontent.com`) and **Client secret**. Keep the secret private; do not paste it into chat, screenshots, source files, or a Git commit. A downloaded credentials JSON is not needed by this application and should not be left in the repository.

## 4. Enter the local credentials

From the `KSEMatch` directory, use local user-secrets. Replace every placeholder:

```powershell
dotnet user-secrets set "Authentication:Google:ClientId" "YOUR_CLIENT_ID.apps.googleusercontent.com" --project src/KSEMatch.Web
dotnet user-secrets set "Authentication:Google:ClientSecret" "YOUR_CLIENT_SECRET" --project src/KSEMatch.Web
dotnet user-secrets set "Site:ContactEmail" "YOUR_MONITORED_ADDRESS@kse.org.ua" --project src/KSEMatch.Web
dotnet dev-certs https --trust
dotnet run --project src/KSEMatch.Web --launch-profile https
```

Commands entered with actual secrets may remain in your shell history. You can use your IDE's **Manage User Secrets** editor instead of putting the client secret on the command line. User-secrets are a local development convenience, not an encrypted production secret store. Do not run `dotnet user-secrets list` in shared logs/screenshots.

Open [the local application](https://localhost:7147) and sign in with your corporate KSE account. The application has no diagnostic page that exposes raw Google claims or tokens.

If a real KSE account is rejected as the wrong account despite the correct email, confirm the Workspace hosted-domain claim with the KSE administrator. Its expected value may be an organization's primary domain rather than an email alias. Configure `Authentication:Google:AllowedHostedDomains` only with confirmed KSE-managed domains; do not remove this check to make a rejection disappear.

## 5. Enter deployment settings

In Render **Environment**, set:

```text
Authentication__Google__ClientId = your client ID
Authentication__Google__ClientSecret = your client secret
Site__ContactEmail = your monitored project contact
```

No per-user email list is needed. Enter environment values without literal quote marks. Do not set a `Site__PublicOrigin` copied from `.env.example`: on Render it is derived automatically from the service's real public URL. Redeploy after changing environment settings.

For this initial pilot, the same testing client can have both local and Render callback URLs. Before a later public production release, create a separate production Google Cloud project/client and complete the relevant publishing/branding steps.

## Common issues

| Symptom | What to check |
|---|---|
| `redirect_uri_mismatch` | Exact scheme, hostname, port, path `/signin-google`, and no trailing slash in Google's registered callback |
| Login unavailable | Both client ID and secret must be supplied to the running app; restart after setting them |
| Startup rejects settings | Supply valid KSE domain settings and a real contact email along with credentials |
| Wrong KSE account message | Actual corporate account, verified email, exact email domain, and signed Workspace `hd` |
| `admin_policy_enforced`, app blocked, or administrator approval needed | KSE Workspace administrator must decide whether to permit the app; code cannot override their policy |
| Login cancelled | Retry if desired; no app session was created |
| Login fails after a deploy/cold start | In login-only mode refresh /login and retry. With database-backed keys, confirm the same database, certificate and environment name are in use |
| Local browser certificate warning | Run `dotnet dev-certs https --trust`, then reopen `https://localhost:7147` |

Keep the client ID, requested scopes (`openid email`), deployed URL, and any non-sensitive Google error code ready if asking the academic director/IT for help. They do **not** need your client secret. Database and session-certificate configuration is documented in NEON_SETUP.md.

Official documentation: [Google OIDC setup](https://developers.google.com/identity/openid-connect/openid-connect), [Google audience settings](https://support.google.com/cloud/answer/15549945?hl=en), [Workspace administrative controls](https://developers.google.com/identity/protocols/oauth2/production-readiness/overview).
