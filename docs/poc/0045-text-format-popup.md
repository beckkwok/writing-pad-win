# POC 0045: Floating text format popup

Status: Implemented (POC)  
Date: 2026-12-15  
Related: issues #106, #103

## Implemented

- Selecting a text box in Text mode shows a floating format popup near the text.
- Popup controls:
  - size preset
  - custom numeric font size
  - bold toggle
  - italic toggle
- Popup reflects the selected text's current size/bold/italic values.
- Formatting applies immediately to the selected text with undo snapshots.
- Popup is a Flyout anchored near the text and reopens after pointer release/dragging.
- Popup hides when selection/tool changes.
- Selection pill input passes through the flyout overlay so Delete/Cut/Copy remain usable while the format popup is open.
- New text inherits the current text formatting fields.
- Header size/color controls and popup size controls stay synchronized.

## Not included

- Color swatches in the floating popup (color remains in the header formatting row).
- Inline text content editing (#104).

## Verification

- 179 Core tests pass.
- WinUI x64 build succeeds.
- Runtime check: edit page opens and Layers/Text actions no longer crash.
