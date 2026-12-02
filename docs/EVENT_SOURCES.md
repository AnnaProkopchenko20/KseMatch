# Events from the supplied Forms prototype

Source: the local `Form 2 - Choose Event - Google Forms.pdf` export supplied by the team. No form responses, email addresses or student records were imported. Six announcement images were extracted into wwwroot/images/events. The structured public source records are in events-from-forms.json; the corresponding optional seed script is scripts/database/03-events-from-forms.sql.

| Source event | Imported status | Details still requiring confirmation |
|---|---|---|
| F1 club: Abu Dhabi Grand Prix viewing | Draft | Year, start/end time, offline/online arrangements; source says 6 December, Feofaniia terrace or online |
| A second birth for the Sine-beta process | Published, past | Poster specifies 2 December 2026, 16:30-17:30; KSE Obolon building 3, room [3.1]; supplied registration link retained |
| Cinema: Ebenezer | Draft | Choose an actual screening, date/time/venue; source only says in cinemas since 12 November |
| Temporarily Permanent exhibition | Draft | Pick a visit date/year; source says until 6 December, Wed-Sun 11:00-18:00, Museum of the Ukrainian Diaspora |
| Underground Stand-Up, 3 / 5 / 6 December | Three drafts | Confirm year, end time, exact venue and booking source; supplied start is 19:00 |
| 35 Years of Dignity. Unity | Draft | Confirm year, end time and official source; supplied start is 5 December, 17:00, National Philharmonic |
| Crystal Ice Rink | Draft | Select a specific visit date/time; source says daily until 1 February 2027, River Mall |
| KSE Garage Sale | Draft | Year, exact venue and time; source says 18 December, further details later |

The SQL uses stable UUIDs and ON CONFLICT DO NOTHING, so rerunning it does not undo manual curation. Update through an authorised maintainer connection; runtime credentials cannot edit Events. A published record needs a complete start/end schedule. Store the actual offset or UTC and display in Kyiv time. Source images contain tiny embedded text, so the app repeats title, when, where and description as readable HTML.

The fact an event appears in the prototype is not independent verification that it is still scheduled. Confirm the current announcement/organiser before promoting it, including permission to reuse its supplied image. Mark cancelled events explicitly. KSEMatch interest is not official event registration.
