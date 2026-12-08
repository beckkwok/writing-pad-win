# POC 0027: In-place editable page save

Status: Implemented (Core POC)  
Date: 2026-12-07  
Related: issue #43, #7

## Implemented

- `PageStore.ReplaceSegments` replaces a page's segment list while preserving page ID and metadata.
- `EditablePageInPlaceSaver`:
  - flattens editable layers to a new live segment
  - writes the editable page document
  - replaces the page's segment reference
  - saves `pages.json`
- Missing page is rejected before any files are written.
- Segment IDs include the page ID, avoiding cross-page collisions.
- Segment/page JSON saves are atomic.
- On failure, the previous page index, segment file, and editable document are restored.
- Tests verify page ID/title/tags preservation, segment replacement, and persisted editable document.

## Not included

- editor UI wiring
- layer operations
- eraser/transforms/clipboard
- undo persistence
- point-level editing

155 core tests pass.


