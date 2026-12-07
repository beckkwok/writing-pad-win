# POC 0025: Notebook backup, restore, and migration

Status: Implemented (Core POC)  
Date: 2026-12-07  
Related: issue #51, ADR-0012

## Implemented

- `notebooks.json` is included in backup bundles.
- Restore includes notebook metadata and page membership.
- Storage migration rewrites `notebooks.json` through `NotebookStore`.
- Migration result reports migrated notebook count.
- Older backups without notebooks remain valid.

## Test

- Backup/restore round-trip includes notebooks.
- Migration preserves notebooks.
- 147 core tests pass.
