# ADR-0008: Page continuation and append import

- Status: Accepted
- Date: 2026-12-02
- Owners: project team
- Related: ADR-0007, POC, design doc

## Context

The pad creates a new recorded file when the user ends a writing session
(typically by pressing the pad button). If the user pauses and then continues
on the same physical page, the pad creates another file.

The Android app imports each file as a separate note/page and offers a
page-level merge afterwards.

The pad file contains strokes, timestamps, pen/layer descriptors, and new-layer
markers. It does **not** contain a physical-page ID or a stable session ID that
would let the app prove two files belong to the same paper page.

## Decision

Every import is treated as a **segment**. After download and parse, show a
continuation prompt before saving:

1. Show the new segment preview.
2. Show the candidate merge result against the previous page.
3. Show the result as a separate new page.
4. Let the user choose:
   - **Merge into the existing page**
   - **Keep as a new page**
5. If merged, append the segment as a **new layer** on the target page.
6. Preserve the raw import and link it to the page/layer as provenance.
7. Make the merge/append undoable.
8. Keep both versions of overlapping/duplicate strokes; do not deduplicate.

The prompt is shown on every import; there is no persistent active-page mode.
The candidate page is the most recent page, but the user must confirm.

Enhanced merge rules:

- Merge segments/layers, not flattened pixels.
- Preserve source import IDs, timestamps, and layer boundaries.
- Keep original page and segment metadata.
- Provide a later "merge segments" action in the library/preview.
- Do not flatten by default.

Default behavior:

- Show both previews: merged page and separate page.
- Do **not** auto-merge.
- Append as a new layer when the user chooses merge.
- Keep duplicates.

## Consequences

### Positive

- Users can continue writing on the same physical page without a later merge.
- Strokes keep chronological order and provenance.
- Raw imports remain available for recovery and reprocessing.
- Merge becomes a safer segment/layer operation.

### Negative / risks

- The app cannot reliably know the physical page; user confirmation is needed.
- Extra UI states: merged preview vs separate preview on every import.
- Wrong selection can append strokes to the wrong page.
- Interrupted imports and pad-file deletion still need clear warnings.

### Follow-ups

- Add a continuation prompt with merged-page and separate-page previews.
- Tag appended layers/strokes with `sourceImportId`.
- Add merge/append operations to undo/redo.
- Add a later "merge segments" action in the library/preview.
- Record destructive pad-file behavior in ADR-0007.

## Alternatives considered

### Auto-append by time proximity

Rejected as a default: unreliable after pauses, battery changes, or multiple
pages written in one session.

### Keep page-level merge only

Rejected: works, but forces the user to repair the document after every pause.

### Use live mode for the whole page

Rejected for now: battery life, connection stability, and pad behavior differ
from recorded-page mode.

### Read pad memory directly to identify pages

Rejected: outside the documented BLE protocol and not portable.

## Open questions

1. Should the candidate page default to the previous imported page, or should
   the user always pick from the library?
2. Should the merged preview be an interactive overlay, or two static previews?
3. After choosing "Keep as new page", should the app still offer a later merge?
4. Should import segments be visible in the UI, or only their resulting layers?
5. When merging into an existing page, should the page keep its ID/timestamp or
   receive a new revision?

## Links

- POC: `docs/poc/0001-ble-import-poc.md`
- ADR-0007: Recorded-file enumeration
- Design: `docs/design/0001-writing-pad-windows-design.md`
