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
  - keeps undo/redo bounded by the in-memory stacks
- Stored under:
  ```text
  %LOCALAPPDATA%\WritingPad\edit-history\<pageId>.json
  ```

## Test

- Core tests for history round-trip, missing file, and future schema.
- 169 core tests pass.
- WinUI build succeeds.

## Not included

- history compaction
- per-operation labels
- point-level editing
