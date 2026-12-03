# PostHog implementation plan

Status: implemented locally, 3 December 2026. Tracking is disabled by default; deployment, project credentials, live ingestion and development PostgreSQL verification remain owner steps. See [POSTHOG_SETUP.md](POSTHOG_SETUP.md) for the migration and setup runbook. Post-event feedback is implemented as a follow-up; see [FEEDBACK_RELEASE.md](FEEDBACK_RELEASE.md).

## Scope

Use server-side PostHog Product Analytics for the existing basic event flow: successful sign-in, browsing events, expressing interest, existing contact handoffs, and self-reported check-ins. Retain PostgreSQL as the source of truth for interests and outcomes.

Google Calendar integration is explicitly omitted. Event organisers can supply calendar invitations through their own registration process. No Calendar OAuth scopes, sync, calendar analytics or new Slack integration/features are planned. The existing contact link can be measured as a handoff attempt without accessing Slack.

## Matching behavior currently implemented

Matching is manual discovery through interest in the same event. There is no compatibility algorithm, recommendation score, automatic pair assignment, request/accept flow or persistent Match entity.

1. An authenticated KSE member can browse published events and interested profiles without publishing their own profile.
2. Expressing interest requires a published display name and valid configured Slack contact. Known started/ended or cancelled events reject new interest; unknown schedule values do not prevent interest.
3. The companion list contains active interest rows whose owners have published, enabled profiles. It is sorted by display name, not compatibility, and can contain any number of people.
4. A member selects someone and opens the existing Slack profile handoff. The target must currently be in that event's visible interested list, cannot be the actor, and the event must be published, not cancelled and not known to have ended. The actor does not have to express interest first. The backend remains authoritative even where page buttons have narrower visibility conditions.
5. Conversation and agreement happen outside KSEMatch. A click records actor/event/action/time, without the target account, so it cannot establish a conversation, reciprocal agreement or unique pair/group.
6. Withdrawing removes the active listing; hiding the profile withdraws all active interests. Historical interest remains available for the existing check-in eligibility. Marking interest is separate from registering with the event organiser.

## Post-event feedback extension (implemented in the follow-up release)

The separate [feedback implementation plan](FEEDBACK_IMPLEMENTATION_PLAN.md) and [release guide](FEEDBACK_RELEASE.md) describe the now implemented follow-up. The summary below records the original proposal. No feedback fields or prompt behavior were implemented with the original analytics commit.

There is already a private check-in at `/events/{id}/check-in`, linked from the event details page and reachable through Past events & check-ins. It asks about contact, first contact date, agreement, attending together and whether KSEMatch helped. Contact/agreement can be saved before the event. Attendance answers are accepted only once the known end time has passed. One row per user/event is updated on subsequent submissions.

Missing behavior: a prominent personal prompt after an event, experience quality, standalone attendance outcome, and eligibility for people who initiated contact without expressing interest. The current app cannot target confirmed matches because it does not record them.

Recommended MVP:

- Show a personal "How did [event] go?" card on the Events page after the event has ended, with Give feedback / Later / Dismiss actions and a direct event-page link. Later snoozes it for a defined interval; Dismiss stops repeated prompts, while the event-page link remains available. Store prompt state per user/event. No email, Slack notification or background delivery integration is required.
- Offer it to people with historical interest OR a recorded contact attempt for that event. Do not limit feedback to claimed successes: failed contact and finding no company are important outcomes. A contact recipient who never expressed interest cannot be identified by current handoff records; do not claim complete recipient coverage.
- Use a known end time as the trigger. For incomplete schedules, a maintainer can explicitly confirm that an event has ended; do not fabricate an end time from its start time. Cancelled events are excluded from attendance/experience prompts and may use a separate cancellation outcome later.
- Reuse/extend the existing check-in rather than introducing an unrelated survey product. Keep answers private to the team and store one current response per user/event in PostgreSQL. Track feedback submission separately from incomplete pre-event check-ins, for example with a nullable `FeedbackSubmittedAt` timestamp.

