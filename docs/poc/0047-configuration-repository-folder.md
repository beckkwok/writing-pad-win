# POC 0047: Configuration repository folder

Status: Implemented (V1 POC)  
Date: 2026-12-15  
Related: issues #111, #110

## Implemented

- Added a Settings/Configuration entry point from the Library navigation.
- Added a Configuration page showing the current repository folder.
- Folder selection uses the native folder picker; `Use default` restores local app-data storage.
- Repository root is persisted in local `settings.json` (not in the synced repository).
- Canonical repository paths now flow through `RepositoryPaths`/`PageCatalog`:
  - `pages.json`, `notebooks.json`, `editable-pages`, `raw-imports`, `live-segments` under the configured repository.
  - thumbnails/cache, exports, edit history, logs, live recovery, and app ID remain local app-data paths.
- Switching to an empty folder can copy existing repository data (non-destructive; old copy remains).
- Selecting an existing repository folder uses it without overwriting it.
- Folder validation checks writability with a temporary probe file.
- Missing configured folder at startup falls back to the local repository and shows a warning banner in Library plus the Configuration page.

## V1 limitations

- Google Drive API/OAuth is intentionally not implemented; an external sync tool/Drive desktop syncs the folder.
- No automatic background sync or concurrent-edit conflict handling.
- Folder switch does not delete or move the old repository.

## Verification

- 182 Core tests pass (including RepositoryLayout custom-root and round-trip tests).
- WinUI x64 build succeeds.
- Runtime check: Settings opens Configuration; default repository path is shown.
- Runtime check: a configured custom repository path is loaded and displayed on restart.
- Runtime check: a missing configured folder displays the startup warning banner.
