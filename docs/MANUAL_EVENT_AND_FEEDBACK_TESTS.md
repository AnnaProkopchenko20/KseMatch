# KSEMatch: complete event and feedback testing

This is a manual checklist for the implemented application, including the latest local spacing, UTF-8 and feedback-position changes. Those latest changes must be deployed before expecting the new button position on the live site. A checklist entry is not a claim that the team has manually passed it.

## Find the feedback button first

On an eligible **finished** event, open its details. The **How did it go?** panel with **Give or update feedback** is directly below the event title, before When / Where and the description. The earlier deployed layout placed this action below the companion list.

The Events page also has an **How did it go?** panel above Upcoming / Past events & feedback whenever you have pending, unsnoozed feedback. An optional popup can appear once per account/tab session. The popup is not the only entry point: the permanent event button still works after submitting, dismissing or snoozing a reminder.

Before completion, you get **Update plans**, not final attendance feedback. A start date alone does not prove the event ended.

### Two-minute solo smoke test

1. Sign in and publish your profile with a valid KSE Slack member ID.
2. Choose **Post an event**. Title: `[TEST-FB-SOLO] Українська зустріч — Їжачки 🦔`. Add a description.
3. Leave **Decide the time together** checked. Crucially, check **I'm interested in going too**.
4. Publish. Your interested count should be 1. Save the event URL.
5. Open **My posts**, find this event, choose **Mark finished**.
6. Reopen the saved event URL. The feedback panel should now appear immediately below the title. Choose **Give or update feedback**.
7. Choose Contacted = No and **I did not attend**. Leave ratings and comment blank. Choose **Save feedback**.
8. Expect a saved confirmation and no outstanding reminder for that event. Reopen its form: the saved answers are present and the button says **Update feedback**.

If the final button is absent, check: the right account is signed in; it joined or made a recorded outgoing contact attempt; the event is published and not cancelled; EndsAt has passed or the creator used Mark finished; the relevant code is deployed. An author who only shared an announcement is intentionally excluded. An incoming contact alone does not qualify that author. Refresh after completion.

## Test setup

- A = author. B = participant. C = outsider first, then contact-only participant. Use different browser profiles/incognito sessions for the three KSE accounts. Different tabs in the same browser profile normally share the same login.
- Publish profiles for A/B/C before the main flows. Check actual KSE Slack IDs; the app does not verify ownership.
- Use a unique event title for each independent case, prefixed `[TEST-FB-CASE-ID]`. Reuse an event only when testing its edits/transitions deliberately.
- Prefer flexible/undated events for immediate tests: authors can mark them finished without waiting. For scheduled tests use Kyiv dates and HH:mm, with the start at least two minutes ahead and the end a few minutes later.
- Record the account, event URL, browser/device, expected result, actual result and screenshot for failures. A failed browser action is not automatically a failed save: reload once and inspect the saved state before retrying.
- These are synthetic test outcomes, not evidence of real attendance. Exclude team testers from research metrics using the configured internal test-user IDs and the report's excluded-user list. A `[TEST]` title alone does not exclude a PostHog event because titles are not sent there.

## Main multi-person journey: create → interest/contact → finish → feedback

| Step | Who and action | Expected result |
| --- | --- | --- |
| 1 | A publishes a flexible event, final interested checkbox OFF. | Published immediately; 0 interested; A is clearly the creator, not a participant. |
| 2 | B opens it and chooses I'm interested, then repeats the action/reloads. | B appears once; count = 1, no duplicate participation. |
| 3 | B chooses A's contact link or name. | One contact page immediately offers Slack app, web and Back to event. |
| 4 | B opens Slack. Return to the event. | The right workspace/person opens when browser/OS permits; no automatic message. A requested handoff is not proof of a sent message. |
| 5 | C opens `/events/EVENT-ID/check-in` before joining/contacting. | Not found / no accessible form for an outsider. |
| 6 | C uses A's contact page and selects app/web, without joining. | The contact request is recorded with JavaScript enabled; C stays absent from the interested list. C can now access Update plans. |
| 7 | B optionally saves Update plans: Contacted Yes, today's valid Kyiv date, Agreed Yes. | Saved; final attendance questions are not available yet. |
| 8 | A chooses My posts → Mark finished. | Finished state; no new joining/contact handoffs; participants can give final feedback. |
| 9 | B and C reload Events. | Feedback panel above tabs; optional popup in a fresh tab session; direct event CTA available. |
| 10 | A opens the finished event without ever joining or initiating contact. | No author-only final feedback access. Receiving B/C's contact is not enough. |
| 11 | B submits Contacted Yes, Agreed Yes, attendance With KSEMatch company; optional ratings/comment. | Final response saved. Date is optional in final feedback. |
| 12 | C submits Contacted No, attendance Did not attend, no optional fields. | Negative outcome accepted; C's reminder disappears too. |
| 13 | B opens the form again and edits the answers. | One latest response for B/event, higher revision; other people's responses unchanged. |