| Question | Suggested answer/branch |
|---|---|
| Did you make or receive contact through KSEMatch? | Yes / No; reuse the existing field and optional timing follow-up |
| Did you agree to go together? | Yes / No / Not sure, shown when there was contact |
| What happened on the day? | Did not attend / Attended alone / Attended with people found through KSEMatch / Attended with other company |
| How was going with the people you found? | 1-5 experience rating, only when attending with KSEMatch company; optional to answer |
| How helpful was KSEMatch in finding company? | Not at all / Slightly / Moderately / Very / Extremely; ask even when no arrangement succeeded |
| Anything we should improve? | Optional short comment, stored only in PostgreSQL |

Preserve null/not-answered states. "Did not attend" is a valid completed response, and "no feedback" is not a negative outcome. Keep pre-event contact/agreement separate from final attendance. Explicitly distinguish skipping a rating from a negative rating.

Define one attendance outcome as the authoritative field and derive the existing `AttendedTogether` value from it; do not accept contradictory independent inputs. Existing `AttendedTogether = false` rows cannot be backfilled as "did not attend" because they may mean attending alone or with other company. Preserve these historical rows as unspecified legacy outcomes.

Extend the analytics contract with `feedback_submitted` after a successful final-feedback save, using event ID, the structured attendance outcome and optional numeric ratings. Keep comments and person/companion names out of PostHog. Do not send `feedback_submitted` for a partial pre-event check-in. A submitted response suppresses the prompt; later edits update the same stored response, and analytics uses a submission identifier/revision to distinguish edits.

Report response rate over eligible people, then attendance-with-KSEMatch-company rate and experience/helpfulness distributions among their relevant respondents. Count latest responses per user/event. These measure self-reported individual outcomes, not verified unique matches: two respondents who attended together are two respondents, not two separate meetups. An optional in-app pair confirmation flow would be a distinct future feature and is unnecessary for this MVP feedback design.

Acceptance additions: eligible contact-only users can respond; nonparticipants do not get prompts; start-time-only events do not trigger final feedback; cancellation excludes attendance prompts; unsuccessful outcomes can be submitted; pre-event saves do not suppress the final prompt; completed final responses do; snooze/dismiss persist; edits retain one current response; conditional questions and legacy mappings avoid contradictory attendance; comments never reach PostHog.

## Filter or decorator?

Both are legitimate cross-cutting mechanisms. Their placement determines what they can reliably measure.

| Mechanism | Use in KSEMatch | Reason |
|---|---|---|
| Razor Page filter (`IAsyncPageFilter`) | Events list and event detail GET requests | Centralises page-request measurement without repeating captures in page handlers |
| Application service decorator | Interest changes, profile saves, contact handoff, check-in saves | Has a typed business result and runs after the actual operation finishes |
| Cookie authentication event | Successful initial session issuance | Google callbacks execute in authentication middleware, outside the Razor Page filter pipeline |
| General middleware | Optional bounded flushing/operational concerns | HTTP status alone cannot tell whether an interest changed or a form was valid |

Razor Pages does not use MVC action filters. Page filters cannot be attached directly to individual handler methods: register a filter with an explicit page/handler allowlist. No evidence is claimed about how frequently teams use analytics filters; the framework officially supports this sort of cross-cutting instrumentation.

A 200 response can contain an invalid form and a redirect can mean login failure, so neither is sufficient evidence of business success.

## Components and dependencies

| Project | Proposed additions/changes |
|---|---|
| Application | `IProductAnalytics`, a typed event envelope/event-name constants; `IEventFlowService`, `IProfileService`, `ICheckInService`; provider-independent decorators implementing those interfaces |
| Application | An interest result that distinguishes failure, accepted unchanged request, and actual change |
| Infrastructure | `PostHogProductAnalytics`, `NullProductAnalytics`, validated settings and the official PostHog client registration |
| Infrastructure | Store returns the atomic interest-change outcome; session-issued capture in the existing `SessionCookieEvents` |
| Web | `ProductAnalyticsPageFilter`, dependency composition and page models depending on decorated service interfaces |
| Web/docs | Accurate privacy/deletion text, environment example and verification steps |

The call path for an interest operation is:

