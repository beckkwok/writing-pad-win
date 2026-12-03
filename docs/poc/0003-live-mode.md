# POC 0003: Live mode

Status: Implemented (POC)  
Date: 2026-12-02  
Related: ADR-0009

## Objective

Prove real-time pad-to-canvas rendering on Windows:

```text
connect -> check authorization -> switch to real-time mode
     -> subscribe 1524/1525 -> parse A2/A3/A1
     -> render points incrementally on Win2D
```

## Implemented

- `RealTimePointDecoder` in `WritingPad.Core`
  - `A2` start packet
  - `A3` lost points
  - `A1` 6-byte point records
  - BEGIN/MOVE/END/HOVER phase handling
  - Columbia Consumer compliance level 2 start timestamp
- `LiveModeSession` in `WritingPad.Windows`
  - connects to the Slate random address
  - checks/authorizes the persisted app ID
  - enables real-time notify/indicate
  - switches to `B1 01 00`
  - decodes notifications
  - returns pad to ready mode on stop
- `LiveModePage` in `WritingPad.Windows`
  - Start/Stop
  - fixed A4 page view
  - 33 ms UI batching
  - PNG export to `%LOCALAPPDATA%\WritingPad\exports\live.png`

## Verification status

The app was launched and Start was invoked, but the Slate was not advertising
and the start failed. The error-reporting bug that hid the failure was fixed.

Hardware test still required:

1. Wake the Slate.
2. Open **Live Mode**.
3. Start.
4. Write on the pad.
5. Confirm points appear while writing.
6. Stop and export `live.png`.

## Test log

### 2026-12-02 - first live session

Live mode connected and streamed points. Status reached:

```text
Live mode | 519 points
```

Stopping and exporting produced `%LOCALAPPDATA%\WritingPad\exports\live.png`.

Issue: strokes rendered much thicker than the physical writing. Root cause:
line thickness was a fixed screen-pixel value and did not scale with the page.
Changed to a thinner pressure-based range (`0.5..2 px`). Also added
`live/last-session.json` so the last live session can be re-rendered without
rewriting.

### 2026-12-02 - thinner live strokes

Second live session streamed 1172 points and exported successfully:

```text
%LOCALAPPDATA%\WritingPad\exports\live.png
```

The thinner pressure-based width was accepted as looking better. The live
session is also persisted to `live/last-session.json` for re-rendering.

## Acceptance criteria

- Pad switches to real-time mode.
- Points appear during writing without UI freeze.
- Lost points do not break the stream.
- Stop returns the pad to ready mode.
- Export PNG contains the live strokes.

## Open questions

- Real-time latency on Windows BLE.
- Need for hover/tilt support in the UI.
- Whether to save live points as a segment/page or as a captured raw session.
- Behavior when BLE disconnects mid-session.


