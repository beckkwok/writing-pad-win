# POC 0005: Local page library

Status: Implemented (POC)  
Date: 2026-12-03  
Related: ADR-0008, POC 0002, POC 0004

## Objective

Show saved pages as a flat local library.

**Notebooks are explicitly out of scope** and tracked in `docs/enhancements.md`.

## Scope

- Load page definitions from `pages.json`.
- Resolve each page's segment IDs to raw/live segment files.
- Show a flat list/grid of pages with:
  - short page ID
  - created/updated time
  - segment count
  - total point count
  - thumbnail
- Click a page to open a full-page preview.
- Export the selected page as PNG.
- Empty state when no pages exist.

## Non-goals

- Notebook grouping
- Tags
- Search
- Editing
- Cloud sync
- Multi-page selection

## Data flow

```text
pages.json
  -> PageDefinition
     -> SegmentIds
        -> raw-imports/*.bin or live-segments/*.json
           -> RecordedPage
              -> combined page preview/thumbnail
```

## Proposed UI

```text
+--------------------------------------------------------------+
| Local Pages                                     [Import] [Live]|
+--------------------------------------------------------------+
| [thumb] Page 651f10e2                                        |
|         2026-12-03 13:16 | 1 segment | 1172 points           |
|                                                              |
| [thumb] Page 040c78d9                                        |
|         2026-12-02 19:06 | 2 segments | 1650 points          |
+--------------------------------------------------------------+
```

## Implementation notes

- Extract shared segment loading into `PageCatalog`.
- Extract page drawing into `PageRenderer` so library thumbnails, preview, and
  export all use the same renderer.
- Generate thumbnails on demand and cache them under:
  ```text
  %LOCALAPPDATA%\WritingPad\cache\page-thumbs\
  ```
- Keep page ordering by `UpdatedAt` descending for the first POC.
- No notebook field in the data model yet.

## Acceptance criteria

- All `pages.json` entries appear in the library.
- Page cards show correct segment and point counts.
- Thumbnails render the page content.
- Selecting a page opens a full preview.
- Export produces the selected page PNG.
- Empty state renders without errors.
- Notebook concept remains absent from the UI and data model.

## Test log

### 2026-12-03 - flat library verified

The library page loaded two saved pages:

```text
Page 651f10e2 | 12/3/2026 1:16 PM | 1 segment  | 1172 points
Page 040c78d9 | 12/2/2026 7:06 PM | 2 segments | 1650 points
```

- Thumbnails rendered correctly.
- Clicking a card opened the full page preview.
- Export produced:
  ```text
  %LOCALAPPDATA%\WritingPad\exports\page-651f10e2.png
  ```
- No notebook fields or notebook grouping were added.
- 75 core tests pass.

Deferred:

- notebook grouping
- tags/search
- editing
- multi-select/batch export

## Next

After POC 0005:

- add notebook grouping as an enhancement
- decide whether notebooks are a folder-like concept or a metadata grouping
- continue with tags/search/import-migration POCs

