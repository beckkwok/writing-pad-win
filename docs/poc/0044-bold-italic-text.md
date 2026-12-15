# POC 0044: Bold and italic editable text support

Status: Implemented (POC)  
Date: 2026-12-15  
Related: issue #105, parent #103

## Implemented

- `EditableTextRecord` now has `IsBold` and `IsItalic` init properties.
- Older editable-page JSON without these properties loads with both `false`.
- Editor drawing and `PageRenderer` apply font weight/style for bold and italic.
- Preview, thumbnails, PNG/JPEG, and PDF use the shared renderer and inherit the formatting.
- Duplicate-page copies preserve the formatting fields.
- Added Core tests for bold/italic round-trip, legacy defaults, and duplicate copy preservation.

## Not included

- UI controls to toggle bold/italic (tracked in #106).
- Inline text editing (tracked in #104).
- SVG text rendering (SVG export currently exports ink strokes only).

## Verification

- 179 Core tests pass.
- WinUI x64 build succeeds.
