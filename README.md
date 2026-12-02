# KSEMatch — Google sign-in proof of concept

A .NET 10 Razor Pages application with the team's white/blue landing-page design, real Google OpenID Connect sign-in, a private confirmation page, and local sign-out. Responsive layouts work without JavaScript, external fonts, trackers, or a database.

**Current scope:** description → Google login → KSE account checks → private account confirmation → sign out. Event browsing, profiles, matching, and calendars are deliberately not implemented. There is no sample-account login or production authentication bypass.

## Project structure

The app uses three projects and one deployment. Business decisions are separate from HTTP handling and provider integration.

| Project | Responsibility and dependencies |
|---|---|
| `src/KSEMatch.Application` | Plain identity model, typed access result, KSE eligibility settings, and one `IAccountAccessService` implementation. No package, ASP.NET, or Infrastructure dependency. |
| `src/KSEMatch.Infrastructure` | Google OIDC configuration/events, claim mapping, cookie events, and in-memory Data Protection keys. References Application. |
| `src/KSEMatch.Web` | Razor pages, public-origin and security-header middleware, options validation, and startup composition. References Application and Infrastructure; registration connects implementations to interfaces. |
| `tests/KSEMatch.Application.Tests` | Business unit tests using plain models. References Application only. |
| `tests/KSEMatch.Web.IntegrationTests` | Actual authentication/HTTP pipeline tested with a simulated signed provider. References Web. |

`Program.cs` only registers layers, configures hosting, builds the app, and runs the HTTP pipeline. `ClaimsPrincipal`, OAuth client secrets, cookies, and redirect paths stay outside Application. No unused database, generic repository, mediator, or extra service deployment is introduced. Future persistence implementations belong in Infrastructure when a feature actually needs them.

The existing Web project path, `UserSecretsId`, local port, environment-variable names, and `/signin-google` callback are preserved. The refactor needs no new Google Console configuration or re-entry of local secrets.

## Start locally

Requirements: .NET 10 SDK. From this `KSEMatch` directory:

```powershell
dotnet restore src/KSEMatch.Web/KSEMatch.Web.csproj --configfile NuGet.Config
dotnet dev-certs https --trust
dotnet run --project src/KSEMatch.Web --launch-profile https
```

Open **https://localhost:7147**. The public pages work before credentials are configured; they clearly say sign-in is not available. Do not change the local URL to HTTP: authentication cookies are deliberately HTTPS-only.

To enable real sign-in, follow [the Google setup guide](docs/GOOGLE_SETUP.md). This is the only external authentication setup required. No database or paid Google API is needed for this flow.

## Configuration

ASP.NET Core uses `:` in local configuration keys and `__` in environment-variable names. Keep credentials in `dotnet user-secrets` for development and Render's secret environment settings for deployment.

| Environment variable | Purpose |
|---|---|
| `Authentication__Google__ClientId` | Google **Web application** OAuth client ID |
| `Authentication__Google__ClientSecret` | Matching OAuth client secret |
| `Authentication__Google__AllowedEmailDomain` | Exact email domain; default `kse.org.ua` |
| `Authentication__Google__AllowedHostedDomains` | Comma-separated accepted signed `hd` claims; default `kse.org.ua` |
| `Site__ContactEmail` | Real project contact displayed in privacy notice; required before enabling login |
| `Site__PublicOrigin` | Public HTTPS origin, no path/query; local default `https://localhost:7147` |
| `PORT` | Optional HTTP port supplied by the host |

On Render the app derives its public origin from `RENDER_EXTERNAL_URL` automatically. For a custom domain, explicitly set `Site__PublicOrigin` and register the new exact callback URL in Google. Any verified account in the permitted KSE email and Workspace domains can sign in. Configuration fails at startup when login is enabled without domain settings or a contact email. Restart/redeploy after changing settings.

## Deploy to Render

The `KSEMatch` folder is the **repository root** expected by `Dockerfile` and `render.yaml`. Put its contents into your own repository; do not upload the parent coursework folder. Review `.gitignore` before committing. This project does not create or push a repository automatically.

1. In Render choose **New → Web Service**, connect your repository, and choose **Docker**. Dockerfile path: `./Dockerfile`; build context: `.`. If keeping this as a subfolder in a larger repository, use root directory `KSEMatch` instead.
2. Choose the **Free** instance and Frankfurt region. Health-check path: `/healthz`. Leave the Docker command unset. Render's port is read automatically; no database/disk is required.
3. For an initial public-page-only deployment, credentials may be absent. Visit `/privacy` to review the notice. Copy the actual `https://...onrender.com` URL.
4. Register `https://YOUR-ACTUAL-SERVICE.onrender.com/signin-google` under Google's **Authorized redirect URIs**. Use `/signin-google`, not `/login` or `/account`.
5. Add the OAuth client ID, client secret, and contact email as the environment variables listed above. Enter values without surrounding quotes. Keep `Site__PublicOrigin` unset unless using a custom domain.
6. Redeploy. Test sign-in and sign-out with your account, then a teammate's account. Do not announce the application as working Google login until these live tests pass.

Alternatively use **New → Blueprint** with `render.yaml`; it prompts for the credentials and email settings. No paid resources are declared. The initial Blueprint deployment needs the credentials; the manual web-service path is easier if you want to obtain the hostname first.

Render terminates TLS in front of the container. The app uses the explicitly configured public origin to create Google callbacks instead of trusting arbitrary forwarded headers. Requests for other hostnames are rejected. `/healthz` is intentionally a non-sensitive plain-text liveness check independent of Google.

