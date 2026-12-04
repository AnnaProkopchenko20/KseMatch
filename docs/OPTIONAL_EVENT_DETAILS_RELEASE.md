# Follow-up release: incomplete event details and poster sizing

This change set has since expanded to event discovery/readability and a Linux database startup fix. Use **EVENT_DISCOVERY_RELEASE.md** for the current complete commit and deployment sequence. The instructions below describe the earlier subset.

The first basic-event-flow release is already on main. The follow-up changes are local and have not been committed, pushed or deployed by the assistant. Use the following sequence to release them.

## Database update

Run the incremental EF migration in the SQL Editor as neondb_owner in each existing dev/prod database. Copy it from the repo root:

```powershell
Get-Content .\scripts\database\05-optional-event-details.sql -Raw -Encoding UTF8 | Set-Clipboard
```

Paste into Neon and run. This removes the complete-schedule CHECK and records AllowIncompleteEventDetails in EF migration history. It retains tables, users, interests, session keys, and the start/end order constraint. Existing code can run during this additive relaxation; unknown-date events become usable after the new code is deployed.

Then copy and run the updated data-only population script in each intended database:

```powershell
Get-Content .\scripts\database\03-events-from-forms.sql -Raw -Encoding UTF8 | Set-Clipboard
```

This imports/publishes the ten source IDs, including previous drafts, without inventing timestamps. It preserves existing text/dates and skips cancelled events when publishing. Rerunning deliberately republishes manually hidden source records, so do not rerun to preserve an intentional hide.

## Git recording

Run one command at a time, stopping on any error. This assumes the verified starting state: main with only these follow-up changes and nothing already staged. No force push or history rewrite is needed.

```powershell
git switch -c feature/optional-event-details

git add src/KSEMatch.Web/wwwroot/css/events.css
git commit -m "fix(ui): preserve original event poster dimensions"

git add src tests docs README.md scripts/database
git commit -m "feat(events): support published events with incomplete details"

git status --short
git push -u origin feature/optional-event-details

git fetch origin
git switch dev
git pull --ff-only origin dev
git merge --no-ff feature/optional-event-details -m "merge: integrate optional event details"
git push origin dev

git switch main
git pull --ff-only origin main
git merge --no-ff dev -m "release: support incomplete event details"
git push origin main
git rev-parse --short HEAD
```

Confirm git status is clean before promotion. In Render, use Manual Deploy > Deploy latest commit and confirm the main revision matches the printed commit. Keep production Neon/certificate settings unchanged.

## Check after deployment

- Current list includes published undated events, after dated events. The seminar remains in Past.
- Missing schedule/location/description uses confirmation/fallback text. Images and source links remain optional.
- A signed-in user can browse with an incomplete profile. A published profile is still required to join.
- Joining and Slack handoff work with unknown start/end times; cancellation and known timing still apply.
- If an end is absent, a known start moves the event into Past at that start; new interests close then. Contact remains available until a known end or cancellation, for a target still published/interested.
- Contact and agreement can be reported with an incomplete schedule. Attendance stays unavailable until the end time is confirmed and has passed.
- A blank start/end remains NULL in PostgreSQL, without placeholder midnight or fabricated future dates.
- Posters retain their intrinsic size. The PDF contains only 260x146/260x145 thumbnails; a sharper poster requires the original image.

Verification: 104 runnable tests passed; Release publish succeeded; EF reports no pending model changes. The real PostgreSQL integration case was extended for incomplete schedules but remains unrun without its development-owner connection. SQL source literals and data-only seed behavior were statically checked; neither SQL file has been executed against Neon by the assistant.
