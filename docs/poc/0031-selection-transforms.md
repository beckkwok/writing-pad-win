# POC 0031: Selection transforms and clipboard

Status: Implemented (POC)  
Date: 2026-12-07  
Related: issue #46, #7

## Implemented

- `SelectionOperations` in Core:
  - copy selected strokes
  - delete selected strokes
  - paste with new stroke IDs
  - transform selected points
- Editor selection sidebar:
  - Cut / Copy / Paste
  - move left/right/up/down
  - scale down/up
  - rotate left/right
- Selection move is a mouse drag; no nudge buttons.
- Operations are undoable.
- Transform preserves pressure, phase, and timestamps; coordinates are clamped to the note bounds.

## Test

- Core tests cover copy/delete/paste independence, selected-only transforms, and missing target layer.
- 166 core tests pass.
- WinUI build succeeds.

## Not included

- drag-to-move selection
- transform handles
- undo persistence across restarts
- point-level editing



