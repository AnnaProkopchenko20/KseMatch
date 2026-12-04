# Community posting and guided tour

Signed-in KSE members can publish plans anywhere: club activities, hanging out, concerts and other events. A published display name and valid KSE Slack member ID are required first so others can reach the creator. Plans appear immediately, without an approval queue.

## Included

- Title and description, optional place and HTTPS information/registration link.
- Future start in Kyiv time with explicit 24-hour HH:mm inputs, optional end, or "Decide the time together". Ambiguous/nonexistent daylight-saving clock times are rejected.
- One optional JPEG/PNG/WebP poster up to 5 MiB and 12 megapixels. The server identifies the actual content, rejects animation/unsupported/corrupt images, applies orientation, resizes to a maximum 2400 pixels and re-encodes as WebP without copying metadata. Stored files are at most 2 MiB.
- SkiaSharp 4.159.0 and its Linux native assets perform image processing under the MIT licence. No account, registration, API key, licence key or external image-hosting service is needed.
- The optimized image is stored in PostgreSQL with the post and served through an authenticated endpoint with no-store headers. Files survive app restarts/redeploys. The original filename/file is not retained.
- Poster attachment supports the file picker, dropping a file, or pasting an image while focused inside the form. Preview/remove/replace work locally; server validation is unchanged. Only image files are attached, not image URLs. Text paste works normally.
- Creator contact is separate from the interested list and immediately available. The final "I'm interested in going too" checkbox defaults off. Checking it joins the same interested list as everyone else; creators can also join/withdraw from their event page. There is no capacity limit. Posting, poster changes and optional interest are saved in one transaction.
- My posts permits editing before the start, cancelling, and marking an undated/already-started plan finished. An end time or creator-confirmed completion opens feedback for interested members (including withdrawals) and people who attempted contact. Authorship alone does not qualify. Cancellation does not open attendance feedback.
- Revision checks prevent stale edits/actions from overwriting newer changes. Actor IDs come from the authenticated session. Curated events have no CreatorId and remain maintainer-managed.
- An optional five-step tour offers Next/Back/Skip/Finish and saves dismissal/completion on the account. “Show me around” reopens it. The tour never publishes a plan or joins one. Posting and ordinary server forms work without JavaScript; the interactive tour and local image preview need JavaScript.

## Release steps

1. Review the changes on `feature/community-posting` and run the automated suite.
2. Back up the target database. In the Neon SQL editor, as the migration owner, run `scripts/database/11-community-posting.sql` against an existing database already updated through migration 08. The script includes runtime grants and curated-row protection and can be rerun. For a new database, use updated 01 then 02 instead.
3. Deploy the reviewed code using the existing Render configuration. This feature introduces no new environment variables or services. Do not run the separate schedule-backfill script as part of this feature.
4. Run the manual scenarios below against the actual deployed service with two KSE accounts. Check that an uploaded poster survives a redeploy. Monitor PostgreSQL size because images consume the existing database quota.

If using EF database-update instead of the SQL script, rerun `02-runtime-role.sql` afterward. The app does not apply migrations or grants at startup. The database policy protects curated rows; exact ownership of user posts is enforced by the backend, not by per-user database credentials.

## Manual scenarios

1. New/hidden profile: choose Post a plan, publish a name and Slack contact, and confirm you return to the editor.
2. Publish a flexible plan with a real poster; verify its readable details, full-image link, creator contact and zero interested people from the second account.
3. Publish a dated plan using Kyiv time. Edit its description, keep the poster, replace it, then remove it. Verify correct time and image after each save.
4. From the second account, express interest twice, withdraw and join again. Counts must reflect active people once each. Contact the creator through Slack; confirm the intended profile opens.
5. Attempt another user's edit/cancel and a curated event's edit through forged requests. They must fail. Open the same editor in two tabs: after one saves, the second must show a stale-change error.
6. Try an unsupported file renamed .jpg, an image over 5 MiB, and a malformed image. No plan/partial poster should be saved.
7. Mark the flexible plan finished; feedback opens for interested/contacting participants. A creator who only shared the post is excluded; a creator who explicitly joined qualifies, including after withdrawal. A future dated plan cannot finish early. Cancel a different plan and confirm new interest is closed.
8. Hide the creator profile: the plan disappears for the second account and its poster URL stops serving content. Republish to restore visibility. Account deletion removes owned posts/posters and attached participation records.
9. Complete/skip the tour, reload and confirm the welcome prompt stays dismissed. Reopen from Show me around. Check Back, Escape, keyboard focus and mobile layout. Check posting with JavaScript disabled.

## Limits

No capacity limits, applications, approval queues, waitlists, ticket handling, automatic matching or attendance verification. No Calendar integration or new Slack API features. Interest is not a reservation or confirmed attendance. Plans without an end time require creator completion for post-event feedback. There is no automatic moderation; reports go to the configured team contact. Posters can contain personal data in their visible pixels even after metadata is removed.

Hiding a creator removes their posts from discovery and hides normal detail pages/posters from others without deleting them. Existing participants retain access to their private check-ins/feedback. Deleting the creator's account deletes owned posts and dependent participation/feedback, so aggregate research totals can change. Record analysis snapshots at the agreed cutoff. Backups now contain poster bytes and follow the same retention/deletion procedures as other database data.

Successful publish/edit/cancel/finish actions emit `post_published`, `post_updated`, `post_cancelled`, `post_finished` through the existing optional PostHog decorator. Payloads contain internal actor/event IDs, timestamps and standard environment/test properties; no post text, links or image content.
