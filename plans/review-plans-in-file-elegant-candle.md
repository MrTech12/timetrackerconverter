# Review: Traggo → TimeTagger sync tool plan

## Context

The user asked for a review of the existing implementation plan at
`need-webtool-to-send-velvet-gray.md` (Traggo → TimeTagger sync tool). The repo is still
greenfield (only `AGENTS.md` exists). I verified the plan's external-API assumptions against
the actual sources and found the schema/API understanding is accurate, but found several
internal inconsistencies and architecture gaps worth fixing before implementation starts.
This document lists the findings and the amendments to apply to the original plan file.

## Verified against source (no corrections needed)

- **TimeTagger `PUT ./records`**: confirmed request is a JSON array of records, response is
  `{accepted, failed, errors}` keyed by record key, auth via `authtoken` header, `st` is
  server-set and clients initialize it to `0.0`. Matches the plan.
- **TimeTagger `GET ./version`**: exists, useful as a connectivity/credential check.
- **Traggo schema**: `users` (`id`, `name`), `time_spans` (`id`, `start_utc`, `end_utc`,
  `user_id`, `note`, ...), `time_span_tags` (`time_span_id`, `key`, `string_value`) — GORM's
  default pluralization matches the plan's table/column names exactly, including the
  `tst.key` / `tst.string_value` query.

## Findings requiring changes

1. **Batching is specified in two places with conflicting sizes.** `SyncService` says it
   batches "e.g. 25 records per PUT"; `TimeTaggerApiClient.PutRecordsAsync` separately says
   it "batches records ... e.g. 200 at a time." Only one layer should own batching.
   **Fix:** `SyncService` owns batch size and progress reporting (since progress is reported
   "after every batch"); `TimeTaggerApiClient.PutRecordsAsync` should just PUT whatever list
   it's given in one request, no batching of its own.

2. **Fire-and-forget background sync is unsafe as described.** "kicks off `SyncService` as a
   background task" from a controller action, if done via a bare `Task.Run`, loses the
   request's DI scope (scoped services get disposed when the request ends), swallows
   exceptions, and doesn't survive app recycles.
   **Fix:** use a hosted background queue (`IHostedService`/`BackgroundService` consuming
   from a `Channel<T>`, created via `IServiceScopeFactory` per work item) — the standard
   ASP.NET Core pattern for "queue background work items." `SyncRunLogger` should capture
   exceptions from within that scope so failures aren't silently lost.

3. **`ITimeTaggerClient.GetVersionAsync` is declared but never used anywhere in the flow.**
   **Fix:** call it once at startup (or on first use) to fail fast with a clear error if the
   configured `TimeTagger:BaseUrl`/`ApiToken` don't work — this was already a stated goal
   ("fail fast at startup with a clear error if it's missing") but the plan never wires the
   version check into that check. Otherwise drop the method from the interface.

4. **Import session state mechanism is unspecified.** The wizard threads an import id through
   5 steps (upload → select user → map tags → preview → sync), with "uploaded file path +
   selected user id kept server-side, not trusted from the client" — but nothing says *where*
   that server-side state lives (ASP.NET Core `Session`, a keyed in-memory store, etc.), how
   the import id is generated, or when it's considered expired/abandoned (for the temp-file
   cleanup mentioned later).
   **Fix:** add an explicit `IImportSessionStore` (in-memory, keyed by a GUID import id
   generated on upload, same shape/lifetime as `ISyncProgressStore`) holding `{FilePath,
   UserId, importedAtUtc}`; expire and delete the temp file after a fixed idle timeout (e.g.
   1 hour) via a periodic cleanup in the same background host.

5. **`RecordMapper.Ds` construction can produce accidental tags.** Appending the raw Traggo
   `Note` as trailing free text means any `#word`-shaped substring already in the note (e.g.
   an issue reference like `#123`) becomes an unintended TimeTagger tag, since TimeTagger
   parses `#word` tokens anywhere in `ds`.
   **Fix:** note this explicitly as a `RecordMapperTests` case (assert behavior — either
   accept it as-is, since it mirrors how TimeTagger itself works, or escape/strip stray `#`
   in the note). Recommend documenting it as intentional pass-through rather than silently
   leaving it untested.

## Decisions confirmed with the user during this review

- **Still-running Traggo spans**: keep the plan's current behavior — excluded from sync,
  reported as "skipped, still running" in the preview. (TimeTagger does support running
  records via a t1/t2 convention, but the user chose not to add that scope now.)
- **Traggo spans deleted since a previous sync**: out of scope for v1. No detection of
  stale/orphaned TimeTagger records; document as a known limitation.
- **`ITagMappingStore` persistence**: use plain `Microsoft.Data.Sqlite` (same approach as
  `TraggoSqliteImportReader`), not EF Core — avoids a second data-access stack and a
  migrations story for a single small table (`TagMappings(TraggoKey, TraggoValue, Hashtag)`
  with a unique index on `(TraggoKey, TraggoValue)`).

## Amendments to apply to the original plan file

- Infrastructure section: change `TagMappingStore` from "EF Core + SQLite" to plain
  `Microsoft.Data.Sqlite` against `App_Data/app.db`, with a simple upsert query.
- Infrastructure section: remove batching from `TimeTaggerApiClient.PutRecordsAsync`'s
  description; batching stays solely in `SyncService`.
- Infrastructure section: add `IImportSessionStore` alongside `ISyncProgressStore`, and note
  the periodic cleanup responsibility.
- MVC section: change "kicks off `SyncService` as a background task" to explicitly name the
  `BackgroundService` + `Channel`-backed queue pattern, and note DI scope creation per item.
- Add a startup/first-call use of `ITimeTaggerClient.GetVersionAsync` to the fail-fast
  connectivity check already described in the MVC section intro.
- Tests section: add a `RecordMapperTests` case covering a note containing a `#`-shaped
  substring, asserting the (now-decided) intended behavior.

## Verification

No code changes are made by this review itself. Once these amendments are folded into the
original plan and implementation begins, verification follows the original plan's
Verification section (`dotnet build`, `dotnet test`, manual wizard walkthrough against a real
Traggo export and a local TimeTagger instance).
