# POC 0039: Open Page redesign

Status: Implemented (POC)  
Date: 2026-12-11  
Related: issues #54, #80, #85, #86, #87

## Implemented

- Compact viewer header:
  - back glyph
  - inline title editing with save on Enter/LostFocus
  - accented Edit
  - Replay
  - single Export drop-down with PNG, JPEG, SVG, PDF
- Collapsible Page Details inspector:
  - tag pills with add/remove auto-save
  - notebook assignment
  - page ID, modified time, segment count, and point count
  - duplicate and delete actions
- Canvas-first viewer:
  - floating `- / percentage / + / Fit` zoom control
  - global shell connection footer hidden while viewing a page
  - metadata no longer shown as raw pipe-separated header text
- `PageRenderer.DrawSegments` accepts an optional zoom factor; export paths keep the default 1.0 zoom.

## Not included

- Pan/scroll while zoomed.
- ThemeShadow/elevation polish.
- High-DPI visual verification (deferred).
- A committed UI-automation test for the viewer.

## Verification

- WinUI x64 build succeeds.
- 175 Core tests pass.
- Runtime check: single-click card opens the viewer; Page Details toggles and shows metadata; zoom increments to 110%.
