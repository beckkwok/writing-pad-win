# Writing Pad for Windows - Design

Status: Draft for review  
Date: 2026-12-02  
Related: `AGENTS.md`, `docs/adr/`, `docs/sim/`

## Confirmed decisions (2026-12-02)

- Windows first, with a portable core.
- Stack: .NET 10 LTS + WinUI 3 + Win2D.
- Usability and native canvas quality take priority over UI portability.
- POC starts with the portable core plus a console BLE spike, then adds WinUI/Win2D.
- Test hardware: Bamboo Slate A4 / large (observed as `UG-CLR.sa` / `COLUMBIA_CONSUMER` / data-session-ready).
- Android app import/migration: out of scope.
- Sync: local-only MVP; choose a sync provider later.
- Handwriting recognition: not in MVP.
- Packaging: both MSIX and portable builds.
- Test fixtures: commit synthetic fixtures only; keep real captures local.
- Future cross-platform UI is desirable but deferred; the core must stay portable.

## 1. Context

The Android app `com.wacom.mate` (Wacom Inkspace / Bamboo Spark, v2.5.2) connects to Wacom writing pads over BLE, imports recorded pages, supports live drawing, stores notes locally, and offers editing, export, tags, search, and cloud handwriting services.

This project restores the useful device and note functionality on Windows. It is not a port of the Android UI. It keeps the pad protocol compatibility and rebuilds the rest with a modern, maintainable architecture.

The Wacom Inkspace cloud is treated as a private, unstable API. It will not be copied as-is. Cloud functionality will be redesigned around local-first data and optional, replaceable sync/recognition providers.

## 2. Goals

### Primary goals

- Connect to supported Wacom writing pads over BLE on Windows.
- Pair/authorize a pad and reconnect reliably.
- Download recorded pages, verify CRC32, decompress, and parse points.
- Render recorded and live strokes.
- Store notes locally in a durable, inspectable format.
- Provide a note library, preview, basic editing, tags, export, and search.
- Keep the protocol core portable across Windows, macOS, and Linux.
- Make hardware behavior testable without requiring a pad for every test.

### Secondary goals

- Provide optional sync through a user-selected backend.
- Provide optional handwriting recognition through a local or user-configured provider.
- Support future mobile or web shells without rewriting the protocol/storage core.

### Non-goals

- Reusing Wacom firmware, proprietary assets, or the Wacom cloud secret.
- Reproducing the exact Android UI.
- Achieving full Android feature parity in the first release.
- Android/legacy SQLite/`.vg`/LevelDB migration is out of scope.
- Cloud-dependent text recognition in the local-first default mode.

## 3. Scope and milestones

### MVP

- Windows desktop app.
- BLE scan, device identification, connect, authorize/check-authorization.
- Device info: name, firmware, battery, mode, note width/height.
- File-transfer mode and recorded-page import.
- CRC32 verification and custom decompression.
- Point-record parsing for both recorded-file versions.
- Local note storage and raw import archive.
- Library + page preview.
- PNG/SVG/PDF export for basic use.
- Settings for device, storage, and diagnostics.

### V1

- Layer/stroke editing with undo/redo.
- Live mode.
- Tags and local text search.
- Note import/export bundle.
- Optional sync provider.
- Optional HWR provider.
- Thumbnail cache and faster library loading.

### Later

- Additional platforms.
- Advanced editing parity.
- Conflict-aware sync.
- Plugin ecosystem for sync/recognition/export.
- Automatic updates and installer polish.

## 4. Architecture

