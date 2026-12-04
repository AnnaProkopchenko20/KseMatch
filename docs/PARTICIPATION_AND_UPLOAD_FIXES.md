# Participation, check-in and poster fixes

Prepared on 4 December 2026 on `feature/participation-upload-fixes`.

## Behaviour

- Posting is sharing an announcement, not a declaration of attendance. The final **I'm interested in going too** checkbox defaults off. It also reflects the saved active interest when editing.
- Checking it adds the author to the ordinary interested list. Unchecking it withdraws interest. The post, poster and optional interest transition commit together, with the normal DB usage event. PostHog captures an interest transition only when the database reports one; repeated checked saves do not inflate interest counts.
- Authors can also use **I'm interested / Withdraw interest** on the event page, subject to the same schedule/profile rules as everyone else. Creator contact remains available separately from the list.
- Authorship alone no longer grants check-in/feedback eligibility. Eligibility is an interest record (including a withdrawal) or an outgoing contact attempt. Merely receiving a Slack handoff does not automatically qualify the author. A previously interested author remains eligible after withdrawing, like every other withdrawn member.
- Existing author-only feedback is not deleted. It is outside the report's eligible cohort unless the author also has an interest/contact record. `09-feedback-metrics.sql` already uses this rule; it does not need an author UNION.
- **Update plans: Contacted Yes → No** clears the dependent date/agreement on the server. Hidden fields are also disabled in the browser. Old values, including malformed hidden dates, cannot block a No answer. Inconsistent explicit claims of attending together still fail validation.
- **Delete account** now explains permanent deletion of owned posts/posters and other members' dependent interests/check-ins/feedback, before the DELETE confirmation. Separate external analytics cleanup remains explained.
- Posting uses separate dates and explicit **HH:mm** time fields, interpreted in Kyiv time. Examples: 09:00, 18:30, 23:45. End date/time must both be present or both blank. Ambiguous/nonexistent DST times are rejected. Existing display helpers already use 24-hour time.
- Posters can be attached using the picker, dropping one file onto the marked area, or pasting an image while focused within the form. Preview, clear, replacement and removal are supported. Ordinary text paste is preserved. Image URLs are not fetched. Existing server size/content validation and image optimization are unchanged.

## Validation

- Release test suite: **188 passed**, one real PostgreSQL integration test skipped because no disposable development connection is configured.
- Release publish completed successfully.
- Headless Edge: 44 page/viewport checks at 320, 390, 768 and 1440 px; guided tour, date toggle, image preview, publication and authenticated poster delivery passed.
- Additional browser interactions: file drop, image clipboard events, rejected file types/multiple files, ordinary text paste, preview clearing, persisted WebP, replacement/removal, author opt-in and hidden check-in controls passed. Native OS clipboard/file-manager handoffs remain a short manual deployment check.
- HTTP regression verifies that submitting Contacted=No with an old invalid date and Agreed=Yes succeeds and stores null dependent answers. Posting tests cover 18:30, rejection of AM/PM and 24:00, plus Kyiv-to-UTC conversion.
- The optional PostgreSQL integration test now checks the atomic checkbox path, stale-write protection and transition deduplication. It also executes the actual report query on two finished test posts: two eligible user/event records, one final response, 50% response rate, and 100% together among respondents. A sharing-only author is excluded; contact plus interest is counted once. **This SQL fixture was added but was not executed locally**, because that integration test is skipped.

## Deployment

No schema migration, new environment variable, image service or registration is required for these fixes. The deployment must already include community posting migration 11 and its runtime grants. Do not apply schedule-backfill script 10 as part of this change.

The implementation is prepared locally; it has not been committed, pushed or deployed by this change.

## Navigation

The existing production navigation is retained. The design proposal is outside the repository and is not part of this release.

## Quick deployment checks

1. Publish once with the final checkbox off: zero interested from the author, creator contact still visible to another account. Finish: no author-only feedback reminder.
2. Publish with the checkbox on: exactly one interested. Save/edit again: still one. Withdraw: zero active, historical feedback eligibility retained.
3. Save Contacted=Yes with date/agreement, reopen, change to No and save. Reload: No, no stale dependent answers and no error.
4. Drop a real image from the file manager; paste a screenshot with Ctrl+V. Replace/remove, save and reload. Try invalid/oversized files too.
5. Enter 18:30 and confirm 18:30 on details/list/edit; check on a phone and in a browser configured for a 12-hour locale.
6. Review the expanded deletion warning without deleting a real account. Use disposable accounts to verify cascades only when needed.