1. Page handler resolves `IEventFlowService`.
2. Analytics decorator invokes the existing business service.
3. Business service validates and awaits the store transaction.
4. Store returns whether the database actually changed a row.
5. Decorator captures a successful change and returns the original business outcome.

Keep PostHog types, HTTP context and ASP.NET dependencies outside Application. Register the inner concrete service separately, then bind the interface to its decorator; avoid DI recursion. No MediatR, generic repository framework, reflection-based event inference or extra DI decoration package is necessary.

`IProductAnalytics` accepts a typed envelope with the internal actor ID, event name, occurrence time and allowlisted properties. The adapter handles provider conversion, environment tags and failures. It must never cause an already completed business operation to appear to fail.

## Event contract

Every event has `distinct_id = "ksematch:" + internalAccountGuid`, `environment` (`development` or `production`), `is_test`, `schema_version = 1` and a UTC occurrence timestamp. Event-related actions include `event_id`. Use the account ID from the protected session or validated authentication result, never from form input.

| Event | Capture boundary | Additional properties and meaning |
|---|---|---|
| `login_succeeded` | Existing session cookie `SignedIn` hook for the initial authenticated sign-in, with a database account ID | `provider = google`; server issued a session, not proof the browser received it; never emit from routine principal validation |
| `events_opened` | Allowlisted successful Events Index GET handler | `list = upcoming/past`; a handled page request, not proof of visual attention |
| `event_opened` | Allowlisted successful Events Details GET handler | `event_id`; exclude POST handlers and their validation redisplays |
| `profile_saved` | Profile service decorator after successful save | `published` boolean; no name/contact values |
| `interest_joined` | Event flow decorator after committed inactive/absent to active transition | `event_id`; repeated active requests emit nothing |
| `interest_withdrawn` | Event flow decorator after committed active to inactive transition | `event_id`; repeated inactive requests emit nothing |
| `contact_attempt` | Event flow decorator after a validated handoff URL is returned | `event_id`; no target member ID or contact URL; does not establish that a message was sent |
| `checkin_saved` | Check-in service decorator after a successful committed save | `event_id`, `contacted`, nullable `agreed`, `attended_together`, `helped`; outcomes are self-reported |

The page filter awaits handler execution and requires authenticated internal actor ID, the selected GET handler, a valid loaded page model and a `PageResult`, with no unhandled exception. Redirects, unavailable responses, missing events, health probes, static resources and HEAD requests do not count. It does not promise that final rendering or delivery succeeded. Repeated valid GET requests count as repeated opens; use unique users for reach metrics.

Failed or abandoned Google login is not part of the initial product funnel: there is no internal actor ID yet. Keep existing diagnostic logging. Measuring anonymous acquisition or login abandonment would be a separate identity/correlation design.

Check-in edits produce new `checkin_saved` submissions. Counts of these events are submissions, not the number of successful matches. Use the latest PostgreSQL check-in per user/event for final outcome rates, so corrections and withdrawals do not inflate results.

## Existing PostgreSQL usage records

Keep the existing local usage records and transaction boundaries. PostHog receives each action from exactly one designated owner above; do not additionally mirror `RecordUsageAsync` globally or instrument the same operation in a filter and decorator.

For interests, change `IEventFlowStore.SetInterestAsync` from no returned value to an explicit mutation outcome. Reuse its SQL affected-row result after transaction commit. Do not read the old state in the decorator to guess whether a change occurred: concurrent requests make that unreliable. Propagate the outcome through the business service. Preserve the existing atomic local usage record.

Do not put PostHog network calls inside database transactions. Historical usage records are not automatically imported; record the analytics rollout date in the dashboard.

## SDK, configuration and delivery

The implementation pins `PostHog.AspNetCore` 2.10.1, which resolves core SDK 2.26.6. A host-builder extension calls the official SDK's service-registration API with explicit configuration binding. The single DI-managed SDK client is isolated behind the Infrastructure adapter, and no request-context middleware/enrichment is enabled.

