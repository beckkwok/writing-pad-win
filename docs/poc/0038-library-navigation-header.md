# POC 0038: Library navigation and contextual actions

Status: Implemented (POC)  
Date: 2026-12-09  
Related: issues #54, #79, #82, #83

## Implemented

- Library uses a left `NavigationView`.
  - All Pages
  - Ungrouped
  - Notebooks, with a `+` create button and per-notebook `...`/context menu for rename and delete.
- Device controls moved into `NavigationView.PaneFooter`:
  - Slate address
  - connection message
  - battery status
  - local page reload
- Header now shows the active view title/count plus Sync and Live Mode.
- Search, sort, and select-all remain in a compact row.
- Page bulk actions are contextual:
  - Duplicate, Move, Export, Delete at 1+ selected pages
  - Merge at 2+ selected pages
- Removed the permanent Open page action; cards now open on single click/tap or Enter/Space.
- Cards show a selection checkbox and `...` page-actions menu on hover, focus, or while selection is active.
- Each card exposes a direct **Edit** button and an Edit item in the card menu.
- Per-card menu supports Open, Duplicate, Export as PNG, Move, and Delete.
- Card metadata is compact; full segment/point/tag details are in a tooltip.
- Removed the old notebook filter dropdown and permanent notebook buttons.

## Not included

- CommandBar styling polish and comprehensive UI automation coverage.
- Open Page and Edit Page redesigns.

## Verification

- WinUI x64 build succeeds.
- Main window starts with the new Library layout.
- Existing 175 core tests pass.
