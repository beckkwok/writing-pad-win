# POC 0016: File-based page, segment, and tag index

Status: Implemented (POC)  
Date: 2026-12-04  
Related: issue #26, ADR-0011

## Objective

Add an in-memory index built from file-backed page definitions so library
operations do not repeatedly scan every page for lookup, search, or tag counts.

## Implemented

- `PageIndex` in Core:
  - page lookup by ID
  - segment lookup by hash
  - tag counts, case-insensitive
  - pages by tag
  - title/tag search
- Library:
  - builds the index after loading pages
  - search uses the index instead of rescanning all page tags/titles
- No SQLite dependency or SQL queries.

## Behavior

- The first page containing a segment wins for segment lookup.
- Tag counts are case-insensitive and count unique tags per page.
- Search preserves the library page order.
- An empty search returns all indexed pages.

## Test

- Added unit tests for page/segment lookup, shared segment ordering, tag counts,
  tag filtering, and search.
- 125 core tests pass.
- UI check:
  ```text
  Initial: 14 of 14 pages
  Filtered by "Page": 3 of 14 pages
  Cleared: 14 of 14 pages
  ```

## Deferred

- Persisting the index to disk.
- Full-text/incremental indexing.
- SQLite/FTS fallback if benchmarks require it.