```text
+--------------------------------------------------------------+
| UI shell                                                      |
|  - library, preview, editor, live mode, settings              |
+------------------------------+-------------------------------+
                               |
+------------------------------v-------------------------------+
| Application services                                          |
|  - note service, import service, export service, sync service |
|  - device session manager, command queue, recovery            |
+------------------------------+-------------------------------+
                               |
+------------------------------v-------------------------------+
| Portable core                                                 |
|  - protocol framing, auth, command/response models            |
|  - file-transfer state machine                                |
|  - decompressor, point parser, coordinate transform           |
|  - model types, validation, errors                            |
+----------------------+--------------------+-------------------+
                       |                    |
        +--------------v-----+     +--------v------------------+
        | Platform adapters  |     | Storage                   |
        |  - BLE transport   |     |  - JSON/JSONL             |
        |  - filesystem      |     |  - raw import archive     |
        |  - OS credentials  |     |  - optional index         |
        +--------------------+     +---------------------------+
                       |
        +--------------v-------------------+
        | Optional providers               |
        |  - sync backend                  |
        |  - handwriting recognition       |
        |  - export renderer               |
        +----------------------------------+
```

Architecture rules:

1. The portable core must not depend on UI, WinRT, or a specific BLE library.
2. Platform adapters implement narrow interfaces.
3. Storage is local-first; sync is an optional side effect.
4. Raw pad transfers are archived before parsing so parser changes can be tested and replayed.
5. Cloud/HWR providers are optional and never required for local note use.

## 5. Component design

### 5.1 BLE transport

Interface:

```text
BleTransport
  scan(filter) -> stream<Advertisement>
  connect(deviceId)
  disconnect()
  discoverServices()
  subscribe(characteristic)
  write(characteristic, bytes)
  read(characteristic)
  state -> stream<ConnectionState>
```

Requirements:

- Detect Wacom advertisement prefixes: `UG-DIS`, `MB-DIS`, `UG-CLR`, `UG-CAT`, `WA-VIP`, `WA-BBR`.
- Distinguish user-confirmation vs data-session-ready state.
- Use service/characteristic UUIDs from `AGENTS.md`.
- Serialize GATT writes; one command at a time.
- Handle notification/indication dispatch by characteristic UUID.
- Reconnect with backoff and a clear user-visible state.
- Surface permission/pairing/Bluetooth-off errors distinctly.
- Keep protocol logging switchable and redact secrets.

Windows adapter notes:

- Prefer Windows BLE APIs (`Windows.Devices.Bluetooth`) or a cross-platform library such as `btleplug`.
- Verify whether Windows exposes the Wacom manufacturer data needed for identification; fall back to device name/address if necessary.
- Windows pairing/bonding is OS-managed; do not assume Android `removeBond` behavior.
- Package the needed Bluetooth capability in the app manifest.

### 5.2 Protocol core

Modules:

```text
protocol/frame       [tag][len][payload] encoder/decoder
protocol/auth        app ID generation, authorize/check authorization
protocol/commands    app -> pad command builders
protocol/responses   pad -> app response parsers
protocol/transfer    file count/info/download/delete state machine
protocol/compress    recorded-file decompressor
protocol/records     recorded and real-time point decoders
protocol/checksum    CRC32
```

Rules:

- Pure functions for encoding/decoding.
- Explicit firmware variants; no silent fallback.
- Typed errors, not generic exceptions.
- Fixture-driven tests for every command/response and file version.
- Keep a versioned raw archive for every imported transfer.

### 5.3 Storage

Local storage is file-based JSON/JSONL. SQLite is deferred; see ADR-0011.

Current layout:

```text
%LOCALAPPDATA%\WritingPad\
  pages.json
  raw-imports\<sha256>.bin
  live-segments\<id>.json
  live\last-session.json
  cache\page-thumbs\
  logs\
  exports\
```

Rules:

- The original `.bin` transfer is stored separately and remains the canonical
  source for recorded-page replay.
- Parsed JSON/JSONL is inspectable and may be regenerated from the raw transfer.
- Do not embed binary pad data in JSON.
- Add schema versions before changing stored fields.
- Revisit SQLite only if benchmarks show a need for full-text search, larger
  data sets, concurrency, or complex queries.

### 5.4 Rendering

Renderer requirements:

- Draw pressure-varying strokes.
- Support layer compositing and z-order.
- Support note orientation and coordinate transforms.
- Render thumbnails and full-page previews.
- Export to PNG, SVG, PDF, and WILL-compatible formats where feasible.

Chosen implementation:

