# POC 0022: Double-click page to open

Status: Implemented (POC)  
Date: 2026-12-07  
Related: issue #16

## Implemented

- `GridView.DoubleTapped` opens the selected page preview when exactly one page is selected.
- Existing single-click selection and multi-select behavior remain unchanged.
- Double-click on a multi-selection does nothing.

## Test

- WinUI build succeeds.
- UI automation double-clicked the first library card and opened its page preview.
