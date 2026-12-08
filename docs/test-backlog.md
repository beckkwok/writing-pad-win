# Test backlog

Status: Deferred  
Date: 2026-12-03  
Related: POC 0001-0010

## Purpose

Track unit-test gaps discovered during the POC sequence. These are
intentionally deferred until the feature POC sequence is complete.

Cloud sync and handwriting recognition are **not required** for this project.
Tests for them are out of scope unless those features are implemented as
separate enhancements.

## Current coverage

- 172 passing Core unit tests.
- No coverage metric configured.
- No automated BLE, WinUI, or rendering tests.

## Missing tests by POC

| POC | Missing tests |
|---|---|
| 0001 import | BLE scan/connect/auth handshake, file count/info/download/delete loop, CRC retry, reconnect, raw-file persistence |
| 0002 continuation | side-by-side merge/keep flow, target-page selection, continuation UI/navigation |
| 0003 live mode | BLE live transport, start/stop packets, reconnect during live mode, live UI state |
| 0004 live save | save-as-page flow, segment ID collisions, page-store integration |
| 0005 library | `PageCatalog` loading/resolution, thumbnail generation/cache invalidation, library list state |
| 0006 metadata/search | search by title/tag/partial text, metadata editor validation, tag normalization UI |
| 0007 page management | multi-select state, delete confirmation, duplicate UI, export-selected errors |
| 0008 editing | selection hit-testing, rectangle/lasso behavior, delete, undo/redo depth, save output, empty-page handling |
| 0009 export | PNG/JPEG pixel correctness, PDF visual rendering/orientation, SVG rendering, batch export, path/error handling |
| 0010 merge | merge selection order, merge UI, empty/invalid source handling, confirmation behavior |
| 0011 connection status | status-bar UI automation, physical disconnect/reconnect, auto-save on disconnect, reconnect backoff |
| 0012 sync button | physical sync of multiple pad files, authorization, CRC retry, delete failure, duplicate import, cancel |
| 0013 live auto-save | UI timer behavior, crash-window recovery, save-before-clear, unsaved prompt save/discard/cancel, concurrent save |
| 0014 auto reconnect | hardware disconnect, power-cycle, walk-out-of-range, reconnect success/failure, fake BLE transport |
| 0015 schema versioning | migration from unversioned data, future-version UX, backup/restore compatibility |
| 0016 page index | persisted index, incremental rebuild, large-library performance |
| 0017 backup/restore | UI file picker, replace/merge confirmation, atomic swap into live data, large backup performance |
| 0018 storage migration | UI migration flow, parsed segment JSONL cache, large-data migration performance |
| 0019 live replay | recorded timestamp pacing, point-by-point animation, playback UI automation |
| 0020 lasso selection | boundary-crossing strokes, lasso UI automation, large-stroke performance |
| 0021 library sorting | sort selector UI automation, filtered sorting, large-library performance |
| 0022 double-click open | double-click UI automation, multi-selection behavior |
| 0023 notebook model | notebook UI, migration/backup, concurrent page moves, manual page order |
| 0024 notebook library UI | create/rename/delete/filter/move UI automation, notebook-aware search/sort |
| 0025 notebook backup | old backup compatibility, large notebook bundles, restore confirmation UI |
| 0026 editable page model | editor integration, in-place save, layer UI, migration/backup |
| 0027 in-place save | editor save UI, failed-save recovery, editable backup/migration |
| 0028 editor integration | layer-preserving delete/undo UI tests, in-place save/reopen automation |
| 0029 eraser | eraser UI automation, boundary-crossing geometry, pressure-aware eraser |
| 0030 layer operations | split-at-stroke UI, layer rename, layer UI automation, visibility save/reopen |
| 0031 selection transforms | drag-to-move, transform handles, clipboard UI automation |
| 0032 persistent undo | restart restore UI, history corruption, history compaction |
| 0033 point editing | multi-point selection, point UI automation, pressure editing |

## Cross-cutting gaps

### Core and integration

- file-transfer state machine and timeout/retry behavior
- authorization success/failure/timeout paths
- reconnection after pad power cycle
- recorded-file corpus tests and malformed/oversized input
- coordinate/orientation transforms and pressure normalization
- page-store corruption, concurrent writes, and process death during save
- JSON schema versioning and migration

### WinUI/UI

- navigation between library, preview, editor, import, and live mode
- selection buttons and enabled/disabled states
- confirmation dialogs and cancellation paths
- error/progress states for BLE and export operations
- keyboard/pointer interaction and high-DPI layout

### Hardware

- unexpected disconnect during live mode and auto-save verification
- reconnect attempts and backoff
- Android/Windows BLE permission flows are not applicable to this Windows POC
- Wacom pad pairing, sleep/wake, and advertisement behavior
- file download timing and CRC failures
- live-mode latency and lost-point handling

### Rendering and export

- Win2D PNG/JPEG output dimensions and background
- PDF opens and renders upright in common viewers
- SVG opens in browsers and vector editors
- batch export and filename collision behavior

### Cloud (separate enhancement)

- only if a non-Wacom provider is implemented
- provider authentication/token refresh
- offline queue/retry
- conflict handling
- HWR/text export if added separately

## Recommended order

1. Extract transport, rendering, and storage behind interfaces.
2. Add fake BLE transport, fake renderer, and temporary-directory storage tests.
3. Add golden-file tests for recorded and live decoders.
4. Add UI automation smoke tests for main navigation and page actions.
5. Keep a manual hardware test checklist for BLE pairing, download, and live mode.

























