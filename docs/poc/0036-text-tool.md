# POC 0036: Text boxes on edit canvas

Status: Implemented (POC)  
Date: 2026-12-08  
Related: issue #68, #7

## Implemented

- `EditableTextRecord` in the editable page document:
  - text, position, font size, font family, color
- Dedicated text collection separate from ink layers.
- **Text** tool on the edit page:
  - click empty canvas to add text
  - choose size and color per text box
  - click existing text to select and drag it
  - Delete removes the selected text
- Text is rendered in the editor, preview, library thumbnails, PNG/JPEG export, and PDF export.
- Save in place keeps text in the editable document.
- Text operations are undoable.

## Not included

- editing the content of an existing text box
- text scaling/rotation
- font picker beyond the fixed Segoe UI family
- text in SVG export

172 core tests pass.