| Local configuration | Render environment variable | Value |
|---|---|---|
| `Analytics:Enabled` | `Analytics__Enabled` | `false` by default; `true` when deliberately enabled |
| `PostHog:ProjectToken` | `PostHog__ProjectToken` | Project token from the selected project |
| `PostHog:HostUrl` | `PostHog__HostUrl` | EU ingestion host `https://eu.i.posthog.com` |

Derive `environment` from the host environment. Derive `is_test` from Development or an explicit configured internal tester-ID list; do not allow a visitor to set it. With one free project, use these properties to exclude development/team testing from results.

When disabled, use `NullProductAnalytics` and do not create/send through the SDK. When explicitly enabled, validate required configuration at startup without a network availability check. A later PostHog outage must not affect login, forms or database operations.

The SDK queues and batches captures. Catch capture/enqueue failures in the adapter; log bounded diagnostics without user payloads. Configure finite HTTP timeouts and a short supported flush interval. Include a bounded flush on graceful shutdown. For Render, follow the SDK's flushing guidance and verify whether low-volume events are lost around service suspension; a bounded end-of-request flush can improve delivery but must not run within the database transaction or turn analytics failures into application failures. Verify the chosen SDK's actual timeout/cancellation behavior.

This MVP uses best-effort delivery. A crash between commit and capture can lose an external event, and retries can duplicate delivery. PostgreSQL remains authoritative. Do not add an unbounded `Task.Run` or custom in-memory queue. A transactional outbox is a future option if externally complete delivery becomes a real requirement.

## Data minimisation and deletion

Send internal pseudonymous account IDs and the allowlisted properties above. These remain personal data. Exclude emails, Google subjects/tokens, display names, Slack IDs, contact targets, form bodies, free text, first-contact dates and full URLs/query strings.

Use server-side capture only. Do not install a browser snippet, autocapture or session replay. Do not enable automatic request-context enrichment: it can attach IP addresses, full URLs and user-agent data. Verify actual outbound payloads, including SDK-added properties.

Update the current privacy page to name PostHog, explain the measurement and retention, and distinguish local account deletion from asynchronous external removal. Preserve the project's existing trial-end cleanup commitment by including PostHog rather than relying on its default retention.

Account deletion needs a durable external-cleanup request recorded before the local user disappears. For this small pilot, a maintainer can process these requests in the PostHog UI using the recorded distinct ID, without granting the running app a personal API key. Store only the cleanup identifier/time/status, restrict access, account for in-flight captures, verify external deletion completion and then purge the cleanup record. This small cleanup queue is separate from a product-event outbox. Implement the queue and truthful pending-deletion wording before enabling production analytics; ordinary database cascades cannot delete PostHog data.

## Your account setup

These steps can be completed before the code exists. Exact onboarding labels may vary.

1. Open https://eu.posthog.com/signup and register your account. Confirm the project is in EU Cloud. The EU app URL is different from the ingestion URL used by the SDK.
2. Create an organisation named `KSEMatch` (or a team/project name you prefer).
3. Use the free plan without adding a payment card. Current pricing includes 1 million analytics events per month and one project.
4. Rename the initial Default Project to `KSEMatch`. A second development project is unnecessary for this pilot; production filters will exclude test events.
5. Select Product Analytics during onboarding. If asked for the integration, choose C#/.NET or the server-side/manual option. If asked for a website, use the deployed Render HTTPS origin.
6. Skip browser installation, session replay, feature flags, surveys and other products. It is fine for onboarding to wait for its first event.
7. Open Settings > Project and find Project variables / Project API key / Project token. Copy the project token and confirm the EU ingestion host is `https://eu.i.posthog.com`. A numeric project ID is not the token. No personal API key is needed to capture events.
8. Save the token in your Web project's existing local user secrets. Do not reinitialise the existing secrets project:

   ```powershell
   dotnet user-secrets set "PostHog:ProjectToken" "YOUR_PROJECT_TOKEN" --project src/KSEMatch.Web
   dotnet user-secrets set "PostHog:HostUrl" "https://eu.i.posthog.com" --project src/KSEMatch.Web
   dotnet user-secrets set "Analytics:Enabled" "true" --project src/KSEMatch.Web
   ```

   Run from `C:\Year3Term1\MGMT303\KSEMatch`. Apply the cleanup migration before running the new code against an existing database. These keys take effect when the implemented backend is started/restarted.

