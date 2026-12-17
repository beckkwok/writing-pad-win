# POC 0049: Derived page recognition model and persistence

Status: Implemented (Core)  
Date: 2026-12-17  
Related: issue #115, parent #113, POC 0048

## Decision

Recognition results are stored as **derived page sidecar metadata** in the
repository root:

```text
<repository-root>/recognition/<pageId>.json
```

This is separate from:

- canonical ink in `raw-imports` / `live-segments`
- page/layer editable documents in `editable-pages`
- cache, thumbnails, exports, logs, and edit history in local app data

Rationale:

- The result is derived data, not a drawing layer or new page.
- User edits to recognized text should survive cache clearing and travel with
  the repository/backup.
- Source revision/hash lets results be marked stale when ink changes.
- Sidecar files keep the existing page/layer/stroke schema untouched.

`RecognitionDirectory` was added to `RepositoryLayout` and exposed through
`RepositoryPaths`. Backups include `recognition/*.json`.

## Model

`WritingPad.Core.Recognition`:

- `RecognitionResult`
  - schema version
  - page ID
  - source scope (`WholePage`, `SelectedStrokes`, `Region`)
  - source revision/hash of analyzed ink
  - language and provider
  - status (`Current`, `Stale`, `Failed`)
  - optional error message
  - created/updated timestamps
  - ordered blocks
- `RecognitionBlock`
  - stable block ID
  - kind (`Text`, `Shape`)
  - recognized text / shape kind
  - page-coordinate bounding box
  - optional rotated polygon points
  - reading order
  - source stroke IDs
  - optional confidence and text alternates
  - optional edited text override
- `RecognitionSourceScope`
  - whole page
  - selected stroke IDs
  - optional region bounds

Computed helpers:

- `RecognitionBlock.IsEdited`
- `RecognitionBlock.EffectiveText` — edited text when present, otherwise recognized text
- `RecognitionBlock.WithEditedText(...)`
- `RecognitionResult.IsStaleFor(...)`
- `RecognitionResult.MarkStaleIfInkChanged(...)`

`RecognitionSourceRevision.Compute(...)` hashes the analyzed ink layers,
visibility/order, stroke IDs, and point data. Changing ink or layer visibility
changes the revision; user edits in `EditedText` are preserved when a result
is marked stale.

## Persistence behavior

`RecognitionStore`:

- Missing file -> `null`
- Corrupt/malformed JSON -> `null` fallback (does not break page loading)
- Future schema version -> `InvalidDataException`
- Save uses a unique temporary file then atomic move/replace
- Enum values serialize as strings (`Current`, `Text`, `Shape`, etc.)
- Path helper: `RecognitionStore.GetPath(recognitionDirectory, pageId)`

## Tests

`RecognitionModelTests` covers:

- text + shape round-trip with bounds, rotated polygon, reading order,
  source strokes, confidence, alternates, and edited text
- source revision changes with ink and layer visibility
- stale marking preserves edited text
- resetting edited text to recognized text
- missing/corrupt metadata returns null
- future schema is rejected
- no temporary files remain after save

Repository layout and backup tests were updated for the recognition directory.

188 Core tests pass.

## Out of scope

- Windows `InkAnalyzer` provider implementation (#116)
- review/edit UI (#117)
- recognized-content export (#118)
- selected-stroke partial conversion (#119)
