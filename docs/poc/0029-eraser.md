# POC 0029: Eraser with stroke splitting

Status: Implemented (POC)  
Date: 2026-12-07  
Related: issue #44, #7

## Implemented

- `StrokeEraser` in Core:
  - distance-to-eraser-path test
  - full stroke removal
  - partial stroke splitting
  - normalized BEGIN/MOVE/END phases
- Editor:
  - Eraser toggle
  - red eraser path preview
  - one undo snapshot per erase action
- Eraser works on the editable page/layer model introduced in #59.
- Delete/undo/redo and in-place save continue to use the same document.

## Not included

- pressure/width-aware eraser shape
- eraser stroke persistence as an operation log
- point-level editing

158 core tests pass.
