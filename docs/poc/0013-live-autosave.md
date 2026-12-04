# POC 0013: Live-mode auto-save

Status: Implemented (POC)  
Date: 2026-12-03  
Related: POC 0003, POC 0011, issue #5

## Objective

Reduce live-point loss when the user stops writing, the app closes unexpectedly,
or the Slate disconnects.

## Implemented

- `LiveSessionStore` in Core:
  - atomic save to `last-session.json.tmp`, then replace `last-session.json`
  - load returns `null` for missing or corrupt JSON
- Live page:
  - auto-saves every 2 seconds when point count changed
  - saves current points before `Start` clears the buffer
  - saves on stop, back/navigation, and disconnect
  - loads the last session on page open
- Unit tests:
  - save/load round-trip
  - overwrite behavior
  - missing file
  - corrupt file
  - no leftover `.tmp` file after success

## Data-loss behavior

| Event | Result |
|---|---|
| User stops writing | Last points saved within ~2 seconds |
| Normal Stop/Back | Saved synchronously |
| BLE disconnect | Saved and kept in memory |
| App crash | At most ~2 seconds of unsaved points |
| New live session | Previous buffer saved before clearing |
| Corrupt `last-session.json` | Ignored; app starts without crashing |

Existing page/segment files are never deleted by auto-save.

## Test

112 core tests pass.

## Deferred

- explicit continue/resume flow
- merge/separate save prompt
- pressure/thickness settings
- lost-point/latency diagnostics
- append-only journal for zero-window crash recovery
