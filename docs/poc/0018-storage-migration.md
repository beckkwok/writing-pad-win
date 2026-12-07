# POC 0018: Storage migration phase 1

Status: Partially implemented (POC)  
Date: 2026-12-04  
Related: issue #28, ADR-0011

## Objective

Migrate the current POC file layout to the versioned storage format without
touching Android/legacy data.

## Implemented

- `StorageMigrationService.MigrateAsync(root)`.
- Creates a pre-migration backup under `backups/`.
- Rewrites existing `pages.json` through `PageStore`, adding the current schema
  version.
- Rewrites existing `live-segments/*.json` through `LiveSegmentSerializer`,
  adding the current schema version.
- Leaves `raw-imports/*.bin` untouched.
- Leaves `live/last-session.json` untouched; it is a transient recovery file.
- Writes `migration.json` only after successful migration.
- Reruns are safe.
- On a corrupt live segment, migration stops and leaves the backup in place.

## Source and target

```text
Source:
  pages.json (may be unversioned)
  live-segments/*.json (may be unversioned)
  raw-imports/*.bin
  live/last-session.json

Target:
  pages.json with SchemaVersion
  live-segments/*.json with SchemaVersion
  raw-imports/*.bin unchanged
  migration.json marker
```

## Not included

- Parsed segment JSON/JSONL cache for raw `.bin` files. The target schema for
  that cache is not settled yet.
- UI migration button/progress.
- Android SQLite/`.vg`/LevelDB migration; out of scope.

## Test

- old page/live-segment JSON is upgraded and remains loadable
- backup is created
- migration is idempotent
- missing root is rejected
- corrupt live segment leaves a backup and no completion marker

140 core tests pass.

