-- Run as the database owner after migration 15 and after deploying the two static posters.
-- Existing rows from the earlier inserts keep their details and receive the poster path.
BEGIN;

INSERT INTO ksematch."Events" (
    "Id", "Title", "Description", "Category", "Location", "SourceUrl",
    "ImagePath", "StartsAt", "EndsAt", "IsPublished", "IsCancelled", "CreatorId"
)
VALUES
(
    '253e65ff-9af9-4106-8c01-2e197ff5c215',
    'Науковий семінар Факультету комп’ютерних наук: ШІ для біомедицини',
    $seminar$Як штучний інтелект допомагає лікарям і біологам читати біомедичні зображення? 10 грудня Факультет комп’ютерних наук KSE відповість на це питання на науковому семінарі.

Лекцію проведе Дмитро Фішман — Associate Professor of Artificial Intelligence в Університеті Тарту, Visiting Associate Professor у KSE, співзасновник і науковий директор Better Medicine. На прикладах мікроскопії, гістопатології та радіології він покаже, як моделі машинного навчання підтримують діагностику, пришвидшують пошук ліків проти раку й спрощують клінічні процеси.

Розберемо, як ШІ працює з різними типами зображень, автоматизує аналіз біологічних експериментів, знаходить і вимірює пухлини на КТ та інших знімках. Окремо поговоримо про те, як дослідники, лікарі, лікарні й індустрія разом перетворюють дослідження на інструменти для лікарської практики.$seminar$,
    1, -- Academic
    'Онлайн, у Zoom. Посилання надішлють після реєстрації.',
    'https://docs.google.com/forms/d/e/1FAIpQLSdxyYlZr3DoNoPc7UgjnLyPFBEHfDiFBpNpyp9B9gj-dMA-tA/viewform',
    '/images/events/ai-for-biomedicine.png',
    TIMESTAMP '2026-12-10 17:00' AT TIME ZONE 'Europe/Kyiv',
    TIMESTAMP '2026-12-10 18:20' AT TIME ZONE 'Europe/Kyiv',
    TRUE, FALSE, NULL
),
(
    '9840c55a-0ae8-4ee7-a934-2e11195ae52b',
    'Ukraine’s EU Accession Path',
    $panel$To mark Ireland’s Presidency of the Council of the European Union, the Embassy of Ireland in Kyiv and KSE are hosting a panel discussion on Ukraine’s path to EU membership. Guests include representatives of embassies and government institutions.

Students, faculty, staff, and the wider KSE community are invited. The discussion will be held in English.

11:15–11:45 — Coffee and networking
13:30 — Lunch for all participants$panel$,
    1, -- Academic
    'ICU Event Hall, KSE Dragon Capital Building',
    'https://forms.gle/bAGgiTnMSXgCCdhPA',
    '/images/events/ukraine-eu-accession.jpg',
    TIMESTAMP '2026-12-08 11:15' AT TIME ZONE 'Europe/Kyiv',
    TIMESTAMP '2026-12-08 13:30' AT TIME ZONE 'Europe/Kyiv',
    TRUE, FALSE, NULL
)
ON CONFLICT ("Id") DO UPDATE
SET "ImagePath" = EXCLUDED."ImagePath",
    "UpdatedAt" = CURRENT_TIMESTAMP,
    "Revision" = "Events"."Revision" + 1
WHERE "Events"."CreatorId" IS NULL
  AND "Events"."ImagePath" IS DISTINCT FROM EXCLUDED."ImagePath";

SELECT "Title", "ImagePath", "IsPublished",
    "StartsAt" AT TIME ZONE 'Europe/Kyiv' AS "StartKyiv",
    "EndsAt" AT TIME ZONE 'Europe/Kyiv' AS "EndKyiv"
FROM ksematch."Events"
WHERE "Id" IN ('253e65ff-9af9-4106-8c01-2e197ff5c215', '9840c55a-0ae8-4ee7-a934-2e11195ae52b')
ORDER BY "StartsAt";

COMMIT;
