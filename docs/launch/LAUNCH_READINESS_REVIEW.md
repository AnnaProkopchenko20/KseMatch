# Prelaunch review — 4 December 2026

Reviewed baseline: `daaa858`, with the local Unicode transport fix described below, on `fix/prelaunch-audit`. No production deployment or database mutation was performed by this review. This is a release checklist and evidence report, not certification that every possible bug is absent.

## What was reviewed

Application rules and persistence paths for authentication/profile publication, author versus participant, post lifecycle and posters, interests, Slack handoff, Update plans, final feedback eligibility/validation/revisions, reminders, analytics, deletion and database scripts. The existing automated suites cover business rules and Web integration with isolated test data. The full manual scenarios remain in [MANUAL_EVENT_AND_FEEDBACK_TESTS.md](../MANUAL_EVENT_AND_FEEDBACK_TESTS.md).

## Confirmed findings

| Priority | Finding | Resolution / remaining action |
|---|---|---|
| Before release | Valid 1000-character Unicode feedback was rejected with HTTP 400 before application validation | Reproduced using a real browser: 1000 Cyrillic characters and 500 emoji failed, 1000 ASCII succeeded. Increased encoded field transport allowance from 4096 to 16384 bytes; business limit remains 1000 UTF-16 units and request body cap remains 32 KiB. Added Cyrillic/emoji/CJK regression cases and retained over-limit rejection. Local fix needs deployment. |
| Before release | Current curated database copy contains mojibake and editorial instructions | Exact guarded cleanup prepared from the supplied 10-row export: [SQL](../../scripts/database/12-curated-event-copy-cleanup.sql), [review notes](CURATED_EVENT_CLEANUP.md). Execute in Neon as owner, check returned rows. Does not alter schedules, participation or user posts. |
| Before relying on feedback metrics | Nine imported events have no EndsAt or confirmed completion | With this release, events with a known start open feedback after that date ends in Kyiv. Owner posts can use Mark finished. Curated events without a start or end still need maintainer confirmation of completion. |
| Before interpreting dates | F1/garage sale have a day in the announcement, but StartsAt is null | Cleanup puts 6 December / 18 December first in descriptions. Structured cards still lack date-only support. Confirm real start times or implement an explicit date-only model later; midnight would misrepresent unknown time. |
| Before reporting | Legacy metrics script's second outcome SELECT does not apply first-query exclusions | Use the new [launch feedback query](../../scripts/database/queries/launch-feedback-metrics.sql) and handoff. Configure tester and test-event UUIDs. |

The cleanup deliberately preserves the five populated start timestamps and seminar end. It does not infer a year/time from an event title or independently verify organiser announcements. Cinema/rink/exhibition listings are ongoing opportunities, not a scheduled group visit.

## Verification evidence

- Release-mode automated tests: **199 passed, 1 skipped** (102 Application, 97 Web integration). The skipped real PostgreSQL test requires a deliberately configured disposable database. Memory-backed integration tests do not prove live Neon roles or connectivity.
- Unicode regression tests verify exact saved 1000-unit content, not merely a successful response. Oversized field protection still rejects a field larger than the new allowance.
- Baseline browser failure recorded in `artifacts/prelaunch-comment-boundary.json`; automated run output in `artifacts/prelaunch-audit-tests.log`. These are local, ignored artifacts, not production records.
- After the fix, real Edge submissions round-tripped all four 1000-unit cases (Cyrillic, emoji, CJK, ASCII). Twenty route/viewport checks (ten pages at 390 and 1440 px) returned HTTP 200 without horizontal overflow or JavaScript page errors. Evidence: `artifacts/prelaunch-comment-boundary.after.json`. This is a smoke check, not a substitute for live multi-account testing.
- Release publish completed successfully with `--no-restore`; local output is `artifacts/prelaunch-publish`.
- Guarded SQL has been reviewed against the export and schema but has not been executed in Neon. Its transaction rejects missing/user-owned/unexpectedly edited target rows and accepts already-clean reruns.
- Previous local browser checks covered contact links/legacy redirect, feedback prompts and tour layouts. Native Slack launch and real Google OAuth/provider settings require live checks below.
- Public retrieval during this audit could not establish the current deployed state. That is a verification limit, not evidence that the service is down. `/healthz` only proves application liveness, not database readiness.

