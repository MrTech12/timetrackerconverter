# Traggo → TimeTagger sync tool

## Context

The repo currently only has `AGENTS.md` (C# / .NET 10 ASP.NET Core MVC, `SLNX` solution, code under `src/`, projects named `timetrackerconverter.<GOAL>`, UI separated from business logic). The goal is a web tool that takes a Traggo (traggo/server) SQLite export, lets the user map Traggo's key/value tags onto TimeTagger's plain `#hashtag` description convention, and pushes the resulting time entries into a TimeTagger server via its public web API.

Traggo stores time tracking as **time spans** (start/end + a note + a list of key/value tags) per user, in a GORM-backed SQLite file with tables `users`, `time_spans`, `time_span_tags`, `tag_definitions` (confirmed from `traggo/server`'s `model/*.go`). TimeTagger's public API (`docs/docs/webapi.md` in `almarklein/timetagger`) exposes `GET/PUT records` at `<base>/api/v2/records`, authenticated via an `authtoken` header (an api-token that doesn't expire), where a record is `{key, t1, t2, ds, mt, st}` — `t1`/`t2` are Unix timestamps, `ds` is free text where `#word` tokens are treated as tags, and `st` must be `0.0` for new records.

Decisions confirmed with the user:
- The user picks which Traggo user's data to sync (files can contain multiple users).
- Sync is idempotent: each TimeTagger record's `key` is derived deterministically from the Traggo time span id, so re-running a sync updates existing records instead of duplicating them.
- Tag conversion is **not** a fixed format — the app shows a mapping page after import where the user assigns a TimeTagger hashtag to each distinct Traggo tag (key, or key+value) found in their data.
- Tag mappings and the TimeTagger connection (base URL + api-token) are persisted locally so future syncs reuse them.

## Solution layout

```
timetrackerconverter.slnx
src/
  timetrackerconverter.MVC/            # presentation only: controllers, views, DI wiring
  timetrackerconverter.Core/           # domain models + business logic, no I/O
  timetrackerconverter.Infrastructure/ # Traggo sqlite reader, TimeTagger HTTP client, local app storage
  timetrackerconverter.Test/           # xUnit tests for Core + Infrastructure
```

This keeps UI and business logic separate per `AGENTS.md`, and isolates I/O (file/DB/HTTP) in `Infrastructure` behind interfaces defined in `Core`, so `Core` stays unit-testable without a real sqlite file or network.

## Core project (`timetrackerconverter.Core`)

- **Domain models**: `TraggoUser`, `TraggoTimeSpan { Id, UserId, StartUtc, EndUtc?, Note, Tags: IReadOnlyList<TraggoTag> }`, `TraggoTag { Key, Value }`, `TimeTaggerRecord { Key, T1, T2, Ds, Mt, St }`, `TagMapping { TraggoKey, TraggoValue, Hashtag }`, `TimeTaggerSettings { BaseUrl, ApiToken }`.
- **Interfaces** (implemented in Infrastructure): `ITraggoImportReader` (open an uploaded file, list users, list distinct tags for a user, list time spans for a user), `ITimeTaggerClient` (`GetVersionAsync`, `PutRecordsAsync`), `ITagMappingStore` (get/save `TagMapping`s).
- **`RecordMapper`**: pure function `TraggoTimeSpan + IReadOnlyDictionary<(Key,Value), Hashtag> → TimeTaggerRecord?`.
  - Returns `null` (excluded) for time spans with no `EndUtc` (still running) — these can't be represented since TimeTagger requires `t2`; surfaced to the user as "skipped, still running" in the preview.
  - `Key` = a stable, sanitized string built from the Traggo time span id (e.g. `"traggo-{id}"`), so re-sync overwrites the same TimeTagger record.
  - `Ds` = the mapped hashtags (deduped, one per distinct tag) joined with spaces, followed by the Traggo note as trailing free text. Tags with no mapping entry fall back to a sensible default (`#key` or `#key_value`) so the preview never silently drops a tag.
  - `T1`/`T2` = Unix seconds from `StartUtc`/`EndUtc`. `Mt` = current Unix time. `St` = `0.0`.
- **`SyncService`**: orchestrates `ITraggoImportReader` → `RecordMapper` → `ITimeTaggerClient.PutRecordsAsync`, returns a result with per-record accepted/failed/error status keyed back to the Traggo time span id.
  - Owns batching exclusively: sends records to TimeTagger in small batches (e.g. 25 records per `PUT` call to `ITimeTaggerClient.PutRecordsAsync`) instead of one large request, to avoid overloading the TimeTagger server. Batch size is decided in exactly one place.
  - Takes an `IProgress<SyncProgress>` (`SyncProgress { TotalSpans, BatchIndex, BatchCount, AcceptedSoFar, FailedSoFar }`) and reports after every batch, so callers (the web UI, logging) can show live progress instead of waiting for the whole sync to finish.

## Infrastructure project (`timetrackerconverter.Infrastructure`)

- **`TraggoSqliteImportReader`** (`ITraggoImportReader`): opens the uploaded file read-only via `Microsoft.Data.Sqlite` (`Mode=ReadOnly`). Before trusting it, verifies the expected tables/columns exist (`users`, `time_spans`, `time_span_tags`) and rejects the file otherwise. Queries:
  - users: `SELECT id, name FROM users`
  - distinct tags for a user: `SELECT DISTINCT tst.key, tst.string_value FROM time_span_tags tst JOIN time_spans ts ON ts.id = tst.time_span_id WHERE ts.user_id = @userId`
  - time spans for a user: join `time_spans` + `time_span_tags`, grouped by span id.
- **`TimeTaggerApiClient`** (`ITimeTaggerClient`): typed `HttpClient` wrapper, base address = `TimeTagger:BaseUrl` from configuration + `/api/v2/`, sets the `authtoken` header per request from `TimeTagger:ApiToken` (bound via `IOptions<TimeTaggerOptions>` from `appsettings.json`, so the connection is deployment config rather than something edited through the web UI — keep the real token out of source control via `appsettings.Development.json`/user secrets/environment overrides as usual for this kind of secret). `GetVersionAsync` calls `GET ./version` and is used once at app startup as a fail-fast connectivity/credential check. `PutRecordsAsync` sends exactly the list of records it's given in one `PUT` and returns the parsed `accepted`/`failed`/`errors`.
- **`TagMappingStore`** (`ITagMappingStore`): a small local SQLite database (`App_Data/app.db`, separate from any uploaded Traggo file), accessed via plain `Microsoft.Data.Sqlite` (same approach as `TraggoSqliteImportReader`) holding just a `TagMappings(TraggoKey, TraggoValue, Hashtag)` table with a unique index on `(TraggoKey, TraggoValue)`, upserted on save.
- **`IImportSessionStore`**: in-memory store (`ConcurrentDictionary<importId, ImportSession>`, `ImportSession { FilePath, UserId?, ImportedAtUtc }`) created on upload with a new GUID import id, read/updated across the wizard steps (select user, map tags, preview, sync) instead of trusting client-submitted file paths/user ids. A periodic cleanup (in the same background host as below) deletes the temp file and evicts entries idle longer than a fixed timeout (e.g. 1 hour).
- Uploaded Traggo files are written to a per-import temp folder (not under `wwwroot`), validated (extension + size limit + the table-existence check above), and deleted once a sync completes or the import session expires.
- **`IImportSessionStore`**: in-memory store (`ConcurrentDictionary<importId, ImportSession>`, `ImportSession { FilePath, UserId?, ImportedAtUtc }`) created on upload with a new GUID import id, read/updated across the wizard steps (select user, map tags, preview, sync) instead of trusting client-submitted file paths/user ids. A periodic cleanup (in the same background host as below) deletes the temp file and evicts entries idle longer than a fixed timeout (e.g. 1 hour).
- **`SyncRunLogger`**: writes a durable per-run log file to `App_Data/logs/sync-{importId}-{timestamp}.log` (plain rolling file logging, e.g. via `Microsoft.Extensions.Logging` file provider or a minimal custom `TextWriter`-based logger — no extra service dependency needed). Records the total span count found, each batch sent (size, accepted/failed counts), and the full error detail for every failed span, so the run's history survives even if the browser tab is closed. Also captures unhandled exceptions from the background sync so failures are never silently lost.
- **`ISyncProgressStore`**: in-memory store (`ConcurrentDictionary<importId, SyncProgress>`) updated by `SyncService`'s `IProgress<SyncProgress>` callback while a sync runs in the background, so the web UI can poll for live status.

## MVC project (`timetrackerconverter.MVC`)

Wizard-style flow, one controller (`ImportController`) driving an import identified by a GUID id that threads through the steps via `IImportSessionStore` (uploaded file path + selected user id kept server-side, not trusted from the client):

The TimeTagger connection (base URL + api-token) comes from `appsettings.json`/`IOptions<TimeTaggerOptions>` (see Infrastructure section), not a web page. The app calls `ITimeTaggerClient.GetVersionAsync` once at startup (or on first app access) as a fail-fast connectivity/credential check, confirming the configured base URL/token actually work before any wizard step is reachable. If this check fails, the app should report a clear error message and prevent access to the import flow.

1. **Upload** (`GET /Import` renders the upload form, `POST /Import` accepts the `.sqlite` file — upload itself is POST-only) — on success, redirect to user selection.
2. **Select user** (`GET/POST /Import/SelectUser`) — lists Traggo users found in the file.
3. **Map tags** (`GET/POST /Import/MapTags`) — lists distinct tags used by that user's time spans; each row is an editable hashtag input, pre-filled from any existing `TagMapping` (matched by key+value) or a suggested default; saving persists via `ITagMappingStore`.
4. **Preview** (`GET /Import/Preview`) — shows the total number of time spans found in the Traggo import (and how many will be skipped as still-running), plus the computed `TimeTaggerRecord`s (via `RecordMapper`) with mappings applied, and offers a confirm button.
5. **Sync** (`POST /Import/Sync`) — enqueues a work item (importId) onto a `Channel<Guid>`-backed queue consumed by a `BackgroundService` (the standard ASP.NET Core "queue background work items" pattern), so `SyncService` runs with its own `IServiceScopeFactory`-created DI scope instead of a bare `Task.Run` off the request's scope. `SyncRunLogger` captures any exceptions from within that scope so failures are never silently lost. The request returns immediately instead of blocking on a potentially long batched sync, and redirects to a status page.
6. **Sync status** (`GET /Import/SyncStatus`) — polls `ISyncProgressStore` (simple AJAX polling, refreshed every second or two) to show a live progress bar ("batch 4/12, 87 accepted, 3 failed so far"). Once complete, shows the final results: a clear list of **unsuccessful spans** (Traggo id, time range, TimeTagger error message) separate from the successful ones, and a link to the full run log file. Cleans up the temp uploaded file once the sync finishes.

## Tests (`timetrackerconverter.Test`)

- `RecordMapperTests`: tag mapping (with/without value, unmapped fallback), running-span exclusion, key determinism across repeated calls, timestamp conversion. Includes a case asserting that a note containing a `#`-shaped substring (e.g. an issue reference like `#123`) passes through as-is into `Ds` and is treated as a tag by TimeTagger — this is intentional, matching how TimeTagger itself parses `#word` tokens anywhere in the description, with no special escaping applied.
- `SyncServiceTests`: orchestration against mocked `ITraggoImportReader`/`ITimeTaggerClient`/`ITagMappingStore`, verifying results are correctly attributed back to Traggo ids, that TimeTagger `accepted`/`failed`/`errors` are surfaced, that records are sent in the configured small batch size, and that `IProgress<SyncProgress>` is reported once per batch with correct running totals.
- `TraggoSqliteImportReaderTests`: run against a small hand-built fixture `.sqlite` (checked into the test project, built from the confirmed schema: `users`, `time_spans`, `time_span_tags`) covering multiple users, tagged and untagged spans, and one running (no `EndUtc`) span.
- `TimeTaggerApiClientTests`: using a fake `HttpMessageHandler`, verifying the `authtoken` header is set, the request URL/method match the documented API, and response `accepted`/`failed`/`errors` are parsed correctly.

## Verification

- `dotnet build` the solution.
- `dotnet test` for the full suite above.
- Manually run `timetrackerconverter.MVC` (`dotnet run`), walk the wizard against a real Traggo sqlite export and a local/self-hosted TimeTagger instance, confirming:
  - the preview shows the correct total span count,
  - records appear correctly tagged in TimeTagger,
  - the sync status page shows live batch-by-batch progress,
  - a deliberately-broken record (e.g. bad token mid-run, or an invalid record) shows up in the unsuccessful-spans list with its error, and the run log file in `App_Data/logs` records the same detail,
  - re-running the same import updates rather than duplicates existing records.
