# Enhancements backlog

Items explicitly deferred from the current POC sequence.

Cloud sync and handwriting recognition are **not required** for this project.
They are tracked separately as optional enhancements.

## Connectivity

- Automatic reconnect with backoff after an unexpected disconnect.
- Connection history and diagnostics.
- Integrate recorded-file import into the Windows UI with connection status.
- Background connection monitoring.
- Optional low-battery warning before long transfers.
- Save/export unsaved live points automatically after reconnect.

## Storage

- Store extracted strokes as JSON files as a simple persistence/interchange format.
- Later, store JSON stroke records in a local database instead of one file per page.
- Keep the raw pad-file archive for reprocessing.
- Add schema versioning, migrations, and corruption handling.
- Consider compression, indexing, and transactional writes.

## Page organization

- **Notebook concept**: group pages into notebooks.
- Notebook cover/title/order.
- Move pages between notebooks.
- Notebook-level export.

Notebooks are **not required for POC 0005**. POC 0005 uses a flat page library.

## Live mode

- **Continue last session**: start live mode without clearing the existing page,
  appending new points to the previous session.
- Periodic auto-save during live mode.
- Save a live session through the merge/separate continuation prompt.
- Pressure/thickness settings.
- Lost-point and latency diagnostics in the UI.

## Merge and continuation

- Select any existing page as the merge target (not just the previous page).
- Undo/redo merge/append.
- Interactive overlay preview instead of two static previews.
- Detect likely duplicate/overlapping strokes without deleting them automatically.

## Editing

- Lasso/freeform selection.
- Eraser.
- Point-level editing.
- Layer list and layer operations.
- In-place save.
- Cut/copy/paste and selection transforms.
- Undo/redo persistence.

## Library

- Notebook grouping (see above).
- Tag manager and tag autocomplete.
- Drag-and-drop page ordering.
- Sorting options.

## Live replay / playback

Live mode (POC 0003) displays strokes while the user writes. A separate
**saved-page playback** is an enhancement.

Requirements:

- A page is stored as ordered layers and strokes.
- Normal display shows all strokes at once.
- Playback mode reveals strokes one by one in page order.
- Controls: play/pause, speed, next/previous stroke, restart, progress.
- First version reveals a whole stroke at a time.
- Point-by-point stroke animation can be a later refinement.

## Export

- WILL export (optional; not required for POC).
- Vector PDF output.
- Export page size, background, and margins.
- Batch export across multiple formats.
- Cloud HWR text/DOC export (optional; not required for this project).

## Platform and product

- Cross-platform UI.
- Alternative cloud provider, for example Google Drive; provider details TBD.
- Cloud sync is optional and not required for this project.
- Handwriting recognition remains a separate optional enhancement.
- Do not depend on the Wacom cloud API for core functionality.

## Testing

- Test coverage gaps are tracked in `docs/test-backlog.md`.
- Missing unit tests are to be addressed after the feature POC sequence is complete.