## Five live release gates

1. **Deploy and sign in:** deploy the reviewed commit/config together. A fresh KSE account that was not a developer test user must sign in. Verify the deployed version and that an existing session survives a redeploy. Google console access restrictions cannot be inferred from source.
2. **One complete solo flow:** publish `[TEST]` with Ukrainian title, poster and own Interested enabled. Edit/reload the poster. Before ending: save Contacted=Yes, date/agreement; change to No and save successfully. Mark finished; find Leave feedback directly under the event title and in Events reminder; submit a negative outcome, then edit it. Test a long Ukrainian comment after deploying this patch.
3. **One real friend:** friend joins/withdraws and re-joins; author count follows own opt-in, not ownership. Open each other's contact page; app and web target the correct KSE workspace/person. No automatic message is expected. Confirm contact-only versus Interested feedback eligibility. A third person is optional for a controlled denominator check, not necessary for every feature.
4. **Production persistence and analytics:** reload/redeploy and check poster and data persist in Neon. Confirm actual PostHog arrival and production/test labels. Exclude test user/event IDs. Verify account deletion only on a disposable account/post after both testers agree their test records can be removed.
5. **Real event copy and handoff:** apply curated cleanup and inspect the ten returned rows/site. Resolve important schedule gaps with actual organiser information. Hide test posts using reviewed owner maintenance or retain them clearly as tests; cancellation alone can leave a cancelled card visible. Assign someone to the metrics dashboard and someone to outreach/follow-up.

Do not turn this into another broad feature sprint. If all five gates pass, the remaining items below are explicit limitations for an early pilot. Failed authentication, missing persisted uploads, broken save/feedback, or unintended data exposure should block the public announcement until fixed.

## Current rules to keep consistent in testing and announcements

- Author does not imply Interested. Optional own-participation checkbox defaults off. All interested counts reflect active interest; no capacity limits/waitlist/automatic acceptance.
- No automatic matching, invitations or sent Slack messages. People browse and contact each other. One contact page offers Slack app, web and Back to event; old contact route only redirects for compatibility.
- A contact click is a best-effort JavaScript-recorded handoff. Opening the profile page itself is not contact. Actual Slack messages/attendance cannot be observed.
- Final feedback is one latest answer per eligible user/event. Historical withdrawn interest still qualifies. Author-only and merely receiving a Slack message do not create eligibility.
- Future/unknown-end events offer Update plans. Published, non-cancelled, ended/confirmed-ended events offer final feedback. Cancelled events do not collect final attendance outcomes.
- Four outcomes include did not attend; optional ratings/comments. With-KSEMatch-company requires reported contact and agreement. Editing updates the response rather than creating a new respondent. Stale concurrent edits are rejected rather than silently overwritten.
- Feedback CTA is beneath the event title before When/Where, plus Events banner/dialog and tour step 5. Later snoozes; there are no automatic email/Slack reminders. A person who never returns will not see an in-app prompt.
- Account deletion cascades to owned posts/posters and dependent records, including other people's records on those posts. Confirmation explains this. External PostHog deletion is a maintainer task queued by local deletion, not an instantaneous API call.

## Nonblocking follow-up / known limits

| Item | Impact / suggested next step |
|---|---|
| Cancel and Mark finished take effect immediately | Add a concise confirmation or undo later; check dates carefully in the pilot. |
| Direct old edit URL for a closed post can display an editor although save rejects | Improve the GET state to read-only later; normal My posts does not offer Edit for that state. |
| File inputs cannot retain a selected new poster after server validation errors | User must reselect it; add explicit copy if testers find this confusing. |
| Current-state SQL cannot reconstruct overwritten feedback or deleted records | Save aggregate snapshots at the actual reporting cutoff; no invented historical precision. |
| Self-reported Slack IDs, no moderation queue or report UI | Describe the pilot honestly; review public posts manually. KSE sign-in is not content verification. |
| No pagination; ongoing announcements have no selected meetup time | Fine for a small pilot; monitor list size and distinguish external opportunity from a concrete group plan. |
| In-app prompts only; contact capture can be missed | Team owns a general follow-up message. Do not claim complete conversion tracking. |

The biggest measurement risk is missing final feedback, not lack of more event types. Spend the next effort on a working live end-to-end flow, trustworthy event details and teammate ownership of follow-up.
