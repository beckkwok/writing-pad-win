# ADR-0003: Local-first storage

- Status: Superseded by ADR-0011
- Date: 2026-12-02
- Owners: project team
- Related: ADR-0004, design doc

## Context

The Android app stores notes in a proprietary LevelDB-backed diff-sync store, with legacy SQLite `.vg` files. The rebuild needs durable local storage and optional sync without depending on the Wacom cloud or the original native library.

## Decision

Use **SQLite** as the primary local store.

Store raw pad-transfer blobs outside SQLite in a content-addressed archive:

```text
%LOCALAPPDATA%\WritingPad\
  db\writingpad.sqlite
  raw-imports\<sha256>.bin
  thumbnails\
  logs\
  exports\
```

Core tables:

- Device
- Note
- Page
- Layer
- Stroke
- Tag / NoteTag
- RawImport
- SyncState

Use UUIDs, UTC timestamps, and schema migrations.

Keep the original raw transfer bytes even after parsing. This allows replaying imports when the parser changes.

## Consequences

### Positive

- Cross-platform and well understood.
- Easy backup, inspection, and migration.
- FTS5 can support local text search.
- Raw archive allows parser regression tests.
- No dependency on Wacom's native LevelDB library.

### Negative / risks

- Not directly compatible with the Android LevelDB store.
- Need a migration/bridge strategy for old notes.
- Stroke blobs need explicit versioning.

### Follow-ups

- Define schema and migration tests.
- Build Android import/bridge tooling.
- Add a raw-import verifier.
- Add a database backup/export command.

## Alternatives considered

### Reuse the Android LevelDB diff-sync format

Rejected for v1: proprietary native format, unknown direct compatibility, high risk.

### JSON files per note

Rejected: poor concurrency, difficult indexing, weak integrity.

### LiteDB

Rejected: less portable and less familiar than SQLite.

## Links

- Design: `docs/design/0001-writing-pad-windows-design.md`
- ADR-0004: Cloud and HWR redesign

