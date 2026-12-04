# Curated event copy cleanup

Prepared from the current export supplied in this chat: 10 imported events, all with CreatorId null. Five starts are already populated correctly; nine end times are missing. This script repairs wording and two corrupted strings. It does not establish new schedule facts or modify participation.

Use scripts/database/12-curated-event-copy-cleanup.sql in Neon SQL Editor as the database owner. Copy the file using Get-Content -Raw -Encoding UTF8 | Set-Clipboard, with its actual path. No EF/schema migration is required. A temporary table exists only for the transaction and is dropped on commit.

The script locks the target rows, checks their IDs, titles, creator-null status and old/already-clean text, then updates Description/Location plus UpdatedAt/Revision only. Any unexpected changed text aborts the entire transaction. If the SQL editor leaves a failed transaction open, run ROLLBACK before retrying. Rerunning a successful cleanup makes no additional changes.

## New descriptions

- **35 Years of Dignity. Unity** (f46c6e73-2739-5caa-b5dd-c0f3a2763382): An orchestra concert featuring Shchedryk, big band music, jazz and folk.
- **A second birth for the Sine-beta process** (1229e702-077f-5418-b6f8-d02e0bc83b33): KSE Mathematics Seminar with Thomas Leble, Simons Professor in the Mathematics Department at KSE. A new proof of the existence of the Sine-beta point process using its statistical-physics interpretation. Location becomes: KSE Campus Obolon, Obolonska Naberezhna 19, building 3, room 3.1.
- **Cinema: Ebenezer** (5ec78ef1-f772-5c22-8e37-26f2ebe105c1): A gothic take on Dickens' A Christmas Carol. Check Kyiv cinema listings for screening dates and times.
- **Crystal Ice Rink** (f659d7d7-eda6-52f1-b972-f86c9fd0c5a4): Outdoor skating at River Mall, open daily until 1 February 2027. The announced ticket includes unlimited skating and skate rental.
- **F1 club: Abu Dhabi Grand Prix viewing** (6598ef4b-4af8-55c2-80c4-550c37dcc800): 6 December: watch the Abu Dhabi Grand Prix with the KSE F1 club at the Feofaniia terrace or online. Check the club announcement for the start time and joining details.
- **KSE Garage Sale** (6444f1ea-1d17-5203-91e3-19e85c060739): 18 December: a community garage sale at KSE. Time and the exact location will be announced. Location becomes: KSE (exact location to be announced).
- **Temporarily Permanent exhibition** (28a79249-ef1d-5d13-ab08-6804476de1f4): Until 6 December, Wednesday-Sunday, 11:00-18:00. Painting, sculpture and video art by five artists exploring life during the war.
- **Underground Stand-Up** (393fda48-3db7-51a9-8340-d8d32baf2a63): An informal evening of stand-up comedy at Underground Standup Club.
- **Underground Stand-Up** (b51ff70e-741c-5b54-a494-5e61d738da65): An informal evening of stand-up comedy at Underground Standup Club.
- **Underground Stand-Up** (f6069ff6-316d-5a9f-a0dc-b540846556e2): An informal evening of stand-up comedy at Underground Standup Club.

## Schedule limits to resolve separately

- The concert and three stand-up start timestamps remain untouched, as does the seminar's confirmed end.
- F1 has only 6 December; the garage sale has only 18 December. These are now the first words of their descriptions, but StartsAt stays null because an actual time was not supplied. The current card's structured date can therefore still say to be confirmed. Correct date-only card support needs a separate display/data change; a copy-only SQL script cannot represent a date-only value in a timestamp safely.
- Cinema/rink/exhibition announcements describe screenings/opening periods, not a selected group visit. No artificial group visit time or end is inserted.
- With this release, events with a known start and no end open feedback at midnight Kyiv time after the start date. Curated events without a start or end still need authorised maintainer confirmation of completion.

The SQL is prepared, not executed against Neon by this audit. It leaves the unrelated schedule-backfill script 10 untouched.
