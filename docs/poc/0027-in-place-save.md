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
- Missing page is rejected.
- Tests verify page ID/title/tags preservation, segment replacement, and persisted editable document.

## Not included

- editor UI wiring
- layer operations
- eraser/transforms/clipboard
- undo persistence
- point-level editing

154 core tests pass.
