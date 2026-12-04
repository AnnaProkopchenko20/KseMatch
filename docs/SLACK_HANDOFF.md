# Single Slack contact page

The community profile and Slack handoff are now one screen at `/people/{id}?eventId={eventId}`. It immediately shows the person's name, Open in Slack app, Open on web and Back to event. Event creator/contact links and participant names all point here. Raw member IDs and long instructions are removed from the main card. Existing handoff URLs redirect to this page without an additional screen; cached event contact forms do the same.

The page uses a compact white card, an initial avatar, two full-width actions with icons and one clear return link. The existing main navigation is retained.

## Links and configuration

- Native app: `slack://user?team=WORKSPACE_ID&id=MEMBER_ID`, using the existing `EventFlow__SlackWorkspaceId`. This opens a conversation, not an automatic message.
- Web: the existing validated workspace member-profile URL from `EventFlow__SlackWorkspaceUrl`.
- Without a configured workspace ID, the web action remains available. Without JavaScript, both rendered links still navigate normally.
- Browser/OS permission to open Slack and membership/sign-in to the workspace are still required. No Slack API registration, new environment variable or migration is introduced by this consolidation.

## Contact tracking

Viewing or refreshing a profile is read-only and does not count as contact. Clicking an app/web option initiates a background same-origin antiforgery-protected POST to the profile Contact handler. The existing service validates the actor, event availability and recipient before writing `contact_attempt` and its optional PostHog event. The links themselves remain ordinary anchors, so navigation is not delayed and native opening keeps the original click gesture.

App click plus web fallback counts as one intent per page view. A failed POST permits a later click to retry, without an automatic retry loop. New page views can record a new intent. The obsolete event Contact POST no longer records intent merely for opening the choices.

Delivery is best effort: disabling JavaScript, blocking the request or closing the browser can undercount contact attempts. With no saved interest and no recorded attempt, a contact-only user's later feedback eligibility can also be absent. Existing interests and previous attempts are retained. Report this instrumentation change if comparing counts collected before and after the release: earlier versions counted requesting the intermediate handoff; this version counts selecting a Slack destination. Neither proves the app opened or a message was sent.

All destinations are generated from validated configuration and published member IDs. Client-supplied redirect URLs are ignored. Contact POSTs require antiforgery validation and recheck availability; hidden/disabled/withdrawn recipients and ended/cancelled events cannot record new contact. GETs never write contact records.

## Verification

The Release suite passed 192 tests with SDK/test-runner telemetry disabled. The disposable PostgreSQL integration test was skipped because no development connection is configured. HTTP tests cover immediate app/web choices, read-only GET/reloads, explicit contact POSTs, antiforgery rejection, stale/withdrawn targets, creator visibility and old URL redirects.

Headless Edge passed event/name navigation to the same screen, immediate app/web/back choices, click-only tracking, app-to-web fallback deduplication, web navigation while the keepalive POST completes, old URL redirects, and layout at 320, 390, 768 and 1440 px. Both links remain available with JavaScript disabled. Release publish also passed.

Native OS Slack launch still needs a manual check with the real KSE workspace after deployment. No automatic message is sent. Release this change through reviewed dev and main merges; verify native launch after deployment.

## References

- https://slack.com/help/articles/360003827751-Create-a-link-to-a-members-profile-
- https://docs.slack.dev/interactivity/deep-linking/