This app does not automatically match, assign pairs, send invitations, send Slack messages or register attendees with an organiser. People choose whom to contact. Interest is not a ticket, reservation, agreement or proof of attendance.

## Participation and post lifecycle cases

| ID | Run this flow | Expected result |
| --- | --- | --- |
| P01 | New/hidden profile → Post an event. | Profile completion/publication requested before posting; saving returns to the posting form. |
| P02 | A publishes with interested OFF; B joins and contacts A; A finishes. | B qualifies for feedback. A does not qualify just for posting/receiving contact. |
| P03 | A publishes with interested ON, saves the editor again with it still ON, then finishes. | A is counted once and qualifies for final feedback. |
| P04 | A opts in, later unchecks it in the editor or withdraws on the event, then finishes. | A disappears from active interested counts but retains historical feedback eligibility. |
| P05 | B joins → withdraws → joins again before the start. | Counts 1 → 0 → 1; no duplicate person. A past withdrawal still qualifies for feedback if B stays withdrawn. |
| P06 | C contacts A without joining, then A finishes. | C can give feedback but is not counted as currently interested. Tracking requires the contact request to reach the server; direct Slack activity outside the app is not recorded. |
| P07 | Outsider never joins or selects a contact option; tries another user's feedback URL. | No feedback access and no reminder. |
| P08 | B records Update plans with Contacted Yes, valid date and Agreed Yes; reopens and changes Contacted to No. Keep Helped blank/No. | Date/agreement hide and clear; save succeeds; reopening shows No without stale values. |
| P09 | Update plans: Contacted Yes with no date or a future/out-of-range date. | Clear validation error; previous saved response retained. |
| P10 | A creates a future dated event. Before its start, try to finish it. | Mark finished is unavailable/rejected. Editing/cancellation remain possible. Final feedback is unavailable. |
| P11 | A sets a near-future start AND end; B joins before start. Allow start to pass. | New interests close after start. With a known future end, final feedback stays closed until the end or an allowed creator completion. |
| P12 | Allow P11's end to pass and reload as B. | Feedback opens automatically without A pressing Mark finished; reminder/CTA appear. |
| P13 | Event start passes but no end is set. | No automatic final feedback. An author can Mark finished after the start; a maintainer must confirm completion for curated events. |
| P14 | Flexible event with no start/end → A uses Mark finished. | Final feedback opens immediately for eligible people. Merely leaving it undated does not open feedback. |
| P15 | A cancels a future/flexible event before anyone joins. | Cancelled label; no joining/contact or attendance feedback. Do not expect cancellation itself to open a feedback form. |
| P16 | B joins/contacts and saves plans; A then chooses Cancel plan. | No final feedback/reminder; old plan data is not silently erased. Opening a saved form cannot bypass cancellation. Cancelled flexible posts may remain listed with their cancelled label. |
| P17 | A edits a post in two tabs. Save tab 1, then save stale tab 2. | Tab 2 reports a stale-change conflict and cannot overwrite tab 1 or change interest/poster state. Reload before retrying. |
| P18 | A finishes/cancels; revisit the old edit page and try to save. | Closed post cannot be edited/reopened through a stale form. B/C cannot edit, cancel or finish A's event. |
| P19 | B hides their profile while interested. | Active interest is withdrawn and B disappears from public lists; history-based feedback remains available after the event ends. |
| P20 | A hides their profile. | A's posts/posters disappear from normal discovery/details for others; existing participants retain their private feedback access via reminders/direct form URLs. Republish restores normal visibility. |
| P21 | Review Delete account warning. Only with disposable accounts: delete an author with a test post and responses. | Warning explains own posts/posters and other people's dependent responses. Actual deletion cascades to those records; it can change research totals. Skip destructive testing with real accounts/posts. |

## Final feedback outcomes and validation