Free Render services sleep after inactivity, so the first page can take around a minute to load. A restart invalidates all app sessions, and an interrupted login may need to be retried. Keep a single instance: the deliberate in-memory encryption keys are not shared across replicas.

## Docker

```powershell
docker build -t ksematch-login .
docker run --rm -p 127.0.0.1:8080:8080 --env-file .env ksematch-login
```

For that command, copy `.env.example` to `.env` and enter your settings. The image listens on **HTTP 8080 behind an HTTPS proxy** and runs as the built-in non-root .NET application user. Do not expose its HTTP port directly to the public internet. Use the native .NET HTTPS launch for the easiest local Google-login test. Docker Compose is provided for running behind your own TLS proxy; it is not a local HTTPS server by itself.

## Local restart and antiforgery messages

This prototype keeps its Data Protection keys in process memory. After restarting it, a browser may still send an antiforgery cookie encrypted by the previous process. ASP.NET Core logs that the old key was not found, then replaces the cookie when it renders a fresh form. Open or refresh `https://localhost:7147/login` and sign in again. An old form submitted without refreshing is rejected with HTTP 400 and a link to a fresh sign-in page; it is never replayed automatically.

The `No XML encryptor configured` warning comes from the key-management component. Here its repository is `ProcessKeyRepository`, which stores keys only in RAM; no unencrypted key file is written by this app. Restarting still signs everyone out. Persistent, protected key storage is a future deployment improvement, independent of having a database.

Neither message means you need to restore packages or trust the development HTTPS certificate again. If the missing-key error repeats after refreshing without another app restart, that needs investigation rather than repeated cookie clearing.

## Verification

```powershell
dotnet restore KSEMatch.slnx --configfile NuGet.Config
dotnet test KSEMatch.slnx -c Release --no-restore
dotnet publish src/KSEMatch.Web/KSEMatch.Web.csproj -c Release --no-restore
```

To run only the business-rule unit tests:

```powershell
dotnet test tests/KSEMatch.Application.Tests/KSEMatch.Application.Tests.csproj -c Release --no-restore
```

`KseAccountAccessServiceTests` covers business rules for any KSE member: verified identity, exact email/Workspace domain matching, lookalike domains, missing identity/configuration, and confirmed Workspace primary-domain aliases. These tests call the real service directly with plain identity models. They use no repositories, mocks, HTTP server, Google connection, or ASP.NET packages. This is the current app's business logic; event participation, matching, and analytics rules will need their own tests when those features are implemented.

The integration cases exercise the actual ASP.NET Core OIDC and cookie handlers with a simulated, RSA-signed Google token endpoint confined to the **integration test project**. They cover token signature/issuer/audience/expiry/nonce, missing or malformed verification claims, PKCE/scopes/callback, cancellation, CSRF/state, session expiry, sign-out, restart invalidation, public/private access, and invalid startup configuration. These do not substitute for testing Google's actual consent screen or KSE's Workspace policy.

```powershell
dotnet test tests/KSEMatch.Web.IntegrationTests/KSEMatch.Web.IntegrationTests.csproj -c Release --no-restore
```

The optional `scripts/check-layout.cjs` uses Playwright installed in your environment to check desktop and mobile pages without credentials. Set `NODE_PATH` if Playwright is not installed in the usual module search path. See [the release checklist](docs/VERIFICATION.md) for actual verification and remaining manual checks.

## Identity, data, and security

- Google is the only identity authority. Code flow uses PKCE, state/correlation, nonce, and standard token validation. The backend checks verified email, exact email domain, and signed Workspace `hd` before issuing a cookie.
- Only `sub`, `email`, `email_verified`, and `hd` are retained in the encrypted application session cookie. Google tokens are not saved. KSE eligibility is rechecked when the session cookie is used.
- Session cookies are `Secure`, `HttpOnly`, host-only, and `SameSite=Lax`; sessions have a one-hour maximum and do not slide. Login and logout forms require antiforgery tokens. Sign-out clears only this application's session, not Google's.
- Ephemeral Data Protection keys mean no persistence or key files are required. Every process restart invalidates all existing cookies; mid-login restarts also require retrying. This is a deliberate proof-of-concept limitation, not a production session design.
- No API exposes a user directory. No identity data is written to app storage. Application logging suppresses request URLs and authentication diagnostics to avoid recording callback query strings, tokens, or emails. Hosting and Google may maintain their own operational records.
- A fixed public HTTPS origin prevents Host/forwarded-header manipulation of callback URLs. There are no user-supplied return URLs. Pages use CSP, no-store responses, escaped Razor output, and no third-party scripts/assets.
- A valid KSE Google account demonstrates account control, not current enrolment or safe behaviour.

For the next phase, a database can store consented profiles and event participation keyed to Google's stable `sub`. No database migration is needed for this prototype. The planned data model, access rules, retention, and session-key persistence should be decided before collecting that information.

## Design assets

The visual reference is the team's supplied `r1-landing.png`, `r5-signin-modal.png`, and `r2-final-mobile.png`. `community.jpg` extracts the hero photograph already present in the supplied landing design; no external image request is made. Confirm rights to that source image before a broader public launch. The Google mark follows Google's standard multicolour asset. System fonts are used so the site never sends visitor requests to a font provider.

## Official references

- [Google OpenID Connect](https://developers.google.com/identity/openid-connect/openid-connect)
- [Google audience and testing settings](https://support.google.com/cloud/answer/15549945?hl=en)
- [ASP.NET Core OIDC authentication](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-oidc-web-authentication?view=aspnetcore-10.0)
- [Docker on Render](https://render.com/docs/docker)
- [Render free-service limitations](https://render.com/docs/free)
