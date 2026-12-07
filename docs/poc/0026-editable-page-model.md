# POC 0026: Editable page/layer/stroke model

Status: Implemented (Core POC)  
Date: 2026-12-07  
Related: issue #42, #7

## Implemented

- `EditablePageDocument`:
  - schema version
  - page ID
  - ordered layers
  - ordered strokes
- `EditableLayerRecord` and `EditableStrokeRecord`.
- `EditablePageFactory` converts recorded pages into layers.
- `EditablePageStore`:
  - atomic JSON save
  - missing file returns null
  - newer schema rejected
- Tests:
  - layer-per-source-page conversion
  - layer/stroke flatten order
  - save/load round-trip
  - missing file
  - future schema rejection

## Not included

- editor integration
- in-place save
- eraser/layers/clipboard/transforms/undo persistence
- point-level editing

152 core tests pass.