Use a finished event that the test account joined/contacted. Each independent case can use a fresh event, or explicitly edit the prior response when stated.

| ID | Answers/actions | Expected result |
| --- | --- | --- |
| F01 | Contacted No; Did not attend; ratings/comment blank. | Saves successfully. Unsuccessful/non-attendance answers are valid. |
| F02 | Contacted No; Attended alone. | Saves successfully; no requirement to pretend contact happened. |
| F03 | Contacted Yes; Agreed Yes; Attended with KSEMatch company. | Saves. Experience/helpfulness ratings and comment remain optional. |
| F04 | Contacted No; Attended with other company. | Saves; this is not counted as KSEMatch company. |
| F05 | With KSEMatch company + Contacted No, or Agreed No/unknown. | Rejected clearly; no final success event/response revision created for the invalid submission. |
| F06 | Contacted Yes but leave first-contact date blank in final feedback. | Allowed, unlike pre-event Update plans where Yes needs a valid date. |
| F07 | Leave Contacted or attendance unanswered. | Cannot save a complete final response; required questions are identified. |
| F08 | Save outcome With KSEMatch company and an experience rating; edit to Attended alone/Did not attend. | Hidden experience rating is cleared/ignored; it must not remain in the experience average. Helpfulness rating can remain. |
| F09 | Select each rating boundary, 1 and 5. Then leave it blank. | Valid choices save. Values outside 1–5 are rejected by server validation (automated/tampered-request check). |
| F10 | Save Ukrainian text, apostrophes, emoji, line breaks, and literal `<script>це текст</script>` as a comment. Reload/edit. | Exact readable text is retained; markup is displayed as text, never executed. Comments remain private and absent from PostHog payloads. |
| F11 | Try a comment beyond 1000 characters. | Browser limit/server validation prevents an oversized saved comment. |
| F12 | Save feedback, reopen, change a valid answer and save again. | One current response, incremented revision; confirmation shown; no renewed pending reminder. |
| F13 | Open a feedback form in two tabs. Save tab 1, then stale tab 2. | Conflict message; the newer response is not overwritten. |
| F14 | Double-click Save / resubmit the same request via browser navigation. | No duplicate final response or duplicate successful analytics for the same request ID. A genuinely new edit is allowed. |

## Reminder and walkthrough cases

| ID | Actions | Expected result |
| --- | --- | --- |
| R01 | Eligible, finished event, no response/snooze/dismissal; open Events in a fresh tab session. | Optional How did it go? popup plus a persistent panel above tabs. Give feedback goes straight to that event's form. |
| R02 | Leave without completing the form, return/reload in the same tab session. | Persistent pending panel remains; automatic popup does not repeat in that session. |
| R03 | Choose Later (24 hours), or press Escape in the popup. Reload/sign in from another browser. | That event's reminder is snoozed on the account, not just hidden in one tab. Other pending events can remain; no popup cascade. |
| R04 | After 24 hours, revisit with an unanswered, undismissed response. | Pending panel returns. Exact 24-hour boundaries are covered by the automated clock test; no need to change production DB times for a quick release test. Popup still respects the tab-session limit. |
| R05 | Choose Dismiss on a pending card. | Its reminder stays dismissed; the event's Give or update feedback button still allows answering later. |
| R06 | Complete a response from any entry point. | No pending reminder after reload; the event button remains for editing. |
| R07 | Several events await feedback; choose See all. | Default shows up to 3 cards; See all shows all due forms. Each link goes to the right event. |
| R08 | Open Show me around, including when feedback is due. Go through all 5 steps. | Explicit tour has priority over automatic feedback popup. Step 5 says Leave feedback after the event and shows a non-editable preview with four outcomes. It saves no feedback. |
| R09 | Complete/skip the tour; reopen it later. | Dismissal persists, but Show me around still reopens it. Back/Next/Finish work. |
| R10 | Check every tour step at phone, desktop and short landscape sizes, with keyboard focus. | Text, preview, errors and buttons have clear gaps; wrapped buttons remain reachable. Short dialogs may scroll without overlapping content. |
| R11 | Disable JavaScript. | Persistent reminders and server feedback forms still work. Automatic popup/tour need JavaScript. Slack anchors still open, but a contact-only attempt may not be recorded; joining first avoids relying on that contact-only eligibility path. |

## Text, posters, time and contact regression