9. In the existing Render service, prepare the three environment variables in the configuration table. Save without deploying while the code is still being prepared, using Render's Save only option if available. Deploy the reviewed implementation and configuration together later.
10. After deployment, sign in and open Events. In PostHog's activity/events view, verify `login_succeeded`, `events_opened` and `event_opened` arrive under the same distinct ID. Expect no historical events and no browser recordings.
11. Invite teammates through PostHog's own team invitation UI if they need dashboard access. Their PostHog accounts are separate from KSEMatch sign-in.

## Dashboard after the first events arrive

Create `KSEMatch pilot`, use the actual pilot date range and Europe/Kyiv display timezone. Apply `environment = production` and `is_test = false` to every insight.

| Insight | Setup |
|---|---|
| Signed-in users | Trends: `login_succeeded`, unique users |
| Discovery reach | Trends: `events_opened` and `event_opened`, unique users |
| Event interest conversion | Funnel: `event_opened` -> `interest_joined`; 7-day conversion window; require the same `event_id` across steps |
| Contact handoffs | Trends: `contact_attempt`, unique users; optionally break down by `event_id` |
| Feedback participation | Trends: `checkin_saved`, unique users; final answer distributions come from latest database rows |

Do not require joining before a contact attempt: the current service allows contacting an interested person without joining yourself. A joined-to-contact funnel would measure only that subset. Do not require login as the first step in every activity funnel: remembered sessions may predate the pilot window.

No estimate of messages sent, registration completed or actual attendance can be inferred from link clicks. PostHog time-to-convert uses event capture times, not the self-reported first-contact date.

## Implementation order and acceptance

1. Introduce service interfaces and explicit interest mutation outcomes; preserve business behavior and database deduplication.
2. Add analytics contract, null implementation, official SDK adapter and settings.
3. Add service decorators, the two-page GET filter and initial-session hook; update all consumers to resolve decorated interfaces.
4. Add external deletion cleanup and update privacy/configuration documentation.
5. Add focused tests: invalid operation emits no success; repeated/concurrent interest emits once per transition; check-in edits have the stated semantics; page filter excludes POST/error/redirect/unavailable paths; sign-in capture occurs once at issuance; analytics failures preserve business responses; outbound properties contain only approved data; disabled analytics emits nothing; deletion cleanup survives local account removal.
6. Run existing Application/Web integration tests, the affected real PostgreSQL concurrency test, and publish. Use a recording analytics fake for behavior tests and an HTTP-level fake transport for payload inspection.
7. Use PostHog development/test-tagged events for one live delivery check, then verify a real production flow and dashboard filters. Record the rollout revision/time and verify Render restart/shutdown behavior.

The code, migration and focused tests are now implemented. Live ingestion is not established by a simulated-provider/transport test; record it separately after deploying the configured project. The follow-up feedback release implements the separate final-feedback event after a final response commits.

Local verification on 3 December 2026: 126 tests passed (63 Application, 63 Web); one real PostgreSQL test skipped because its development connection is absent. Release publish passed and EF reports no pending model changes. The real SDK payload/web tests use a fake transport, not the production project. NuGet vulnerability auditing was unavailable due to network restrictions; verification restore used the existing cached dependencies with a command-line-only NuGetAudit=false override.

## Official references checked

- .NET SDK: https://posthog.com/docs/libraries/dotnet
- Razor Page filters: https://learn.microsoft.com/en-us/aspnet/core/razor-pages/filter?view=aspnetcore-10.0
- MVC filter distinctions: https://learn.microsoft.com/en-us/aspnet/core/mvc/controllers/filters?view=aspnetcore-10.0
- Projects and free-plan project limit: https://posthog.com/docs/settings/projects
- Pricing: https://posthog.com/pricing
- Data storage and deletion: https://posthog.com/docs/privacy/data-storage
- Funnels: https://posthog.com/docs/product-analytics/funnels
- Trends: https://posthog.com/docs/product-analytics/trends/overview
