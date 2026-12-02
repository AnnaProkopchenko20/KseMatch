# Events from the supplied Forms prototype

Source: the local `Form 2 - Choose Event - Google Forms.pdf` export supplied by the team. No form responses, email addresses or student records were imported. Six announcement images were extracted into wwwroot/images/events. The structured public source records are in events-from-forms.json; the corresponding optional seed script is scripts/database/03-events-from-forms.sql.

| Source event | Imported status | Details still requiring confirmation |
|---|---|---|
| F1 club: Abu Dhabi Grand Prix viewing | Published, details pending | Year, start/end time, offline/online arrangements; source says 6 December, Feofaniia terrace or online |
| A second birth for the Sine-beta process | Published, past | Poster specifies 2 December 2026, 16:30-17:30; KSE Obolon building 3, room [3.1]; supplied registration link retained |
| Cinema: Ebenezer | Published, details pending | Choose an actual screening, date/time/venue; source only says in cinemas since 12 November |
| Temporarily Permanent exhibition | Published, details pending | Pick a visit date/year; source says until 6 December, Wed-Sun 11:00-18:00, Museum of the Ukrainian Diaspora |
| Underground Stand-Up, 3 / 5 / 6 December | Three published announcements, details pending | Confirm year, end time, exact venue and booking source; supplied start is 19:00 |
| 35 Years of Dignity. Unity | Published, details pending | Confirm year, end time and official source; supplied start is 5 December, 17:00, National Philharmonic |
| Crystal Ice Rink | Published, details pending | Select a specific visit date/time; source says daily until 1 February 2027, River Mall |
| KSE Garage Sale | Published, details pending | Year, exact venue and time; source says 18 December, further details later |

The SQL uses stable UUIDs and ON CONFLICT DO NOTHING for insertion, preserving curated text and timestamps. It then explicitly publishes these source IDs (except cancelled events), including previously imported drafts. Rerunning republishes a manually hidden source event, so use it deliberately. Update through an authorised maintainer connection; runtime credentials cannot edit Events. A published record can have unknown start/end times. Apply 05-optional-event-details.sql to an existing initial database before running the updated population script. Store the actual offset or UTC and display in Kyiv time. Source images contain tiny embedded text, so the app repeats title, when, where and description as readable HTML.

The fact an event appears in the prototype is not independent verification that it is still scheduled. Show missing details honestly and confirm schedules with the organiser before attending. The exported pictures are small thumbnails (260x145 or 260x146); obtain originals for sharper posters. Mark cancelled events explicitly. KSEMatch interest is not official event registration.