| ID | Flow | Expected result |
| --- | --- | --- |
| U01 | Publish/edit a Ukrainian profile name, event title, description and location; reload on another account/device. | Ї/Є/І/Ґ, curly/modifier apostrophes, dashes, emoji and line breaks remain readable. HTML source may escape characters as entities; visible text must be correct. |
| U02 | Picker → preview → save; edit → drop a PNG/JPEG/WebP; paste a screenshot; replace/remove → save/reload. | One image at a time; preview matches selection; replacement cancels removal; final removal persists. Original filenames are not retained as stored poster data. |
| U03 | Unsupported/corrupt image, renamed unsupported file, >5 MiB or >12 MP image. | Rejected clearly; prior stored post/poster is not partially overwritten. |
| U04 | Schedule at 18:30 Kyiv, optional valid end; reload list/details/editor. | Displays 18:30 in 24-hour format. A partial end date/time pair, invalid 24:00, past start, reversed times or ambiguous DST input is rejected. |
| U05 | Contact from the event button and from the person's name. | Same single page with app/web/back actions; Back returns to the correct event. Old handoff URLs redirect without another visible screen. |
| U06 | Open native Slack and web fallback with real KSE workspace/member IDs. | Intended workspace/person; browser permission/sign-in may be needed. No automated message or external organiser registration. |

## Controlled metric check

For one fresh event: A shares only, B joins, C selects a contact option without joining, A finishes. A never initiates contact or opts in.

| Point | Active interested count | Eligible user/event records | Final responses | Response rate | With KSEMatch company among respondents |
| --- | --- | --- | --- | --- | --- |
| Before feedback | 1 (B) | 2 (B, C) | 0 | 0% | Undefined, not 0% success |
| B submits With KSEMatch company | 1 | 2 | 1 | 50% | 100% |
| C submits Did not attend | 1 | 2 | 2 | 100% | 50% |

Interest plus contact must not double-count one person/event. Repeated joins do not inflate active people. Withdrawals stay in the feedback cohort. Sharing-only authors are excluded. These are user/event observations and self-reported outcomes, not verified unique pairs or messages. Use the existing feedback metrics query with test-user exclusions and a declared cutoff when analysing real trial data.

## Suggested split for the team

**Do alone first with your one KSE account:** the solo smoke test; posting/editing/images/UTF-8/time fields; opting yourself in/out; cancellation and completion; Update plans Yes → No; all final-feedback outcomes and edits; stale tabs; reminder snooze/dismissal; the tour and layout. For lifecycle cases written with B as the participant, use A's explicit interested checkbox when checking only timing/form behaviour. Two tabs are enough for a stale-edit conflict, but they do not represent two identities. Do not delete your real author account as part of this pass.

**Then ask one friend for the checks that require a different identity:** visibility of your post/contact from another account; shared interested counts; inability to edit/cancel another person's post; separate saved feedback; creator-only exclusion versus participant eligibility; and the effects of hiding the creator/participant profile. Repeat a fresh event with the friend acting first as outsider and then contact-only, without joining. This covers almost all multi-user behaviour with only two accounts; both people need not remain on a call throughout.

**A second friend is optional:** use A/B/C together only for the exact one-event metric table (one sharing-only author, one interested participant, one contact-only participant). Different browser windows with the same Google account do not satisfy this test.

### Small assignment to send to the first friend

1. Open my `[TEST]` event link while signed into your own KSE account. Publish your contact if requested.
2. Join, reload, withdraw and join again; confirm both of us see the correct count and only one copy of your name.
3. Open my name/contact: app, web and back options should be on one page. Verify the intended Slack workspace/person; you do not need to send a message.
4. Confirm you cannot edit/cancel my event. I will mark it finished.
5. Reload and submit feedback from your own account. Reopen it to check it saved; my answer must not overwrite yours.
6. On a second fresh test event, stay unjoined: check that feedback is unavailable before contact, then choose a Slack contact option. After I finish the event, confirm you can give feedback despite not being on its interested list.
7. If time permits, check visibility while I hide/republish my profile and confirm your existing private feedback remains accessible.

Record pass/fail and screenshots for these steps. No real attendance, public invitation or message-sending is needed for these deliberately synthetic, excluded test events. Deletion/cascade testing is optional and requires disposable accounts/data.

For each failed case record: case ID, event URL, account role, browser/device, exact actions, expected/actual result, and a screenshot. Do not include session cookies, tokens or private Slack conversations in bug reports.
