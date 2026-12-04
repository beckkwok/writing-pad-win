# POC 0013: Live-mode auto-save

Status: Implemented (POC)  
Date: 2026-12-03  
Related: POC 0003, POC 0011, ADR-0010, issue #5

## Objective

Reduce live-point loss when the user stops writing, the app closes unexpectedly,
or the Slate disconnects.

## Implemented

- `LiveSessionStore` in Core:
  - atomic save to `last-session.json.tmp`, then replace `last-session.json`
  - load returns a result code: `Missing`, `Loaded`, `Corrupt`, or `Unreadable`
  - corrupt/unreadable results carry the exception and are logged by the UI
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

## Unsaved-page prompts

Live points are auto-saved to `last-session.json`, but they are not a page yet.
The app now checks for an unsaved live drawing when the user:

- starts a new live session
- presses Back to leave live mode
- closes the app window

Prompt choices:

- **Save as page** — creates a page and marks the session saved
- **Discard** — clears the in-memory points and deletes `last-session.json`
- **Cancel** — keeps the current drawing

If a page already exists for the current point hash, the session is treated as
saved and no prompt is shown.

## Data-loss behavior

| Event | Result |
|---|---|
| User stops writing | Last points saved within ~2 seconds |
| Normal Stop/Back | Saved synchronously |
| BLE disconnect | Saved and kept in memory |
| App crash | At most ~2 seconds of unsaved points |
| New live session | Prompt to save/discard before clearing |
| Leave live mode | Prompt to save/discard |
| Close app | Prompt to save/discard |
| Corrupt `last-session.json` | Logged and shown as a load warning; app stays usable |

Existing page/segment files are never deleted by auto-save.

## Test

114 core tests pass.

Manual UI checks:

```text
Loaded unsaved live session | 650 points
Back → "Unsaved live drawing ... before leaving live mode?"
Close → "Unsaved live drawing ... before closing the app?"
Start → "Unsaved live drawing ... before starting a new session?"
Discard → last-session.json removed
Cancel → drawing remains loaded
```

## Deferred

- explicit continue/resume flow
- merge/separate save prompt
- pressure/thickness settings
- lost-point/latency diagnostics
- append-only journal for zero-window crash recovery



