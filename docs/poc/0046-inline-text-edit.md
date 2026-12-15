# POC 0046: Inline text editing

Status: Implemented (POC)  
Date: 2026-12-15  
Related: issues #104, #103

## Implemented

- Replaced the Add Text dialog with an inline `TextBox` overlay on the edit canvas.
- Text tool click on empty canvas opens the editor at the clicked note position.
- Existing text can be edited inline via:
  - double-click on the text
  - the **Edit** button in the selected-text flyout
- Enter commits (single-line), Shift+Enter inserts a newline, Esc cancels.
- Focus loss commits; Save, Save as new page, and Back commit an active inline edit first.
- New text inherits current size/color/bold/italic settings.
- New text placement is rejected outside the page note bounds.
- Dragging and editing clamp text boxes so they stay within the page bounds.
- Selection bounds, hit testing, page-fit bounds, and drag clamping use measured `CanvasTextLayout` width instead of a per-character estimate.
- Existing text preserves its format while editing content.
- Undo/redo, save/reopen, and duplicate-page behavior use the normal editable document.

## Not included

- Rich text selection inside a text box.
- Text box resizing/rotation handles.

## Verification

- WinUI x64 build succeeds.
- 179 Core tests pass.
- Runtime: selected existing text via format flyout Edit, changed content, saved, and verified the editable JSON updated.
