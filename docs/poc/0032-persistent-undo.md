# POC 0032: Persistent editing undo/redo

Status: Implemented (POC)  
Date: 2026-12-07  
Related: issue #47, #7

## Implemented

- `EditHistoryDocument` with schema version, page ID, undo snapshots, redo snapshots.
- `EditHistoryStore`:
  - missing file returns null
  - atomic JSON save
  - future schema rejected
- Editor:
  - loads history when opening a page
  - saves history after document-changing operations and on unload
  - caps undo/redo history at 50 snapshots
- validates history page ID on load
- can clear history from the editor and deletes the history file
- Stored under:
  ```text
  %LOCALAPPDATA%\WritingPad\edit-history\<pageId>.json
  ```

## Test

- Core tests for history round-trip, missing file, and future schema.
- 169 core tests pass.
- WinUI build succeeds.

## Not included

- automatic history compaction beyond the 50-snapshot cap
- per-operation labels
- point-level editing

