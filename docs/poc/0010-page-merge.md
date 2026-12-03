# POC 0010: Page merge

Status: Implemented (POC)  
Date: 2026-12-03  
Related: POC 0002, POC 0007

## Objective

Merge two or more selected library pages into a new page without modifying the originals.

## Implemented

- `PageStore.MergePages`
  - combines segment IDs in the supplied order
  - de-duplicates segment IDs while preserving first occurrence
  - unions tags, case-insensitively
  - creates a new page titled `Merged page`
- Library **Merge** button
  - enabled when at least two pages are selected
  - merges in library display order
  - keeps all source pages

## Test

Selected two library pages and invoked **Merge**:

```text
page count before: 2
page count after:  3
```

The new page references both source pages' segments in order.

86 core tests pass.

## Deferred

- choose an existing page as the merge target
- reorder pages before merging
- interactive overlay preview
- undo/redo merge
- merge confirmation dialog
