# POC 0024: Notebook library UI

Status: Implemented (POC)  
Date: 2026-12-07  
Related: issues #4, #49, #50, ADR-0012

## Implemented

- Notebook filter:
  - All Pages
  - Ungrouped
  - each root notebook
- New notebook dialog.
- Rename notebook.
- Delete notebook with confirmation; pages move to ungrouped.
- Move selected pages to a notebook or ungrouped.
- Page membership persists in `notebooks.json`.
- Existing search and sorting apply within the current notebook filter.
- Toolbar is split into two rows to keep notebooks usable while layout redesign is tracked separately.

## Not included

- notebook cover
- sub-notebooks
- notebook export
- manual page ordering inside notebooks

147 core tests pass.

