# Small-group testing protection patch

## Default limits

| Protection | Default |
|---|---|
| Concurrent dynamic requests | 8; excess requests rejected immediately, no queue |
| Dynamic requests across the process | 600 per minute |
| New sign-in POSTs | 30 per minute across the process; includes trailing-slash routes |
| Reads per signed-in account | 120 per minute |
| Writes per signed-in account | 20 per minute; shared across that account's browsers |
| Request body | 32 KiB |
| Form fields | 16 fields; values at most 4096 characters; keys at most 128 characters |
| Shipped public CSS/images | Public browser cache for one hour; ETag support retained |

The first admission checks run before session validation and database access. Per-account limits run after authentication, using the protected internal account ID (or provider subject in login-only mode). No client-supplied forwarding/IP headers are used to identify users. Google callbacks are not charged against the sign-in-start budget, but still pass the overall admission checks. Static assets and health checks bypass dynamic request budgets. Re-executed error pages are not charged again.

Rate rejections return HTTP 429, a Retry-After header, no-store and a plain-language retry message. Oversized declared bodies return 413. Kestrel also enforces the body cap for streamed/chunked bodies; form parsing has separate field limits. Private/authenticated HTML remains no-store.

Optional configuration keys under RequestProtection match the property names in RequestProtectionOptions. No extra configuration is required. Limits are in-memory for the existing single-instance setup and reset on restart. They reduce common resource exhaustion and spam but do not guarantee availability during deliberate attacks. They are not a replacement for the hosting provider's DDoS protection. A malicious caller can still exhaust a shared process budget and cause temporary 429s for others.

## Crash review and scope

The focused review covered request processing, profile preview/input validation, authentication/session hooks, database-failure handling and event/check-in guards. It found a concrete empty-contact crash: model binding may set an empty Slack field to null, and the preview called Regex.IsMatch on it. Member-ID and profile-URL validation now handle null safely; the page returns a validation message instead of a 500.

No broader architecture refactor or tracking/provider integration is included. Existing domain rules, Google scopes, session certificate, database schema and privacy boundaries remain intact. The current ten-event dataset does not require a pagination redesign in this patch; large-scale traffic/data-volume testing remains future work. This was a focused review, not a penetration test or exhaustive proof that no crashes remain.

## Verification

112 tests passed: 59 Application, 53 Web/authentication/crypto/protection. The separate real PostgreSQL case remains skipped without its development connection. New cases check process-budget rejection and health/asset availability, an OAuth callback after the sign-in-start limit is reached, shared per-account write limits with account isolation, oversized bodies/fields, public/private cache separation, bounded concurrency and lease release after completion/exceptions, and the empty Slack-field regression.

Release publication also succeeds. The new limits still need a smoke test after Render deployment; no live load test or external security audit has been performed.

## Record and deploy

Run from the repository root, one command at a time. Start from dev while carrying the current uncommitted patch (the checked main/dev trees are identical). Stop if any command fails.

```powershell
git switch -c feature/request-protection dev
git add src tests docs
git commit -m "fix: limit request load and handle empty Slack profiles safely"
git push -u origin feature/request-protection

git fetch origin
git switch dev
git pull --ff-only origin dev
git merge --no-ff feature/request-protection -m "merge: integrate request protection"
git push origin dev

git switch main
git pull --ff-only origin main
git merge --no-ff dev -m "release: add small-group testing protections"
git push origin main
```

In Render choose Manual Deploy > Deploy latest commit. No SQL, new environment variables, password resets or certificate changes are needed. After Live, check /healthz, sign in, open an event, save a normal profile and follow a Slack link. Normal small-group use should stay below the defaults. Do not intentionally load-test production immediately before the team tries it.
