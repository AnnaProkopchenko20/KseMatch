# Verification and release checklist

## Completed for this delivery

- .NET Release build succeeded with zero compiler warnings/errors.
- **52 automated tests passed: 26 Application unit cases and 26 Web integration cases.** Business tests call `KseAccountAccessService` using plain identity models in a project referencing only Application. Integration tests exercise real ASP.NET Core OIDC/cookie handlers with a simulated, RSA-signed provider: new KSE accounts, PKCE, scopes, callback, sessions, invalid signature/issuer/audience/nonce, expired tokens, missing/malformed verification claims, cancellation, state/CSRF, sign-out, session expiry, restart invalidation, host checks, and public/private boundaries. Four startup cases verify that insecure origins, origins containing paths, missing contact information, and missing Workspace settings are rejected.
- Restart regression tests confirm that loading `/login` with a previous process's antiforgery cookie issues a replacement and permits a valid login. Submitting the old form returns HTTP 400 with refresh/sign-in guidance, never starts an authentication challenge, and permits login after opening a fresh form. The framework can still log the stale-cookie decryption error on the first visit after a restart; these tests verify recovery rather than suppressing that diagnostic.
- Project-reference checks confirmed that Application has no package, framework, or project dependencies; its unit test project has no ASP.NET package/reference. The existing Web project path and `UserSecretsId` are preserved.
- Release publish completed successfully.
- **20 page/viewport checks passed** for `/`, `/login`, `/privacy`, and wrong-account help at **320, 375, 390, 768, and 1440 px**. No horizontal overflow, failed assets, external resource requests, or browser script errors. How-it-works links were also exercised.
- Desktop and mobile landing/login screenshots were visually inspected. The UI follows the team's supplied blue/white desktop landing and rounded-card mobile references, using the supplied hero photograph.
- Browser verification ran in headless Microsoft Edge with a local TLS proxy terminating HTTPS in front of Kestrel, matching the intended hosting arrangement. The Windows execution environment could not complete native Schannel TLS operations, so this proxy was used for browser checks only; it is not included in the application.
- Project JSON was parsed successfully; deployment YAML and Dockerfile were reviewed against the hosting configuration.

## Not yet verified

- **Actual Google OAuth after refactoring:** the user confirmed a real KSE sign-in before this refactor. Credentials remain in the user's existing local configuration and were not read by the agent. The callback, port, settings keys, and secrets ID are unchanged; repeat a real sign-in after restarting to confirm the configured Google client still works end to end.
- **Docker image build/run:** Docker CLI is installed, but the Docker daemon was unavailable in this environment. Run `docker build -t ksematch-login .` on a machine with Docker Desktop running, or use Render's build.
- **Render deployment:** deployment files are prepared; no account was connected and nothing was published.
- **Online NuGet vulnerability audit:** the environment could not reach NuGet's service index for vulnerability information. Cached packages were restored with `NuGetAudit=false` for local verification only. The repository's normal restore and Dockerfile do not disable auditing; run a normal restore/audit where network access is available before broader release.

## Before inviting teammates

- Configure the real OAuth client ID/secret, exact callbacks, project contact, and KSE domain settings.
- Confirm login with your own KSE account and one teammate's account; confirm their real Workspace hosted domain.
- Confirm a new verified KSE account can open `/account` without registration or an invitation, and personal Gmail cannot.
- Cancel login, sign out, revisit `/account`, and retry after a restart.
- Check that the rendered privacy notice and project contact are accurate for the deployment.
- Keep secrets out of source control, shell transcripts, screenshots, and chats.

Do not treat passing simulated-provider tests as proof that KSE's Workspace policy permits your actual Google client.
