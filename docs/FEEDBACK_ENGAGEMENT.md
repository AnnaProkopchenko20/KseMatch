# Feedback discovery and reminders

## What changes

- Eligible users see an optional **How did it go?** dialog on their next Events visit. It leads directly to the feedback form or lets them choose **Later (24 hours)**. Escape performs the same snooze. JavaScript limits automatic opening to one prompt per account/tab session, so multiple pending events do not cause a series of popups.
- The persistent feedback panel now sits above the event tabs/list, shows the pending count and explicitly welcomes negative outcomes: not attending and not finding company both matter.
- On an ended event, the feedback panel sits directly below the title, before When / Where and the description. Its button is full-width on phones. It remains available to submit or update feedback, including after a reminder is dismissed.
- The walkthrough's fifth step is explicitly **Leave feedback after the event**. It explains where to find the form and shows the four attendance outcomes in a clearly labelled, non-editable preview. The preview is available even without pending feedback and cannot save answers. Explicitly starting the tour takes priority over the automatic reminder.
- The existing past-events tab is labelled **Past events & feedback**.

No new database migration, service, environment variable, email or Slack integration is introduced. Participation/validation rules and required versus optional feedback fields are unchanged.

## Eligibility and timing

Reminders require an interest history or recorded contact attempt, a published non-cancelled event with a confirmed end, and no submitted final response. Sharing a post alone does not qualify its author. Withdrawn interests still qualify. Existing 24-hour snoozes and permanent reminder dismissals remain respected.

An end is known only when EndsAt has passed or the creator has marked the event finished. A date/start alone is not enough to establish completion. User-authored events without an end require **My posts → Mark finished**; curated events with missing ends need maintainer confirmation/data cleanup. The UI does not invent end times to open feedback.

## Limits and measurement

All reminders are in-app. Someone who never revisits KSEMatch will not receive one. The team should follow up in the original recruitment thread or with willing testers after their event; the app does not send those messages. Do not request only positive success stories: unsuccessful matches and non-attendance are needed to assess the idea.

With JavaScript disabled, the persistent banner and server forms still work; automatic dialog opening and the walkthrough need JavaScript. If sessionStorage is blocked, the automatic prompt can repeat on a reload, but Later still saves the 24-hour account snooze. With storage available, the banner can return after that snooze while the automatic popup stays limited to the current tab session.

The existing report can measure final responses divided by eligible user/event records, followed by outcome and rating distributions. No improvement in response rate is claimed from implementation tests. Automatic prompt impressions are not separately tracked by this patch. Browser session state remembers that a prompt was seen; account reminder choices stay in PostgreSQL, as explained on Privacy.

## Validation

Release suite: **193 passed**, one disposable PostgreSQL integration test skipped because no development connection is configured. Tests cover reminder eligibility, position above tabs, explicit-tour priority, visible event CTA, and read-only previews. Existing final-response, retry/revision, snooze/dismissal and antiforgery checks still pass.

Headless Edge at 320, 390, 768 and 1440 px verified automatic opening, direct form navigation, no repeated popup in the tab session, the final tour preview and Back/Finish, the event CTA, Escape-to-snooze persistence, preview availability without pending events, and the no-JavaScript banner.

Release this with the single contact-page fix through dev and main. No database migration is required.
