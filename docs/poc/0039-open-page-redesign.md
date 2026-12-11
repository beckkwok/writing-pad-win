# POC 0039: Open Page redesign

Status: Implemented (POC)  
Date: 2026-12-11  
Related: issues #54, #80, #85, #86, #87

## Implemented

- Compact viewer header:
  - back glyph
  - inline title editing with save on Enter/LostFocus
  - accent Edit with pencil icon
  - Replay with play icon
  - Export drop-down with icon and PNG/JPEG/SVG/PDF
  - Info toggle with info icon, open by default
- Open-by-default Page Detail inspector:
  - tag pills with add/remove auto-save
  - notebook assignment
  - page ID, modified time, segment count, and point count
  - Duplicate and Delete pinned to the inspector footer
  - red Delete action
- Canvas-first viewer:
  - floating `- / percentage / + / Fit` zoom control
  - global shell connection footer hidden while viewing a page
  - metadata no longer shown as raw pipe-separated header text
- `PageRenderer.DrawSegments` accepts an optional zoom factor; export paths keep the default 1.0 zoom.
- Metadata auto-save is a no-op when the title and tags are unchanged, so viewing does not bump the modified date.
- Tag entry splits comma-separated values and de-duplicates case-insensitively.

## Not included

- Pan/scroll while zoomed.
- ThemeShadow/elevation polish.
- High-DPI visual verification (deferred).
- A committed UI-automation test for the viewer.

## Verification

- WinUI x64 build succeeds.
- 175 Core tests pass.
- Runtime check: single-click card opens the viewer; Page Details toggles and shows metadata; zoom increments to 110%.
