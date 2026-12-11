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
- Removed the permanent Open page action; page cards still open by double-click.
- Removed the old notebook filter dropdown and permanent notebook buttons.

## Not included

- Card click-triggered open, hover checkboxes, and per-card menus (#84).
- CommandBar styling polish and UI automation coverage for selection state.
- Open Page and Edit Page redesigns.

## Verification

- WinUI x64 build succeeds.
- Main window starts with the new Library layout.
- Existing 175 core tests pass.
