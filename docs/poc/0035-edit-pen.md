# POC 0035: Freehand pen drawing on edit page

Status: Implemented (POC)  
Date: 2026-12-08  
Related: issue #67, #7

## Implemented

- **Pen** toggle on the edit page.
- Pointer press/move/release creates a new stroke.
- Mouse/stylus pressure maps to the recorded pressure range.
- New strokes are added to the selected/current visible layer.
- Live stroke preview while drawing.
- Completed stroke is undoable and in-place save persists it.
- Pen mode is mutually exclusive with lasso/eraser/point tools.

## Not included

- brush presets
- smoothing/stabilization
- pressure curve controls
- polygon/text tools

172 core tests pass.
