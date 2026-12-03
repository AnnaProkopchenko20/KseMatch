# Improve post-event feedback

Status: implemented locally, 3 December 2026. See [FEEDBACK_RELEASE.md](FEEDBACK_RELEASE.md) for migration 08, deployment steps and verification limits. Pre-event updates remain separate from final feedback. Live deployment and actual PostgreSQL verification are still pending.

## Goal and current gaps

This section records the original baseline and the target design. The release guide describes the implemented behavior and remaining deployment checks.

Learn whether people found company, actually attended together, enjoyed that experience, and found KSEMatch useful. Invite unsuccessful participants too, so feedback covers friction rather than only successes.

Today `/events/{id}/check-in` saves private contact, contact date, agreement, attendance-together and helped answers. It supports edits and unknown outcomes. Its link is buried in event details. Only historical interest owners can submit; someone who contacts a peer without joining cannot. There is no final-feedback completion state, experience rating or personal reminder.

Matching currently means browsing an event's interested list and manually contacting someone. There is no stored confirmed pair or group. Eligibility must use recorded participation, not an invented matched status. Keep the existing contact handoff; add no Calendar, Slack API, notification or email integration.

## User flow

1. When a signed-in participant visits Events, show up to three personal cards: "How did [event] go?"
2. Each card has Give feedback, Later and Dismiss. Give feedback opens the existing event check-in URL in final-feedback mode. Later snoozes for 24 hours. Dismiss removes the reminder but keeps the event-page link.
3. Show required outcome questions first and optional ratings/comments afterward, using large controls, readable contrast and explicit labels. Conditional fields progressively appear and the form remains usable without JavaScript.
4. A successful final submission says "Feedback saved. You can update it later." It suppresses further prompts for that event.
5. A previously submitted form loads the latest answers and supports editing. Edits update one response rather than creating additional participants.

Contact/agreement updates before the event remain available. Label them "Update plans" and do not treat them as completed post-event feedback.

## Eligibility and event completion

An enabled authenticated account is eligible if it has a historical interest OR a recorded `contact_attempt` for that published event. Withdrawal or hiding the profile does not remove eligibility. A received contact without either recorded action cannot currently be detected: do not claim complete recipient coverage or add a pair model solely to solve that.

Final feedback opens when `EndsAt <= now` OR a maintainer explicitly recorded `OutcomeConfirmedEndedAt`. A start time alone is insufficient evidence that an event ended. Explicit confirmation is a small owner-maintained event field/script, not a new admin portal. It affects final-feedback availability without inventing schedule information. Cancelled events get no attendance/experience prompt; cancellation research is outside this change.

Order pending prompts by completion time, newest first. Show at most three with a "See pending feedback" list for the rest; do not silently omit older eligible events. All eligibility and timing rules run server-side for both GET and POST. Reuse the existing injected TimeProvider.

## Questions and validation

| Field | Wording | Rule |
|---|---|---|
| Contacted | Did you make or receive contact through KSEMatch? | Required Yes/No |
| FirstContactDate | When did that first contact happen? | Optional Kyiv date after contact; if supplied, validate existing earliest-looking/today bounds |
| Agreed | Did you agree to attend together? | Yes/No/Not sure; only with contact; Not sure maps to null |
| AttendanceOutcome | What happened on the day? | Required: Did not attend / Attended alone / Attended with people found through KSEMatch / Attended with other company |
| ExperienceRating | How was going with the people you found through KSEMatch? | Optional 1-5, labelled Very poor through Excellent; only with KSEMatch company |
| HelpfulnessRating | How helpful was KSEMatch in finding company? | Optional 1-5: Not at all / Slightly / Moderately / Very / Extremely; available regardless of attendance |
| ImprovementComment | Anything we should improve? | Optional, maximum 1000 characters; private to the project team, escaped on display |

Going with KSEMatch company requires reported contact and agreement. A contradictory POST gets a clear validation error; never silently rewrite a person's attendance. When a conditional branch is no longer applicable, clear its stale values on the server. No contact clears date/agreement; no KSEMatch company clears experience rating. A null rating is not a zero score. Helpfulness can be low or high regardless of attendance; remove the old implication that helpfulness requires contact.

Implement final feedback with a dedicated input model/use case, while preserving the pre-event check-in input and its behavior until deliberately revised. Allowing an optional contact date in final feedback must not silently weaken unrelated legacy validations.

## Application and persistence changes

Extend the existing user/event response entity with:

- `AttendanceOutcome` nullable enum with four stable persisted values.
- Nullable `ExperienceRating` and `HelpfulnessRating` integers, database-constrained to 1-5.
- `ImprovementComment`, maximum 1000 characters.
- `FeedbackSubmittedAt`, first final submission time; null for pre-event/legacy partial responses.
- `FeedbackUpdatedAt` and an incrementing `FeedbackRevision`, updated atomically after each final save.

