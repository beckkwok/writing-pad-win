# POC 0007: Page management

Status: Implemented (POC)  
Date: 2026-12-03  
Related: POC 0005, POC 0006

## Objective

Manage multiple pages from the flat library:

- multi-select
- open
- duplicate
- delete
- export selected

No notebook grouping is added.

## Implemented

Library toolbar:

- `Open` — enabled when exactly one page is selected
- `Duplicate`
- `Delete`
- `Export selected`
- `Select all`

Behavior:

- `Delete` asks for confirmation.
- Deleting a page removes only its `PageDefinition`; raw/live segment files are
  kept on disk.
- `Duplicate` creates a new page ID referencing the same segment IDs, with
  copied title/tags and a `copy` suffix on the title.
- `Export selected` writes one PNG per selected page to:
  ```text
  %LOCALAPPDATA%\WritingPad\exports\page-<id>.png
  ```

## Tests

- `DeletePage` removes only the target page.
- `DuplicatePage` creates a new ID, copies segments/tags/title.
- Duplicating pages in the library produced copies.
- 79 core tests pass.

## Deferred

- notebook grouping
- drag-and-drop ordering
- orphan segment cleanup
- undo/redo delete/duplicate
- batch export package/zip
