# POC 0028: Editor integration with editable model

Status: Implemented (POC)  
Date: 2026-12-07  
Related: issue #59, #7

## Implemented

- Editor loads `EditablePageDocument` when present.
- Missing editable document is created from page segments.
- Flat editor strokes retain layer/stroke references.
- Delete/undo/redo update the editable document, not just the flat stroke list.
- **Save** writes in place through `EditablePageInPlaceSaver`.
- **Save as new page** remains available.
- Editable documents are stored under:
  ```text
  %LOCALAPPDATA%\WritingPad\editable-pages\<pageId>.json
  ```

## Test

- WinUI build succeeds.
- UI check: opened page, clicked Edit, clicked Save, returned to preview; editable page file created.
- 155 core tests pass.

## Not included

- layer list UI
- eraser/transforms/clipboard
- undo persistence across restarts
- point-level editing
