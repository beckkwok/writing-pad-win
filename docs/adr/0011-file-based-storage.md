# ADR-0011: File-based JSON/JSONL storage; SQLite deferred

Status: Accepted  
Date: 2026-12-04  
Supersedes: ADR-0003  
Related: issue #3, POC 0005, POC 0013

## Context

ADR-0003 proposed SQLite as the primary local store. The current app is already
file-based:

- `pages.json` for page metadata and segment references
- `raw-imports/<sha256>.bin` for the original compressed pad transfers
- `live-segments/<sha256>.json` for live-session point streams
- `live/last-session.json` for live recovery
- thumbnail/image files under the local app-data directory

The current operations are simple:

- list pages
- sort by created/updated date
- search title/tags
- find the page containing a segment
- duplicate, delete, and merge pages
- write/read JSON

There are no SQL queries, `GROUP BY`, joins, transactions, or SQLite calls in
the application. The current datasets are small enough that in-memory LINQ and
file enumeration are adequate.

WILL is an export/interchange format and is not part of the local storage
decision. WILL export is not required for this project.

## Decision

Use file-based storage as the primary local store:

```text
%LOCALAPPDATA%\WritingPad\
  pages.json                 page metadata/index
  raw-imports\<sha256>.bin   original pad transfer, canonical source
  live-segments\<id>.json    live point streams
  live\last-session.json     live recovery snapshot
```

Additional rules:

1. Keep the raw `.bin` file separately. Do not embed binary pad data in JSON.
2. Store parsed stroke/point data as JSON or JSONL only as an inspectable,
   derived format. The raw `.bin` remains the source for replay.
3. Add an explicit schema version to JSON documents.
4. Write metadata snapshots atomically.
5. Do not use SQLite in the default implementation.

SQLite is deferred, not permanently rejected. Revisit only if one or more of
these become real requirements:

- full-text search with ranking
- tens of thousands of pages or segments
- concurrent writers
- transactional multi-file updates
- sync queues/conflict tracking
- complex joins or tag counts that benchmarks show are too slow

If SQLite is adopted later, it should be a derived index over file/raw data,
not the only copy of the notes.

## Consequences

### Positive

- No database dependency or ORM.
- Files are inspectable, easy to back up, and easy to debug.
- Raw pad transfers remain replayable.
- JSON/JSONL is portable across future platform shells.
- Matches the current implementation and tests.

### Negative / risks

- Whole-file rewrites for metadata updates.
- No built-in transactions or indexing.
- Large libraries may need an index or optional database later.
- Schema versioning and migration are our responsibility.

### Follow-ups

- Define the versioned JSON/JSONL schema.
- Add atomic writes and backup/restore.
- Add a file-based page/segment/tag index only if needed.
- Benchmark before making any SQLite decision.

## Related

- `src/WritingPad.Core/Pages/PageStore.cs`
- `src/WritingPad.Core/Live/LiveSessionStore.cs`
- issue #3