- Win2D / Direct2D for the interactive WinUI 3 canvas.
- Shared stroke geometry/path construction in the portable .NET core.
- Use SkiaSharp or another renderer only where it clearly improves export or offscreen rendering.
- Renderer adapters behind interfaces so a future UI can reuse the geometry core.

### 5.5 Editing

V1 editing scope:

- Select layer.
- Add/delete/reorder/merge/split layers.
- Pen, eraser, lasso selection.
- Select/copy/cut/delete/paste strokes.
- Move/scale/rotate selection.
- Undo/redo.
- Save and autosave.

Use a command/operation model:

```text
Operation
  - apply()
  - revert()
  - label
```

Group related changes into operation chains for undo/redo.

Eraser behavior:

- Intersect eraser stroke with strokes.
- Remove fully covered strokes.
- Split partially covered strokes.
- Record one undoable operation chain per erase action.

### 5.6 Import and migration

Preferred path:

1. Import raw pad transfers and preserve them.
2. Parse into the new note model.
3. Keep an import report with warnings.

Android migration options:

- Use the old app as an export/bridge.
- Import legacy `.vg` files if present.
- Do not depend on the proprietary LevelDB format in v1.

#### Page continuation and merge

The pad creates a new file per writing session and does not include a physical
page ID. After each import, show a continuation prompt with two previews:

- the segment merged into the previous page
- the segment as a separate new page

The user chooses one. If merged:

- append the segment as a new layer
- preserve the raw import and segment provenance
- keep duplicate/overlapping strokes
- make the merge undoable
- keep the original page metadata unless the user explicitly changes it

The library also offers a later "merge segments" action for pages that were
kept separate. Merge preserves layers, timestamps, and source import IDs rather
than flattening by default.

See `ADR-0008`.

#### Live mode

Live mode switches the pad to real-time mode (`B1 01 00`) and subscribes to the
real-time notify/indicate characteristics. The app receives `A2` start/descriptor
frames, `A3` lost-point frames, and `A1` point chunks containing repeated 6-byte
`x/y/pressure` records.

Implementation rules:

- Reassemble points across notification boundaries.
- Buffer points and render in batches at display rate; do not dispatch every
  point to the UI thread.
- Use the same Columbia Consumer transform and pressure normalization as the
  recorded-page path.
- Preserve partial sessions on disconnect.
- Save the live session as a segment using the ADR-0008 continuation model.
- Return the pad to ready mode on stop.

See `ADR-0009`.

### 5.7 Sync and HWR redesign

Sync is optional. The default is local-only.

```text
SyncProvider
  authenticate()
  listChanges()
  upload(change)
  download(change)
  resolveConflict()
```

Candidate backends:

- User-selected folder (WebDAV / network share).
- Object storage (S3-compatible).
- Custom self-hosted service.
- No sync in MVP.

Conflict strategy:

- Per-note version and updated timestamp.
- Last-write-wins with conflict copy in the first version.
- Move toward CRDT or operation logs only if needed.

Handwriting recognition:

```text
RecognitionProvider
  recognize(strokesOrPage, locale)
  search(query)
```

Options:

- Local model/OCR.
- User-configured recognition service.
- No recognition in MVP.

Text search should use locally recognized text with a file-based index. SQLite FTS is optional only if benchmarks require it. It must not require the Wacom cloud.

Privacy:

- Never upload notes without explicit user action/configuration.
- Redact tokens and note content from logs.
- Store credentials in Windows Credential Manager or equivalent.

### 5.8 UI shell

MVP screens:

- First-run/device setup
- Library
- Note preview
- Settings
- Import/export dialogs
- Diagnostics

V1 screens:

- Edit note
- Live mode
- Tags
- Search
- Sync provider setup
- HWR provider setup

UI should be desktop-first:

- keyboard shortcuts
- mouse/trackpad gestures
- high-DPI support
- file dialogs
- drag-and-drop import/export

## 6. Data model

Initial entities:

