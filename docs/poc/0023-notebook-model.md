# POC 0023: Single-level notebook model

Status: Implemented (Core POC)  
Date: 2026-12-07  
Related: issue #4, ADR-0012

## Implemented

- `NotebookStore` in Core.
- Root-level notebooks with:
  - title
  - sort order
  - page membership
  - created/updated timestamps
- Operations:
  - create/rename/delete
  - move page between notebooks
  - move page to ungrouped
  - reorder notebooks
  - find notebook by page
- `notebooks.json` schema version 1; old files without version load.
- One page belongs to at most one notebook.
- Deleting a notebook moves its pages to ungrouped.

## Not included

- notebook UI
- cover image
- sub-notebooks
- notebook export
- manual page ordering within a notebook

147 core tests pass.
