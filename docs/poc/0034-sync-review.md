# POC 0034: Sync-triggered review import

Status: Implemented (POC)  
Date: 2026-12-08  
Related: issue #19

## Implemented

- Removed the standalone **Review import** library button.
- Sync now:
  1. downloads and saves all new pad files
  2. returns the new segment IDs
  3. navigates to the existing merge/keep review screen
- Review screen now queues multiple new segments.
- For each segment the user chooses:
  - merge into the last reviewed/synced page
  - keep as a new page
- After the last segment, the library opens.
- Merge target for the first segment is the page of the previous segment; later segments default to the resulting page.

## Not included

- cancel/rollback behavior for leaving review midway
- recovery screen for pending raw imports
- choosing an arbitrary merge target (tracked separately)
