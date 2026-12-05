# POC 0017: Backup and restore bundle

Status: Implemented (Core POC)  
Date: 2026-12-04  
Related: issue #27, ADR-0011

## Objective

Create a portable note backup and validate a restore before it touches the live
data directory.

## Implemented

- `BackupService` in Core.
- Backup bundle includes:
  - `pages.json`
  - `raw-imports/*.bin`
  - `live-segments/*.json`
  - `live/last-session.json` when present
- Excludes:
  - thumbnails
  - exports
  - logs
  - `appid.hex`
- Writes to a temporary file first; a completed existing backup is preserved as
  `<backup>.bak` instead of being deleted.
- Adds `manifest.json` with:
  - schema version
  - creation time
  - app version
  - file list
  - file size
  - SHA-256
- Restore:
  - validates manifest and schema
  - checks every file size and SHA-256
  - rejects path traversal
  - extracts into a staging directory
  - never touches the live directory directly

## Not included

- WinUI backup/restore buttons and file picker.
- Replace/merge confirmation flow.
- Atomic swap from staging into the live data directory.
- Incremental backups.

## Test

- round-trip backup/restore
- excluded files remain excluded
- checksum mismatch rejected
- missing manifest rejected

130 core tests pass.



