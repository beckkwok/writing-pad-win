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
- Editor selection actions:
  - Cut / Copy / Paste
  - drag inside selection to move
  - bottom-right square handle to scale
  - top circle handle to rotate
- Selection stays active after move/scale/rotate.
- Lasso exits after making a selection.
- Operations are undoable.
- Transform preserves pressure, phase, and timestamps; coordinates are clamped to the note bounds.
- Paste offsets strokes slightly and reports the count.

## Test

- Core tests cover copy/delete/paste independence, selected-only transforms, and missing target layer.
- 166 core tests pass.
- WinUI build succeeds.

## Not included

- cross-page clipboard
- undo persistence across restarts
- point-level editing
