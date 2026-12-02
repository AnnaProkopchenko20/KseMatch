# Minimal event discovery layouts

The implementation uses the supplied KSE Hub **light** reference: very pale lavender panels, rounded corners, navy text and restrained blue actions. The app retains its KSEMatch identity and independent-project notice.

All screenshots below use fabricated local preview fixtures, including dates and interested people. They are not production events or assignment measurements.

| Option | Best for | Trade-off | Status |
|---|---|---|---|
| Wide cards | Comparing date, time and full venue while retaining a short description and thumbnail | Fewer events per row | Implemented default; two columns on desktop, one on phones |
| Compact cards | Seeing more events at once | Less horizontal room for long names and venues | Visual proposal only |
| Agenda rows | Fast scanning by date and place | Less imagery and description during discovery | Visual proposal only |

## Wide cards: implemented

The whole card is one native link, including blank space. It supports keyboard Enter, opening in a new tab and normal browser navigation. There are no nested links/buttons inside a card. Date/time and full venue appear above the description and are not line-clamped. Only the summary is shortened. The event detail page separates When, Where and About this event.

![Wide cards on desktop](design/events-desktop.png)

![Wide cards on a phone](design/events-mobile.png)

![Event details on desktop](design/event-details-desktop.png)

![Event details on a phone](design/event-details-mobile.png)

## Compact cards: alternative

Three columns with no poster, keeping date and venue as labelled rows. This is a temporary preview stylesheet, not an additional runtime setting or a second implementation to maintain.

![Compact card proposal](design/option-compact-cards.png)

## Agenda rows: alternative

Full-width rows place title, date/time and venue in aligned columns. This is best if scanning many events matters more than browsing descriptions. On a phone it would stack into the same readable labelled rows.

![Agenda row proposal](design/option-agenda-rows.png)

## Verification

The implemented layout passed 42 authenticated route/viewport checks across 320, 375, 390, 768, 1024 and 1440 pixels. Checks covered horizontal overflow, broken images, unclipped schedule/venue content, full-card blank-area clicks, keyboard Enter and intrinsic poster sizing. Another 9 signed-out landing/login/privacy checks passed at 320, 390 and 1440 pixels. Desktop/phone screenshots were visually inspected. Alternative previews use injected CSS only in a separate local test browser context; they do not change production CSP or application code.