Introduce `FeedbackPromptState` keyed by user/event, with `SnoozedUntil` and `DismissedAt`. Submitted responses take precedence over this state. Cascade it on user/event deletion. Snooze and dismissal are antiforgery-protected POST actions with the actor taken from the session. Do not persist a pending row for every eligible user/event; compute eligibility with indexed queries and left joins.

Add `OutcomeConfirmedEndedAt` to events. Keep event completion confirmation owner-controlled: the restricted runtime role cannot edit curated events.

The current CheckIns -> Interests foreign key blocks contact-only users. In the migration replace it with independent UserId -> Users and EventId -> Events foreign keys, both cascading, while retaining the user/event primary key. Eligibility stays in the application service, and the save/query handles concurrent account/event deletion safely. Add an index suitable for user/event/action eligibility checks on UsageEvents.

Keep `AttendedTogether` as a compatibility projection from the new authoritative outcome: true for KSEMatch company, false for the other three explicit outcomes, null when outcome is unanswered. Never accept both fields independently. Preserve existing rows: legacy true establishes together-attendance, but legacy false cannot tell whether someone stayed home, went alone, or went with others. Retain that value without inventing a new outcome or final submission timestamp. Do not automatically turn existing `Helped` booleans into 1-5 ratings.

Writes must distinguish pre-event plan updates from final feedback. Prevent a later pre-event-style POST from wiping already submitted final answers. Use a revision check to report stale form edits rather than overwriting newer feedback silently. Duplicate final POST retries must not create multiple initial-submission records.

## Analytics integration

Keep the original `checkin_saved` event for the existing partial check-in. Add a decorator-owned `feedback_submitted` event only after the final response transaction commits, with:

- event ID, submission revision, `is_update`, structured attendance outcome;
- contacted/agreed values and any numeric experience/helpfulness ratings;
- existing production/test/schema properties and authenticated pseudonymous actor ID.

No comment, contact date, companion name or free text goes to PostHog. Give the initial final submission and later edits distinct semantics; count latest user/event responses from PostgreSQL for outcome distributions. Optional `feedback_prompt_shown` captures must use a defined once-per-render rule and must not be mistaken for eligibility or response counts; omit them initially unless needed.

## Measurement

| Measure | Numerator / denominator |
|---|---|
| Feedback response rate | Eligible user/event combinations with final feedback / eligible user/event combinations |
| Attendance with KSEMatch company | Respondents reporting that outcome / respondents with a final attendance outcome |
| Experience quality | Distribution of non-null experience ratings among respondents who attended with KSEMatch company; also show rating response count |
| Helpfulness | Distribution of non-null helpfulness ratings among final respondents; also show rating response count |

Report eligible, prompted, submitted and rating-response counts separately. No response is unknown, not failure. Two members reporting one shared meetup are two individual outcomes, not two verified matches. Because contact-only eligibility relies on usage records, document that trial cleanup/deletion can change retrospective denominators; capture aggregate evaluation counts at the declared analysis cutoff before deleting identifiable trial data.

## Delivery order

1. Define outcome enum, final-feedback input/result and eligibility/completion rules with focused application tests.
2. Add EF migration, independent response foreign keys, prompt state, constraints and indexes; generate owner SQL and runtime grants. Verify upgrade on existing legacy rows, contact-only responses, revisions and cascades using development PostgreSQL.
3. Build the accessible final form with server validation and conditional controls. Preserve existing response links and pre-event updates.
4. Add the personal prompt, 24-hour snooze, persistent dismissal and complete pending list.
5. Extend typed analytics event schema/decorator, verify captured payloads and update the privacy page for optional private comments.
6. Run tests/publish, then manually walk through an unsuccessful attempt, attendance alone, successful group attendance, unknown schedule, later edits and mobile/keyboard use. Deploy migration before code.

## Acceptance cases

- Interest owner, withdrawn participant and contact-only actor can give feedback; unrelated users cannot.
- Known ended or explicitly confirmed ended events allow final feedback; future, start-only and cancelled events do not.
- Eligible reminders survive reloads, snooze for 24 hours and stay dismissed until opened manually.
- A pre-event check-in does not suppress the final prompt; a final submission does.
- Did not attend and unsuccessful-contact answers can complete the form.
- Ratings outside 1-5, overlong comments and incompatible branch values are rejected/cleared according to the rules above.
- Legacy false attendance is not guessed; nullable outcomes and ratings remain nullable.
- Contact-only writes work after the foreign key migration and user/event deletion still cascades.
- Duplicate requests and stale edits do not inflate initial submissions or overwrite newer answers silently.
- Decorator captures only committed final responses; PostHog failure leaves the saved response successful; no comment is exported.
- No Calendar or new Slack functionality is introduced.
