# POC 0008: Page editing v1

Status: Implemented (POC)  
Date: 2026-12-03  
Related: POC 0005, POC 0007, ADR-0008

## Objective

Basic stroke-level editing for a saved page:

- extract strokes from page segments
- select strokes by rectangle or nearby click
- delete selected strokes
- undo/redo
- save as a new page

## Implemented

- `StrokeExtractor` in Core
  - groups recorded/live points into strokes by BEGIN/END
  - handles unterminated strokes
- `EditPagePage`
  - fixed A4 editor view
  - rectangle drag selection
  - click selects nearby strokes
  - selected strokes highlighted
  - delete selected
  - undo/redo
  - save as new page
- `PagePreviewPage` has an **Edit** button.

### Save behavior

Editing does not mutate the original page or raw segment files. `Save as new page`:

1. flattens remaining strokes to points
2. writes a new live segment:
   ```text
   %LOCALAPPDATA%\WritingPad\live-segments\<sha256>.json
   ```
3. creates a new `PageDefinition` with title `... edited`
4. navigates to the new page preview

This is intentionally non-destructive for the POC.

## Test

Opened an existing page in the editor:

```text
13 strokes | 0 selected
```

Saving as a new page increased the library from 2 to 3 pages.

81 core tests pass.

## Deferred

- lasso/freeform selection
- eraser
- point-level editing
- layer list and layer operations
- in-place save
- undo/redo persistence across app restarts
- cut/copy/paste
- selection transforms (move/scale/rotate)
