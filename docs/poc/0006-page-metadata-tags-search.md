# POC 0006: Page metadata, tags, and search

Status: Implemented (POC)  
Date: 2026-12-03  
Related: POC 0005, `docs/enhancements.md`

## Objective

Add lightweight page organization without notebooks:

- page title
- page tags
- metadata editing
- local search by title/tag

## Implemented

- `PageDefinition` now has optional `Title` and `Tags`.
- `PageStore.UpdateMetadata()` updates title/tags and `UpdatedAt`.
- Existing `pages.json` files without metadata still load.
- `PagePreviewPage` has:
  - Title field
  - Tags field (comma separated)
  - Save metadata
- `LibraryPage` has:
  - title/tag search box
  - filtered page count
  - tags shown on page cards

## Test

Set on the live page:

```text
Title: Live drawing
Tags:  live, demo
```

Search for `live` returned:

```text
1 of 2 pages
Live drawing
12/3/2026 2:39 PM | 1 segments | 1172 points | tags: demo, live
```

77 core tests pass.

## Deferred

- notebook grouping
- tag manager
- tag autocomplete
- full-text handwriting search (requires HWR)
- sorting options
