# POC 0043: Duplicate page with editable document

Status: Implemented (POC)  
Date: 2026-12-15  
Related: issue #95

## Implemented

- `EditablePageStore.CopyForPageAsync` copies an editable page document to a new
  destination path with the duplicated page's ID.
- Library Duplicate copies the editable document for every duplicated page.
- Open Page Duplicate copies the editable document before navigating to the copy.
- Pages without an editable document duplicate normally (no copy file).
- Added Core tests for copying content/page ID and handling a missing source.

## Verification

- 177 Core tests pass.
- WinUI x64 build succeeds.