```text
Device
  id, name, ble_address, device_type, firmware, note_width, note_height,
  orientation, app_id, last_seen_at

Note
  id, title, created_at, updated_at, language, orientation,
  page_width, page_height, sync_version, sync_state

Page
  id, note_id, index, width, height, transform, bounding_box

Layer
  id, page_id, index, visible

Stroke
  id, layer_id, index, points_blob, point_count, stride,
  width, color, start_t, end_t, blend_mode, paint_index, seed, bounds

Tag
  id, name

NoteTag
  note_id, tag_id

RawImport
  id, note_id, sha256, file_version, received_at, blob_path

SyncState
  entity_type, entity_id, dirty, last_synced_at, remote_version
```

Use UUIDs for entity IDs and UTC timestamps. Keep raw source coordinates and note-space coordinates distinguishable.

## 7. State machines

### BLE/session

```text
Idle
  -> Scanning
  -> Connecting
  -> Discovering
  -> EnablingNotifications
  -> Authorizing
  -> Ready
  -> FileTransfer | LiveMode | Error
```

### File transfer

```text
Idle
  -> SwitchingToFileTransfer
  -> GettingCount
  -> GettingFileInfo
  -> Downloading
  -> VerifyingCRC
  -> Parsing
  -> Saving
  -> DeletingFromPad
  -> GettingCount (loop)
  -> Done
```

Recovery:

- Timeouts per state.
- Retry with bounded attempts.
- CRC failure: retry download or delete per policy.
- Never delete a pad file until the local save is durable.

## 8. Windows platform

- Prefer MSIX packaging; provide a portable build as a fallback.
- Store data under `%LOCALAPPDATA%\WritingPad`.
- Use native file dialogs and Windows Credential Manager.
- Handle Bluetooth off, adapter missing, permission/pairing errors, sleep/resume, and USB/BLE dongle changes.
- Add structured logs and a diagnostics export.
- Single-instance behavior unless multi-window is explicitly designed.

## 9. Cross-platform strategy

- Portable core owns protocol, parsing, model, and validation.
- UI shell and BLE transport are replaceable adapters.
- Storage uses versioned JSON/JSONL files (ADR-0011).
- Avoid OS-specific types in public core APIs.
- Keep platform-specific integration behind small interfaces.

## 10. Testing strategy

- Unit tests for frame codec, auth, command builders, response parsers, CRC32, decompressor, record decoders, and coordinate transforms.
- Golden fixtures from real pad transfers, checked into `tests/fixtures/` when legally allowed.
- Fake BLE transport for end-to-end protocol tests.
- Windows hardware smoke tests for each supported pad family.
- Storage migration tests.
- Renderer snapshot tests.
- Editing operation/undo tests.
- UI smoke tests.
- CI runs portable core tests on Windows and Linux if possible; hardware tests remain manual.

## 11. Self-Improvement Memory (SIM)

SIM records only changes that break tests or reveal a non-obvious regression trap. It is not a PR diary.

Required flow:

1. Search `docs/sim/` before fixing a regression.
2. Add or update a SIM entry when a test breaks.
3. Link the failing test, root cause, fix, and new guardrail.
4. Add a regression test before closing the SIM entry.
5. Append; do not rewrite history.

See `docs/sim/README.md`.

## 12. ADR index

- `docs/adr/0001-portable-core-platform-adapters.md`
- `docs/adr/0002-stack-selection.md`
- `docs/adr/0003-local-first-storage.md`
- `docs/adr/0004-cloud-and-hwr-redesign.md`
- `docs/adr/0005-self-improvement-memory.md`
- `docs/adr/0006-windows-ble-transport.md`

## 13. Open questions

1. Which Win2D canvas surface should the editor use: `CanvasControl`, `CanvasAnimatedControl`, or `CanvasVirtualControl`?
2. Do we need SkiaSharp alongside Win2D for SVG/PDF export, or can Win2D handle all export paths?
3. Which future platforms matter for core design: macOS, Linux, or mobile?
4. Should exported files be interoperable with Wacom WILL, or is PDF/SVG/PNG enough?
5. Do you want a plugin architecture from day one, or only after the MVP?
6. What is the first export format that must be perfect: PNG, PDF, SVG, or WILL?
7. How should portable builds bootstrap the Windows App SDK runtime?



