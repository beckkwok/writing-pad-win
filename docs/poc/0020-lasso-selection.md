# POC 0020: Lasso selection

Status: Implemented (POC)  
Date: 2026-12-04  
Related: issue #7

## Objective

Add freeform lasso selection to page editing v1 without changing the page model.

## Implemented

- `LassoSelection` in Core:
  - point-in-polygon test
  - select strokes containing at least one point inside the polygon
- Editor:
  - Lasso toggle
  - freeform polyline while dragging
  - selection highlight
  - existing delete/undo/redo/save-as-new-page flows work with lasso selection
- Rectangle selection remains available when Lasso is off.

## Not included

- Selecting strokes that cross the polygon boundary without any point inside.
- Eraser, layers, in-place save, cut/copy/paste, transforms.
- Point-level editing.

140 core tests pass.


