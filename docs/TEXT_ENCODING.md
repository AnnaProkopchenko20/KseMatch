# Ukrainian text and UTF-8

The HTML layout and Razor responses already use UTF-8. Profile, event and feedback forms now declare `accept-charset="UTF-8"` explicitly. EditorConfig requests UTF-8 for source, SQL and documentation files. The application retains Unicode text; it does not transliterate Ukrainian or apply speculative re-encoding to saved strings.

HTTP regression tests cover Ukrainian profile names, event titles/descriptions/locations, multipart fields with and without explicit charset headers, save/edit/reload, feedback comments, emoji, apostrophes, dashes and line breaks. HTML escaping is retained: literal markup remains text. The optional PostgreSQL integration test also contains Ukrainian round-trip assertions, but is skipped without a disposable development database.

Read SQL files explicitly as UTF-8 before copying them into Neon:

```powershell
Get-Content -LiteralPath '.\scripts\database\YOUR-REVIEWED-SCRIPT.sql' -Raw -Encoding UTF8 | Set-Clipboard
```

The placeholder must be replaced with the actual reviewed script. Existing SQL copy commands in the release docs now specify this encoding. Omitting it can misread UTF-8 files in older Windows PowerShell environments.

To inspect the database/session encodings without changing data:

```sql
SHOW server_encoding;
SHOW client_encoding;
```

UTF8 is expected. Already corrupted imported characters are stored text, even when the database is UTF-8. They need a targeted correction against the real event export/source; changing a charset header cannot reconstruct missing text. Do not apply a blanket Latin-1/UTF-8 conversion to every event, because valid Ukrainian can be damaged.

No database schema migration is needed for the form/source settings.
