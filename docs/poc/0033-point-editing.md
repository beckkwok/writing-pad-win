# POC 0033: Point-level editing

Status: Implemented (POC)  
Date: 2026-12-07  
Related: issue #48, #7

## Implemented

- `PointOperations` in Core:
  - nearest visible point lookup
  - move point
  - delete point
  - insert point
  - phase normalization
- Editor **Points** mode:
  - click near a point to select it
  - drag to move the point
  - Delete removes the selected point
  - Insert point adds a midpoint after the selected point
  - selected point highlighted
- Point edits are undoable.

## Not included

- multi-point selection
- point pressure editing UI
- point insertion at arbitrary curve positions

172 core tests pass.
