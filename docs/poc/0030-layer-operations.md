# POC 0030: Layer list and operations

Status: Implemented (POC)  
Date: 2026-12-07  
Related: issue #45, #7

## Implemented

- Editor layer sidebar with stroke counts and hidden state.
- Add/delete/reorder layers.
- Merge layer with previous.
- Split layer at the midpoint of its stroke list.
- Copy/paste layers with new layer/stroke IDs.
- Toggle layer visibility.
- Layer order affects drawing.
- All operations are undoable via document snapshots.
- In-place save writes only visible layer points to the page segment; hidden strokes remain in the editable document.

## Not included

- dragging a specific stroke boundary for split
- layer rename
- cross-page layer clipboard
- point-level editing

163 core tests pass.
