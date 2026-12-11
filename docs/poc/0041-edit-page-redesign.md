# POC 0041: Edit Page redesign

Status: Implemented (POC)  
Date: 2026-12-11  
Related: issues #54, #81, #88, #89, #90

## Implemented

- Header:
  - back, undo, redo on the left
  - accented Save, Layers toggle, and `...` overflow on the right
  - Save as new page and Clear history moved into overflow
- Floating canvas tool pill:
  - Pen, Text, Lasso, Eraser
  - Text formatting row with S/M/L/XL presets, custom NumberBox size, and colors
  - selected text formatting updates in place
- Selection actions moved to a floating bottom pill:
  - Cut, Copy, Paste, Delete
  - transform hint text
  - pill appears only when relevant, including clipboard paste
- Layers inspector:
  - `+` add button in header
  - inline visibility toggle per row
  - non-wrapping Up/Down/Merge strip plus `...` menu for Split/Copy/Paste/Delete
  - Layers toggle hides the inspector
- Telemetry reduced to a small canvas badge; long instruction text removed.

## Not included

- Pan/zoom while editing.
- Layer drag-and-drop reordering.
- Committed UI-automation coverage.

## Verification

- WinUI x64 build succeeds.
- 175 Core tests pass.
- Runtime check: edit page loads with header, floating tools, layers inspector, and compact telemetry.
